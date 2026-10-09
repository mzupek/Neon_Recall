using NeonRecall.Game.Run;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.UI
{
    /// <summary>
    /// Controls the level meter UI (hybrid: text + progress bar).
    /// Shows progress through the current level (e.g., "LEVEL 2  -  3/4"):
    /// the meter fills by one segment per completed sequence and a full meter levels up.
    /// </summary>
    public class DepthMeterController : MonoBehaviour
    {
        [Header("UI Components")]
        [SerializeField] private Text _depthText;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        [SerializeField] private TMP_Text _depthTextTMP;
#endif
        [SerializeField] private Image _progressBarFill;
        [SerializeField] private Image _progressBarBackground;

        [Header("Visual Effects")]
        [SerializeField] private float _roundCompletionPulseDuration = 0.5f;
        [SerializeField] private float _roundCompletionPulseScale = 1.3f;
        [SerializeField] private AnimationCurve _pulseCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        private int _currentDepth = 0;
        private int _maxDepth = 5;
        private int _currentLevelNumber = 1;
        private bool _isInitialized = false;
        private RoundSystem _roundSystem;
        private RunController _runController;

        public bool IsInitialized => _isInitialized;

        private void Awake()
        {
            // Subscribe to depth changes
            EventBus.OnDepthChanged += OnDepthChanged;
            EventBus.OnRoundChanged += OnRoundChanged;
        }

        private void Start()
        {
            // Try to initialize immediately if RoundSystem is already available
            if (!_isInitialized)
            {
                TryInitializeFromRoundSystem();
            }
        }

        private void OnDestroy()
        {
            EventBus.OnDepthChanged -= OnDepthChanged;
            EventBus.OnRoundChanged -= OnRoundChanged;
        }

        /// <summary>
        /// Sets the meter target (sequences to complete for the current level).
        /// </summary>
        public void SetMaxDepth(int maxDepth)
        {
            _maxDepth = Mathf.Max(1, maxDepth);
            _isInitialized = true;
            UpdateDisplay();
        }

        /// <summary>
        /// Updates meter display directly.
        /// </summary>
        public void UpdateDepth(int currentDepth, int maxDepth)
        {
            _currentDepth = currentDepth;
            _maxDepth = Mathf.Max(1, maxDepth);
            _isInitialized = true;
            UpdateDisplay();
        }

        /// <summary>
        /// Called when depth changes (one completed sequence = +1).
        /// </summary>
        private void OnDepthChanged(int depth)
        {
            // Depth events can arrive out of order when the meter fills: the level-up
            // reset ("0") fires NESTED inside the increment event ("4"), so the stale
            // increment payload is delivered last. Always read the authoritative value.
            if (_runController == null)
            {
                _runController = FindObjectOfType<RunController>();
            }
            _currentDepth = _runController != null ? _runController.CurrentDepth : depth;

            // Try to initialize if not initialized yet (RoundSystem might not have been ready)
            if (!_isInitialized)
            {
                TryInitializeFromRoundSystem();
            }

            // The level target can be overridden mid-run (Endless Arcade progression)
            // without an event, so re-read it whenever the meter moves
            RefreshMaxDepthFromRoundSystem();

            if (_isInitialized)
            {
                UpdateDisplay();
            }
        }

        private void RefreshMaxDepthFromRoundSystem()
        {
            if (_roundSystem == null)
            {
                _roundSystem = FindObjectOfType<RoundSystem>();
            }

            if (_roundSystem != null)
            {
                _maxDepth = Mathf.Max(1, _roundSystem.GetDepthsPerRound());
            }
        }

        /// <summary>
        /// Tries to initialize from RoundSystem if available.
        /// The meter target comes from the RoundSystem instance so per-level overrides
        /// (Endless Arcade progression) are always reflected.
        /// </summary>
        private void TryInitializeFromRoundSystem()
        {
            if (_roundSystem == null)
            {
                _roundSystem = FindObjectOfType<RoundSystem>();
            }
            var runController = FindObjectOfType<RunController>();

            if (_roundSystem != null && _roundSystem.CurrentRound > 0 &&
                runController != null && runController.ActiveProfile != null)
            {
                _currentLevelNumber = _roundSystem.CurrentRound;
                SetMaxDepth(_roundSystem.GetDepthsPerRound());
                UpdateDepth(runController.CurrentDepth, _roundSystem.GetDepthsPerRound());
            }
        }

        /// <summary>
        /// Called when the level changes - meter empties and the target may change.
        /// </summary>
        private void OnRoundChanged(int roundNumber)
        {
            _currentLevelNumber = roundNumber;

            // New level starts with an empty meter (depth resets to 0 right after this event);
            // refresh the target in case the new level overrides it
            RefreshMaxDepthFromRoundSystem();

            if (_isInitialized)
            {
                _currentDepth = 0;
                UpdateDisplay();
                AnimateRoundCompletion();
            }
        }

        /// <summary>
        /// Updates the visual display.
        /// </summary>
        private void UpdateDisplay()
        {
            // Level number + progress through the current level
            // (the meter fills one segment per completed sequence)
            string text = $"LEVEL {_currentLevelNumber}  •  {_currentDepth}/{_maxDepth}";

            bool textUpdated = false;
            if (_depthText != null)
            {
                _depthText.text = text;
                textUpdated = true;
            }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_depthTextTMP != null)
            {
                _depthTextTMP.text = text;
                textUpdated = true;
            }
#endif

            if (!textUpdated)
            {
                Debug.LogWarning("[DepthMeterController] No depth text field assigned! Assign _depthText or _depthTextTMP in Inspector.");
            }

            // Update progress bar fill
            if (_progressBarFill != null)
            {
                // Check if Image is configured for filling
                if (_progressBarFill.type != Image.Type.Filled)
                {
                    Debug.LogWarning($"[DepthMeterController] Progress bar Image type is '{_progressBarFill.type}' but should be 'Filled'! Set Image Type to 'Filled' in Inspector for fillAmount to work.");
                }

                float fillAmount = Mathf.Clamp01((float)_currentDepth / _maxDepth);
                _progressBarFill.fillAmount = fillAmount;
            }
            else
            {
                Debug.LogWarning("[DepthMeterController] Progress bar fill Image not assigned! Assign _progressBarFill in Inspector.");
            }
        }

        /// <summary>
        /// Pulse animation when the meter fills and the level advances.
        /// </summary>
        public void AnimateRoundCompletion()
        {
            if (gameObject.activeInHierarchy)
            {
                StartCoroutine(RoundCompletionPulseCoroutine());
            }
        }

        private System.Collections.IEnumerator RoundCompletionPulseCoroutine()
        {
            Transform targetTransform = transform;
            Vector3 originalScale = targetTransform.localScale;
            float elapsed = 0f;

            while (elapsed < _roundCompletionPulseDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / _roundCompletionPulseDuration;
                float curveValue = _pulseCurve.Evaluate(t);
                float scale = Mathf.Lerp(1f, _roundCompletionPulseScale, curveValue);
                targetTransform.localScale = originalScale * scale;
                yield return null;
            }

            targetTransform.localScale = originalScale;
        }

        /// <summary>
        /// Resets to 0/maxDepth.
        /// </summary>
        public void Reset()
        {
            _currentDepth = 0;
            UpdateDisplay();
        }
    }
}
