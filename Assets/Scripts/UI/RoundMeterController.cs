using NeonRecall.Game.Config;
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
    /// Controls the round meter UI (hybrid: text + visual indicator).
    /// Shows current round number and progress to next power-up milestone.
    /// </summary>
    public class RoundMeterController : MonoBehaviour
    {
        [Header("UI Components")]
        [SerializeField] private Text _roundText;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        [SerializeField] private TMP_Text _roundTextTMP;
#endif
        [SerializeField] private Image _milestoneProgressBar;
        [SerializeField] private Text _milestoneText;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        [SerializeField] private TMP_Text _milestoneTextTMP;
#endif

        [Header("Configuration")]
        [SerializeField] private int _powerUpMilestoneInterval = 5;
        [SerializeField] private GameplayFeatureFlags _featureFlags;

        [Header("Visual Effects")]
        [SerializeField] private float _roundCompletionPulseDuration = 0.5f;
        [SerializeField] private float _roundCompletionPulseScale = 1.2f;
        [SerializeField] private float _milestonePulseDuration = 0.7f;
        [SerializeField] private float _milestonePulseScale = 1.5f;
        [SerializeField] private AnimationCurve _pulseCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        private int _currentRound = 0;
        private bool _isInitialized = false;
        private System.Collections.IEnumerator _currentAnimation = null;
        
        public bool IsInitialized => _isInitialized;

        private void Awake()
        {
            // Subscribe to round changes
            EventBus.OnRoundChanged += OnRoundChanged;
            ApplyMilestoneVisibility();
        }

        private bool ArePowerUpsEnabled()
        {
            return _featureFlags == null || _featureFlags.powerUpsEnabled;
        }

        private void ApplyMilestoneVisibility()
        {
            bool showMilestones = ArePowerUpsEnabled();

            if (_milestoneProgressBar != null)
            {
                _milestoneProgressBar.gameObject.SetActive(showMilestones);
            }
            if (_milestoneText != null)
            {
                _milestoneText.gameObject.SetActive(showMilestones);
            }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_milestoneTextTMP != null)
            {
                _milestoneTextTMP.gameObject.SetActive(showMilestones);
            }
#endif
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
            EventBus.OnRoundChanged -= OnRoundChanged;
        }

        /// <summary>
        /// Updates round display.
        /// </summary>
        public void UpdateRound(int roundNumber)
        {
            _currentRound = roundNumber;
            _isInitialized = true;
            UpdateDisplay();
        }

        /// <summary>
        /// Called when round changes.
        /// </summary>
        private void OnRoundChanged(int roundNumber)
        {
            int previousRound = _currentRound;
            
            // Try to initialize if not initialized yet (RoundSystem might not have been ready)
            if (!_isInitialized)
            {
                TryInitializeFromRoundSystem();
            }
            
            // If still not initialized but we received a round change event (roundNumber > 0),
            // it means RoundSystem is now initialized, so force initialization
            if (!_isInitialized && roundNumber > 0)
            {
                var roundSystem = FindObjectOfType<RoundSystem>();
                if (roundSystem != null && roundSystem.Config != null)
                {
                    _currentRound = roundNumber;
                    _isInitialized = true;
                    SetPowerUpMilestoneInterval(roundSystem.Config.powerUpMilestoneInterval);
                    UpdateDisplay();
                }
            }
            else
            {
                _currentRound = roundNumber;
            }
            
            if (_isInitialized)
            {
                UpdateDisplay();
                
                // Animate round completion on every round change
                if (previousRound > 0)
                {
                    AnimateRoundCompletion();
                }
                
                // Check if power-up milestone reached (more prominent animation)
                if (previousRound > 0 && roundNumber % _powerUpMilestoneInterval == 0)
                {
                    AnimateMilestone();
                }
            }
        }
        
        /// <summary>
        /// Tries to initialize from RoundSystem if available.
        /// </summary>
        private void TryInitializeFromRoundSystem()
        {
            var roundSystem = FindObjectOfType<RoundSystem>();
            
            // Only initialize if RoundSystem is initialized (CurrentRound > 0 means it's been initialized)
            if (roundSystem != null && roundSystem.Config != null && roundSystem.CurrentRound > 0)
            {
                UpdateRound(roundSystem.CurrentRound);
                SetPowerUpMilestoneInterval(roundSystem.Config.powerUpMilestoneInterval);
            }
        }

        /// <summary>
        /// Updates the visual display.
        /// </summary>
        private void UpdateDisplay()
        {
            ApplyMilestoneVisibility();

            // Update round text
            string roundText = $"Round: {_currentRound}";
            
            bool textUpdated = false;
            if (_roundText != null)
            {
                _roundText.text = roundText;
                textUpdated = true;
            }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_roundTextTMP != null)
            {
                _roundTextTMP.text = roundText;
                textUpdated = true;
            }
