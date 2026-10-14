using NeonRecall.Game.Audio;
using NeonRecall.Game.Rhythm;
using UnityEngine;

namespace NeonRecall.UI
{
    /// <summary>
    /// Provides visual beat pulse feedback on the board and HUD.
    /// Pulses on downbeats or all beats depending on configuration.
    /// </summary>
    public class BeatPulseVisualizer : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CanvasGroup _hudCanvasGroup;
        [SerializeField] private Transform _boardTransform;
        
        [Header("Pulse Settings")]
        [SerializeField] private bool _pulseOnAllBeats = false;
        [SerializeField] private bool _pulseOnDownbeats = true;
        [SerializeField] private float _pulseMagnitude = 0.05f;
        [SerializeField] private float _pulseSpeed = 10f;
        
        [Header("Optional Audio")]
        [SerializeField] private AudioClip _metronomeClick;
        [SerializeField] private bool _playMetronomeSound = false;
        [SerializeField] private float _metronomeVolume = 0.3f;

        private BeatClock _beatClock;
        private Vector3 _boardOriginalScale;
        private float _hudOriginalAlpha;
        private float _currentPulse = 0f;
        private AudioSource _audioSource;

        private void Awake()
        {
            if (_boardTransform != null)
                _boardOriginalScale = _boardTransform.localScale;
            
            if (_hudCanvasGroup != null)
                _hudOriginalAlpha = _hudCanvasGroup.alpha;
            
            // Create audio source for metronome
            if (_playMetronomeSound && _metronomeClick != null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.volume = _metronomeVolume;
            }
        }

        private void Start()
        {
            // Get BeatClock from AudioManager
            if (AudioManager.Instance != null)
            {
                _beatClock = AudioManager.Instance.BeatClock;
                
                if (_beatClock != null)
                {
                    if (_pulseOnAllBeats)
                        _beatClock.OnBeat += OnBeat;
                    
                    if (_pulseOnDownbeats)
                        _beatClock.OnDownbeat += OnDownbeat;
                }
            }
        }

        private void OnDestroy()
        {
            if (_beatClock != null)
            {
                if (_pulseOnAllBeats)
                    _beatClock.OnBeat -= OnBeat;
                
                if (_pulseOnDownbeats)
                    _beatClock.OnDownbeat -= OnDownbeat;
            }
        }

        private void Update()
        {
            // Animate pulse decay
            if (_currentPulse > 0f)
            {
                _currentPulse -= Time.deltaTime * _pulseSpeed;
                _currentPulse = Mathf.Max(0f, _currentPulse);
                
                // Apply pulse to board scale
                if (_boardTransform != null)
                {
                    float scale = 1f + _currentPulse * _pulseMagnitude;
                    _boardTransform.localScale = _boardOriginalScale * scale;
                }
                
                // Apply pulse to HUD alpha
                if (_hudCanvasGroup != null)
                {
                    _hudCanvasGroup.alpha = _hudOriginalAlpha + _currentPulse * 0.1f;
                }
            }
        }

        private void OnBeat(int beatIndex)
        {
            TriggerPulse();
        }

        private void OnDownbeat()
        {
            TriggerPulse();
            
            // Play metronome sound on downbeat
            if (_playMetronomeSound && _audioSource != null && _metronomeClick != null)
            {
                _audioSource.PlayOneShot(_metronomeClick, _metronomeVolume);
            }
        }

        private void TriggerPulse()
        {
            _currentPulse = 1f;
        }

        /// <summary>
        /// Enables or disables metronome sound.
        /// </summary>
        public void SetMetronomeEnabled(bool enabled)
        {
            _playMetronomeSound = enabled;
        }
    }
}
