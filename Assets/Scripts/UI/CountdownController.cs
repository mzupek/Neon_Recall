using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace NeonRecall.UI
{
    /// <summary>
    /// Handles countdown display (Ready, Set, Go) before pattern playback starts.
    /// Starts background music during countdown to prevent audio overlap with first pulse.
    /// </summary>
    public class CountdownController : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject _countdownPanel;
        [SerializeField] private TextMeshProUGUI _countdownText;
        
        // Fallback to Unity UI Text if TextMeshPro not available
        #if !TMP_PRESENT && !UNITY_TEXTMESHPRO
        [SerializeField] private Text _countdownTextLegacy;
        #endif

        [Header("Countdown Settings")]
        [Tooltip("Duration for each countdown word (Ready, Set, Go)")]
        [SerializeField] private float _countdownWordDuration = 0.8f;
        
        [Tooltip("Delay after 'Go' before starting pattern playback")]
        [SerializeField] private float _postGoDelay = 0.2f;

        [Header("Audio")]
        [Tooltip("Start background music during countdown (gives it time to stabilize before first pulse)")]
        [SerializeField] private bool _startMusicDuringCountdown = true;

        private System.Action _onCountdownComplete;

        private void Awake()
        {
            // Hide countdown panel initially
            if (_countdownPanel != null)
            {
                _countdownPanel.SetActive(false);
            }
        }

        /// <summary>
        /// Starts the countdown sequence. Calls onComplete callback when finished.
        /// </summary>
        public void StartCountdown(System.Action onComplete)
        {
            _onCountdownComplete = onComplete;
            StartCoroutine(CountdownCoroutine());
        }

        private IEnumerator CountdownCoroutine()
        {
            // Show countdown panel
            if (_countdownPanel != null)
            {
                _countdownPanel.SetActive(true);
            }

            // Start background music during countdown (if enabled)
            if (_startMusicDuringCountdown)
            {
                var audioManager = NeonRecall.Game.Audio.AudioManager.Instance;
                if (audioManager != null)
                {
                    // Stop any existing music first (defensive cleanup)
                    audioManager.StopBackgroundMusic();
                    
                    // Small delay to ensure clean start
                    yield return new WaitForSeconds(0.1f);
                    
                    // Start music with proper volume
                    audioManager.PlayBackgroundMusic();
                    
                    // Sync music BPM to pattern playback tempo
                    SyncMusicBPMToPattern(audioManager);
                    
                    Debug.Log("[CountdownController] Background music started during countdown with BPM sync.");
                }
            }

            // Show "Ready"
            ShowCountdownText("READY");
            yield return new WaitForSeconds(_countdownWordDuration);

            // Show "Set"
            ShowCountdownText("SET");
            yield return new WaitForSeconds(_countdownWordDuration);

            // Show "Go"
            ShowCountdownText("GO!");
            yield return new WaitForSeconds(_countdownWordDuration);

            // Small delay after "Go" before starting pattern
            yield return new WaitForSeconds(_postGoDelay);

            // Hide countdown panel
            if (_countdownPanel != null)
            {
                _countdownPanel.SetActive(false);
            }

            // Clear text
            ShowCountdownText("");

            // Call completion callback
            _onCountdownComplete?.Invoke();
            _onCountdownComplete = null;

            Debug.Log("[CountdownController] Countdown complete. Starting pattern playback.");
        }

        private void ShowCountdownText(string text)
        {
            #if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_countdownText != null)
            {
                _countdownText.text = text;
            }
            #else
            if (_countdownTextLegacy != null)
            {
                _countdownTextLegacy.text = text;
            }
            #endif
        }

        /// <summary>
        /// Syncs background music BPM to match pattern playback tempo.
        /// Gets BPM from BeatSynchronizer or calculates from SequencePlayer timing.
        /// </summary>
        private void SyncMusicBPMToPattern(NeonRecall.Game.Audio.AudioManager audioManager)
        {
            // Try to get BPM from BeatSynchronizer first
            var beatSynchronizer = FindObjectOfType<NeonRecall.Game.Systems.BeatSynchronizer>();
            if (beatSynchronizer != null)
            {
                float targetBPM = beatSynchronizer.BPM;
                audioManager.SyncMusicBPMToPattern(targetBPM);
                return;
            }

            // Fallback: Calculate BPM from SequencePlayer timing
            var sequencePlayer = FindObjectOfType<NeonRecall.Game.Pattern.SequencePlayer>();
            if (sequencePlayer != null)
            {
                float effectiveBPM = sequencePlayer.GetEffectiveBPM();
                audioManager.SyncMusicBPMToPattern(effectiveBPM);
                Debug.Log($"[CountdownController] BeatSynchronizer not found. Using SequencePlayer effective BPM: {effectiveBPM:F1}");
                return;
            }

            Debug.LogWarning("[CountdownController] Could not find BeatSynchronizer or SequencePlayer. Music BPM sync skipped.");
        }

        /// <summary>
        /// Skips the countdown and immediately calls the completion callback.
        /// Useful for testing or if countdown is disabled.
        /// </summary>
        public void SkipCountdown()
        {
            if (_countdownPanel != null)
            {
                _countdownPanel.SetActive(false);
            }
            ShowCountdownText("");
            _onCountdownComplete?.Invoke();
            _onCountdownComplete = null;
        }
    }
}