#endif
            
            if (!textUpdated)
            {
                Debug.LogWarning("[RoundMeterController] UpdateDisplay called but no round text field assigned! Assign _roundText or _roundTextTMP in Inspector.");
            }

            // Update milestone progress
            int roundsUntilMilestone = _powerUpMilestoneInterval - (_currentRound % _powerUpMilestoneInterval);
            if (roundsUntilMilestone == _powerUpMilestoneInterval)
            {
                roundsUntilMilestone = 0; // At milestone
            }

            string milestoneText = roundsUntilMilestone > 0
                ? $"Next Power-Up: {roundsUntilMilestone} rounds"
                : "Power-Up Available!";

            if (!ArePowerUpsEnabled())
            {
                milestoneText = string.Empty;
            }

            if (_milestoneText != null)
            {
                _milestoneText.text = milestoneText;
            }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_milestoneTextTMP != null)
            {
                _milestoneTextTMP.text = milestoneText;
            }
#endif

            // Update milestone progress bar
            if (_milestoneProgressBar != null)
            {
                // Check if Image is configured for filling
                if (_milestoneProgressBar.type != Image.Type.Filled)
                {
                    Debug.LogWarning($"[RoundMeterController] Milestone progress bar Image type is '{_milestoneProgressBar.type}' but should be 'Filled'! Set Image Type to 'Filled' in Inspector for fillAmount to work.");
                }
                
                float progress = 1f - ((float)roundsUntilMilestone / _powerUpMilestoneInterval);
                _milestoneProgressBar.fillAmount = Mathf.Clamp01(progress);
            }
            else
            {
                Debug.LogWarning("[RoundMeterController] Milestone progress bar Image not assigned! Assign _milestoneProgressBar in Inspector.");
            }
        }

        /// <summary>
        /// Pulse animation when round completes (called on every round change).
        /// </summary>
        public void AnimateRoundCompletion()
        {
            if (gameObject.activeInHierarchy)
            {
                // Stop any existing animation
                if (_currentAnimation != null)
                {
                    StopCoroutine(_currentAnimation);
                }
                _currentAnimation = RoundCompletionPulseCoroutine();
                StartCoroutine(_currentAnimation);
            }
        }

        /// <summary>
        /// Animation when power-up milestone reached (more prominent than regular round completion).
        /// </summary>
        public void AnimateMilestone()
        {
            if (gameObject.activeInHierarchy)
            {
                // Stop any existing animation (including round completion)
                if (_currentAnimation != null)
                {
                    StopCoroutine(_currentAnimation);
                }
                _currentAnimation = MilestonePulseCoroutine();
                StartCoroutine(_currentAnimation);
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
            _currentAnimation = null;
        }

        private System.Collections.IEnumerator MilestonePulseCoroutine()
        {
            Transform targetTransform = transform;
            Vector3 originalScale = targetTransform.localScale;
            float elapsed = 0f;

            while (elapsed < _milestonePulseDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / _milestonePulseDuration;
                float curveValue = _pulseCurve.Evaluate(t);
                float scale = Mathf.Lerp(1f, _milestonePulseScale, curveValue);
                targetTransform.localScale = originalScale * scale;
                yield return null;
            }

            targetTransform.localScale = originalScale;
            _currentAnimation = null;
        }

        /// <summary>
        /// Shows visual indicator for next milestone.
        /// </summary>
        public void ShowNextMilestone(int roundsUntilMilestone)
        {
            // This is handled automatically in UpdateDisplay()
            UpdateDisplay();
        }

        /// <summary>
        /// Sets the power-up milestone interval (called when config changes).
        /// </summary>
        public void SetPowerUpMilestoneInterval(int interval)
        {
            _powerUpMilestoneInterval = Mathf.Max(1, interval);
            UpdateDisplay();
        }
    }
}

