using NeonRecall.Game.Audio;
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
    /// Observational HUD displaying run state (depth, streak, score, power-ups).
    /// Read-only display with difficulty-based intensity scaling.
    /// Event-driven updates (no polling).
    /// Supports both Unity UI Text and TextMeshPro.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("HUD Elements")]
        [SerializeField] private Text _depthText;
        [SerializeField] private Text _streakText;
        [SerializeField] private Text _scoreText;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        [SerializeField] private TMP_Text _depthTextTMP;
        [SerializeField] private TMP_Text _streakTextTMP;
        [SerializeField] private TMP_Text _scoreTextTMP;
#endif
        [SerializeField] private Transform _powerUpIconsContainer;
        [SerializeField] private Button _quitButton; // Quit button in HUD

        [Header("Round System Meters")]
        [SerializeField] private DepthMeterController _depthMeterController;
        [SerializeField] private RoundMeterController _roundMeterController;

        [Header("Visual Feedback")]
        [SerializeField] private CanvasGroup _hudCanvasGroup;
        [SerializeField] private float _milestonePulseDuration = 0.3f;
        [SerializeField] private float _milestonePulseScale = 1.2f;
        
        [Header("Pop-Out Animation")]
        [Tooltip("Duration of the pop-out animation when values change.")]
        [SerializeField] private float _popOutDuration = 0.4f;
        [Tooltip("Scale multiplier for the pop-out effect (1.3 = 30% larger).")]
        [SerializeField] private float _popOutScale = 1.3f;
        [Tooltip("Bounce back scale (slight overshoot for bounce effect).")]
        [SerializeField] private float _bounceBackScale = 0.95f;
        [Tooltip("Easing curve for the pop-out animation.")]
        [SerializeField] private AnimationCurve _popOutCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        private RunController _runController;
        private DifficultyProfile _activeProfile;
        private float _baseAlpha = 1.0f;
        private int _lastStreakTier = -1;
        private bool _isInitialized = false;
        
        // Track original scales for animation
        private Vector3 _depthOriginalScale = Vector3.one;
        private Vector3 _streakOriginalScale = Vector3.one;
        private Vector3 _scoreOriginalScale = Vector3.one;
        
        // Track active animations to prevent overlapping
        private Coroutine _depthPopOutCoroutine;
        private Coroutine _streakPopOutCoroutine;
        private Coroutine _scorePopOutCoroutine;

        private void Awake()
        {
            // Hide in Adventure mode - Adventure uses battle portraits, not Classic HUD
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Adventure_Puzzle")
            {
                gameObject.SetActive(false);
                Debug.Log("[HUDController] Disabled in Adventure_Puzzle scene");
                return;
            }
            
            // Apply safe area margins to HUD elements for mobile landscape
            ApplySafeAreaMargins();
            
            // Ensure CanvasGroup exists
            if (_hudCanvasGroup == null)
            {
                _hudCanvasGroup = GetComponent<CanvasGroup>();
                if (_hudCanvasGroup == null)
                {
                    _hudCanvasGroup = GetComponentInParent<CanvasGroup>();
                }
            }

            // Initialize animation curve if not set
            if (_popOutCurve == null || _popOutCurve.keys.Length == 0)
            {
                _popOutCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            }

            // Hide HUD initially (will show when board spawns/run starts)
            if (_hudCanvasGroup != null)
            {
                _hudCanvasGroup.alpha = 0f;
            }

            // Auto-initialize if RunController exists (for old flow compatibility)
            if (!_isInitialized)
            {
                _runController = FindObjectOfType<RunController>();
                if (_runController != null && _runController.ActiveProfile != null)
                {
                    Initialize(_runController, _runController.ActiveProfile);
                }
            }
        }
        
        /// <summary>
        /// Adjusts HUD element anchors to respect safe areas (notches, rounded corners).
        /// Top-left health and top-right energy get 80px margins from edges on 1920x1080 reference.
        /// </summary>
        private void ApplySafeAreaMargins()
        {
            const float safeMargin = 80f; // pixels at 1920x1080 reference resolution
            
            // Find all child RectTransforms
            var rectTransforms = GetComponentsInChildren<RectTransform>(true);
            
            foreach (var rt in rectTransforms)
            {
                // Top-left anchored elements (health/depth)
                if (rt.anchorMin.x <= 0.1f && rt.anchorMax.y >= 0.9f)
                {
                    // Anchor to top-left with margin
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 1f);
                    if (rt.anchoredPosition.x < safeMargin)
                        rt.anchoredPosition = new Vector2(safeMargin, -safeMargin);
                }
                // Top-right anchored elements (energy/score)
                else if (rt.anchorMin.x >= 0.9f && rt.anchorMax.y >= 0.9f)
                {
                    // Anchor to top-right with margin
                    rt.anchorMin = new Vector2(1f, 1f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(1f, 1f);
                    if (rt.anchoredPosition.x > -safeMargin)
                        rt.anchoredPosition = new Vector2(-safeMargin, -safeMargin);
                }
            }
        }

        public void Initialize(RunController runController, DifficultyProfile profile)
        {
            _runController = runController;
            _activeProfile = profile;
            _isInitialized = true;

            // HUD elements should be positioned in Unity using RectTransform anchors
            // (like the Menu button) - no programmatic positioning needed

            // Apply intensity scaling
            if (_hudCanvasGroup != null && _activeProfile != null)
            {
                _baseAlpha = 1.0f;
                float scaledAlpha = _baseAlpha * _activeProfile.hudIntensity;
                _hudCanvasGroup.alpha = scaledAlpha;
            }
            else if (_hudCanvasGroup != null)
            {
                // Default alpha if no profile
                _hudCanvasGroup.alpha = 1.0f;
            }

            // Subscribe to events (use wrapper methods that match Action<int> signature)
            EventBus.OnDepthChanged += OnDepthChanged;
            EventBus.OnStreakChanged += OnStreakChanged;
            EventBus.OnScoreUpdated += OnScoreUpdated;
            EventBus.OnPowerUpActivated += ShowPowerUpIcon;
            EventBus.OnPowerUpExpired += HidePowerUpIcon;
            EventBus.OnRunStatusChanged += OnRunStatusChanged;
            EventBus.OnRunStarted += OnRunStarted; // Show HUD when run starts
            EventBus.OnRoundChanged += OnRoundChanged; // Track rounds for meter updates

            // Check if text fields are assigned
            string depthStatus = _depthText != null ? "Unity Text" : "null";
            string streakStatus = _streakText != null ? "Unity Text" : "null";
            string scoreStatus = _scoreText != null ? "Unity Text" : "null";
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_depthTextTMP != null) depthStatus += " / TMP";
            if (_streakTextTMP != null) streakStatus += " / TMP";
            if (_scoreTextTMP != null) scoreStatus += " / TMP";
#endif
            Debug.Log($"[HUDController] Text field assignments - Depth: {depthStatus}, Streak: {streakStatus}, Score: {scoreStatus}");

            // Store original scales for animation
            StoreOriginalScales();

            // Initial update (without animation)
            if (_runController != null)
            {
                UpdateDepthInternal(_runController.CurrentDepth, false);
                UpdateStreakInternal(_runController.CurrentStreak, false);
                UpdateScoreInternal((int)_runController.TotalScore, false);
                
                // Initialize meters if available
                InitializeMeters();
            }

            Debug.Log("[HUDController] Initialized with intensity scaling.");
        }

        /// <summary>
        /// Initializes depth and round meters with current difficulty settings.
        /// </summary>
        private void InitializeMeters()
        {
            if (_runController == null) return;

            // Find RoundSystem to get depths per round
            var roundSystem = FindObjectOfType<Game.Run.RoundSystem>();
            if (roundSystem != null && roundSystem.Config != null && _runController.ActiveProfile != null)
            {
                int maxDepth = roundSystem.Config.GetDepthsPerRound(_runController.ActiveProfile);
                
                // Initialize depth meter
                if (_depthMeterController != null)
                {
                    _depthMeterController.SetMaxDepth(maxDepth);
                    _depthMeterController.UpdateDepth(_runController.CurrentDepth, maxDepth);
                    Debug.Log($"[HUDController] Depth meter initialized - MaxDepth: {maxDepth}, CurrentDepth: {_runController.CurrentDepth}");
                }
                else
                {
                    Debug.LogWarning("[HUDController] Depth meter controller not assigned! Assign _depthMeterController in Inspector.");
                }

                // Initialize round meter
                if (_roundMeterController != null)
                {
                    _roundMeterController.UpdateRound(roundSystem.CurrentRound);
                    _roundMeterController.SetPowerUpMilestoneInterval(roundSystem.Config.powerUpMilestoneInterval);
                    Debug.Log($"[HUDController] Round meter initialized - CurrentRound: {roundSystem.CurrentRound}, PowerUpInterval: {roundSystem.Config.powerUpMilestoneInterval}");
                }
                else
                {
                    Debug.LogWarning("[HUDController] Round meter controller not assigned! Assign _roundMeterController in Inspector.");
                }

                Debug.Log($"[HUDController] Meters initialized - MaxDepth: {maxDepth}, CurrentRound: {roundSystem.CurrentRound}");
            }
            else
            {
                Debug.LogWarning("[HUDController] RoundSystem not found - meters will not be initialized");
            }
        }

        /// <summary>
        /// Called when round changes - update round meter.
        /// Also tries to initialize meters if they weren't initialized before (RoundSystem might not have been ready).
        /// </summary>
        private void OnRoundChanged(int roundNumber)
        {
            // Try to initialize meters if they weren't initialized before (RoundSystem might not have been ready)
            if (_runController != null && (_depthMeterController != null || _roundMeterController != null))
            {
                var roundSystem = FindObjectOfType<Game.Run.RoundSystem>();
                if (roundSystem != null && roundSystem.Config != null && _runController.ActiveProfile != null)
                {
                    // Check if meters need initialization
                    bool needsInit = false;
                    if (_depthMeterController != null && !_depthMeterController.IsInitialized)
                    {
                        needsInit = true;
                    }
                    if (_roundMeterController != null && !_roundMeterController.IsInitialized)
                    {
                        needsInit = true;
                    }
                    
                    if (needsInit)
                    {
                        Debug.Log("[HUDController] RoundSystem now available - initializing meters");
                        InitializeMeters();
                    }
                }
            }
            
            if (_roundMeterController != null)
            {
                _roundMeterController.UpdateRound(roundNumber);
            }
        }
        
        /// <summary>
        /// Stores the original scales of text elements for animation.
        /// </summary>
        private void StoreOriginalScales()
        {
            if (_depthText != null)
            {
                _depthOriginalScale = _depthText.transform.localScale;
            }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            else if (_depthTextTMP != null)
            {
                _depthOriginalScale = _depthTextTMP.transform.localScale;
            }
#endif
            
            if (_streakText != null)
            {
                _streakOriginalScale = _streakText.transform.localScale;
            }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            else if (_streakTextTMP != null)
            {
                _streakOriginalScale = _streakTextTMP.transform.localScale;
            }
#endif
            
            if (_scoreText != null)
            {
                _scoreOriginalScale = _scoreText.transform.localScale;
            }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            else if (_scoreTextTMP != null)
            {
                _scoreOriginalScale = _scoreTextTMP.transform.localScale;
            }
#endif
        }

        private void OnDestroy()
        {
            // Unsubscribe from events
            EventBus.OnDepthChanged -= OnDepthChanged;
            EventBus.OnStreakChanged -= OnStreakChanged;
            EventBus.OnScoreUpdated -= OnScoreUpdated;
            EventBus.OnComboIncreased -= OnStreakChanged;
            EventBus.OnPowerUpActivated -= ShowPowerUpIcon;
            EventBus.OnPowerUpExpired -= HidePowerUpIcon;
            EventBus.OnRunStatusChanged -= OnRunStatusChanged;
            EventBus.OnRunStarted -= OnRunStarted;
            EventBus.OnRoundChanged -= OnRoundChanged;
        }

        /// <summary>
        /// Event handler for depth changes (matches Action<int> signature).
        /// </summary>
        private void OnDepthChanged(int depth)
        {
            UpdateDepthInternal(depth, true);
        }
        
        /// <summary>
        /// Updates depth display with pop-out animation.
        /// Shows X/Y format if RoundSystem is active, otherwise just X.
        /// </summary>
        private void UpdateDepthInternal(int depth, bool animate = true)
        {
            // Check if RoundSystem is active to determine display format
            var roundSystem = FindObjectOfType<Game.Run.RoundSystem>();
            string text;
            
            if (roundSystem != null && roundSystem.Config != null && _runController != null && _runController.ActiveProfile != null)
            {
                // Show X/Y format (e.g., "Depth: 3/5")
                int maxDepth = roundSystem.Config.GetDepthsPerRound(_runController.ActiveProfile);
                text = $"Depth: {depth}/{maxDepth}";
                
                // Update depth meter if available
                if (_depthMeterController != null)
                {
                    _depthMeterController.UpdateDepth(depth, maxDepth);
                }
            }
            else
            {
                // Show simple format (e.g., "Depth: 3")
                text = $"Depth: {depth}";
            }
            
            Transform targetTransform = null;
            if (_depthText != null)
            {
                _depthText.text = text;
                targetTransform = _depthText.transform;
                Debug.Log($"[HUDController] Updated Depth text: {text}");
            }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_depthTextTMP != null)
            {
                _depthTextTMP.text = text;
                if (targetTransform == null) targetTransform = _depthTextTMP.transform;
                Debug.Log($"[HUDController] Updated Depth TMP text: {text}");
            }
#endif
            
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_depthText == null && _depthTextTMP == null)
            {
                Debug.LogWarning("[HUDController] UpdateDepth called but no Depth text field assigned!");
                return;
            }
#else
            if (_depthText == null)
            {
                Debug.LogWarning("[HUDController] UpdateDepth called but no Depth text field assigned!");
                return;
            }
#endif
            
            // Trigger pop-out animation
            if (animate && targetTransform != null)
            {
                if (_depthPopOutCoroutine != null)
                {
                    StopCoroutine(_depthPopOutCoroutine);
                }
                _depthPopOutCoroutine = SafeStartCoroutine(PopOutAnimation(targetTransform, _depthOriginalScale));
            }
        }

        /// <summary>
        /// Event handler for streak changes (matches Action<int> signature).
        /// </summary>
        private void OnStreakChanged(int streak)
        {
            UpdateStreakInternal(streak, true);
        }
        
        /// <summary>
        /// Updates streak display with tier milestone feedback and pop-out animation.
        /// </summary>
        private void UpdateStreakInternal(int streak, bool animate = true)
        {
            string text = $"Streak: {streak}x";
            
            Transform targetTransform = null;
            if (_streakText != null)
            {
                _streakText.text = text;
                targetTransform = _streakText.transform;
                Debug.Log($"[HUDController] Updated Streak text: {text}");
            }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_streakTextTMP != null)
            {
                _streakTextTMP.text = text;
                if (targetTransform == null) targetTransform = _streakTextTMP.transform;
                Debug.Log($"[HUDController] Updated Streak TMP text: {text}");
            }
#endif
            
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_streakText == null && _streakTextTMP == null)
            {
                Debug.LogWarning("[HUDController] UpdateStreak called but no Streak text field assigned!");
                return;
            }
#else
            if (_streakText == null)
            {
                Debug.LogWarning("[HUDController] UpdateStreak called but no Streak text field assigned!");
                return;
            }
#endif

            // Check for tier milestones (5, 10, 20, 50, 100)
            int[] tierThresholds = { 5, 10, 20, 50, 100 };
            int currentTier = -1;

            for (int i = 0; i < tierThresholds.Length; i++)
            {
                if (streak >= tierThresholds[i])
                {
                    currentTier = i;
                }
                else
                {
                    break;
                }
            }

            // Special pulse effect on tier milestone (more dramatic than regular pop-out)
            if (currentTier > _lastStreakTier && currentTier >= 0)
            {
                if (targetTransform != null)
                {
                    if (_streakPopOutCoroutine != null)
                    {
                        StopCoroutine(_streakPopOutCoroutine);
                    }
                    // Use milestone pulse for tier milestones (more dramatic)
                    SafeStartCoroutine(PulseMilestone(targetTransform));
                    Debug.Log($"[HUDController] Streak milestone reached: {tierThresholds[currentTier]}");
                    
                    // Streak milestone sound effect disabled
                    // Original code:
                    // if (AudioManager.Instance != null)
                    // {
                    //     AudioManager.Instance.PlayFX();
                    // }
                }
            }
            else if (animate && targetTransform != null)
            {
                // Regular pop-out animation for normal streak updates
                if (_streakPopOutCoroutine != null)
                {
                    StopCoroutine(_streakPopOutCoroutine);
                }
                _streakPopOutCoroutine = SafeStartCoroutine(PopOutAnimation(targetTransform, _streakOriginalScale));
            }

            _lastStreakTier = currentTier;
        }

        /// <summary>
        /// Event handler for score changes (matches Action<int> signature).
        /// </summary>
        private Coroutine SafeStartCoroutine(System.Collections.IEnumerator routine)
        {
            // HUD is hidden in Adventure; skip animations instead of erroring.
            return isActiveAndEnabled ? StartCoroutine(routine) : null;
        }

        private void OnScoreUpdated(int score)
        {
            UpdateScoreInternal(score, true);
        }
        
        /// <summary>
        /// Updates score display with pop-out animation.
        /// </summary>
        private void UpdateScoreInternal(int score, bool animate = true)
        {
            string text = $"Score: {score:N0}";
            
            Transform targetTransform = null;
            if (_scoreText != null)
            {
                _scoreText.text = text;
                targetTransform = _scoreText.transform;
                Debug.Log($"[HUDController] Updated Score text: {text}");
            }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_scoreTextTMP != null)
            {
                _scoreTextTMP.text = text;
                if (targetTransform == null) targetTransform = _scoreTextTMP.transform;
                Debug.Log($"[HUDController] Updated Score TMP text: {text}");
            }
#endif
            
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_scoreText == null && _scoreTextTMP == null)
            {
                Debug.LogWarning("[HUDController] UpdateScore called but no Score text field assigned!");
                return;
            }
#else
            if (_scoreText == null)
            {
                Debug.LogWarning("[HUDController] UpdateScore called but no Score text field assigned!");
                return;
            }
#endif
            
            // Trigger pop-out animation
            if (animate && targetTransform != null)
            {
                if (_scorePopOutCoroutine != null)
                {
                    StopCoroutine(_scorePopOutCoroutine);
                }
                _scorePopOutCoroutine = SafeStartCoroutine(PopOutAnimation(targetTransform, _scoreOriginalScale));
            }
        }

        /// <summary>
        /// Shows power-up icon (read-only).
        /// </summary>
        private void ShowPowerUpIcon(PowerUps.PowerUpBase powerUp)
        {
            // TODO: Implement power-up icon display
            // For now, just log
            Debug.Log($"[HUDController] Power-up activated: {powerUp.GetType().Name}");
        }

        /// <summary>
        /// Hides power-up icon.
        /// </summary>
        private void HidePowerUpIcon(PowerUps.PowerUpBase powerUp)
        {
            // TODO: Implement power-up icon hiding
            Debug.Log($"[HUDController] Power-up expired: {powerUp.GetType().Name}");
        }

        /// <summary>
        /// Handles run started event - shows HUD when board spawns.
        /// </summary>
        private void OnRunStarted(RunController run)
        {
            ShowHUD();
        }

        /// <summary>
        /// Handles run status changes.
        /// HUD now stays visible when game ends (Completed/Failed) to show final stats.
        /// </summary>
        private void OnRunStatusChanged(RunStatus status)
        {
            if (status == RunStatus.Failed && _hudCanvasGroup != null)
            {
                // Keep HUD visible on failure (show final stats)
                // Optionally reduce opacity slightly for visual feedback
                float targetAlpha = _activeProfile != null 
                    ? _baseAlpha * _activeProfile.hudIntensity * 0.8f 
                    : 0.8f;
                _hudCanvasGroup.alpha = targetAlpha;
                Debug.Log("[HUDController] Run failed - HUD remains visible with final stats.");
            }
            else if (status == RunStatus.Completed && _hudCanvasGroup != null)
            {
                // Keep HUD visible on completion (show final stats)
                float targetAlpha = _activeProfile != null 
                    ? _baseAlpha * _activeProfile.hudIntensity 
                    : 1.0f;
                _hudCanvasGroup.alpha = targetAlpha;
                Debug.Log("[HUDController] Run completed - HUD remains visible with final stats.");
            }
            else if (status == RunStatus.NotStarted && _hudCanvasGroup != null)
            {
                // Hide HUD only when returning to menu (NotStarted)
                _hudCanvasGroup.alpha = 0f;
                
                // Hide quit button when HUD is hidden
                if (_quitButton != null)
                {
                    _quitButton.gameObject.SetActive(false);
                }
                
                Debug.Log("[HUDController] Run ended - HUD hidden (returning to menu).");
            }
        }

        /// <summary>
        /// Pulses a milestone element (streak tier, depth milestone, etc.).
        /// </summary>
        private System.Collections.IEnumerator PulseMilestone(Transform target)
        {
            if (target == null) yield break;

            Vector3 originalScale = target.localScale;
            float elapsed = 0f;

            // Scale up
            while (elapsed < _milestonePulseDuration * 0.5f)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / (_milestonePulseDuration * 0.5f);
                target.localScale = Vector3.Lerp(originalScale, originalScale * _milestonePulseScale, t);
                yield return null;
            }

            // Scale down
            elapsed = 0f;
            while (elapsed < _milestonePulseDuration * 0.5f)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / (_milestonePulseDuration * 0.5f);
                target.localScale = Vector3.Lerp(originalScale * _milestonePulseScale, originalScale, t);
                yield return null;
            }

            target.localScale = originalScale;
        }
        
        /// <summary>
        /// Cool pop-out animation with bounce effect when values change.
        /// </summary>
        private System.Collections.IEnumerator PopOutAnimation(Transform target, Vector3 originalScale)
        {
            if (target == null) yield break;
            
            float elapsed = 0f;
            float halfDuration = _popOutDuration * 0.5f;
            
            // Phase 1: Pop out (scale up)
            while (elapsed < halfDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / halfDuration);
                float curveValue = _popOutCurve.Evaluate(t);
                float currentScale = Mathf.Lerp(1f, _popOutScale, curveValue);
                target.localScale = originalScale * currentScale;
                yield return null;
            }
            
            // Phase 2: Bounce back (slight overshoot, then settle)
            elapsed = 0f;
            float bounceDuration = halfDuration * 0.6f; // Quick bounce
            float settleDuration = halfDuration * 0.4f; // Then settle
            
            // Bounce back (overshoot)
            while (elapsed < bounceDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / bounceDuration);
                float currentScale = Mathf.Lerp(_popOutScale, _bounceBackScale, t);
                target.localScale = originalScale * currentScale;
                yield return null;
            }
            
            // Settle to original
            elapsed = 0f;
            while (elapsed < settleDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / settleDuration);
                float currentScale = Mathf.Lerp(_bounceBackScale, 1f, t);
                target.localScale = originalScale * currentScale;
                yield return null;
            }
            
            // Ensure we're back to original scale
            target.localScale = originalScale;
        }

        /// <summary>
        /// Fades out HUD on failure.
        /// </summary>
        private System.Collections.IEnumerator FadeOutHUD()
        {
            if (_hudCanvasGroup == null) yield break;

            float elapsed = 0f;
            float duration = 0.5f;
            float startAlpha = _hudCanvasGroup.alpha;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                _hudCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
                yield return null;
            }

            _hudCanvasGroup.alpha = 0f;
        }

        // Removed PositionHUDAtCorners() - HUD elements should be positioned in Unity using RectTransform anchors
        // This is more reliable and works consistently across all screen sizes and iOS devices

        /// <summary>
        /// Shows the HUD (fades in when run starts).
        /// </summary>
        private void ShowHUD()
        {
            if (_hudCanvasGroup != null)
            {
                float targetAlpha = _activeProfile != null 
                    ? _baseAlpha * _activeProfile.hudIntensity 
                    : 1.0f;
                
                _hudCanvasGroup.alpha = targetAlpha;
                
                // Show quit button when HUD is shown
                if (_quitButton != null)
                {
                    _quitButton.gameObject.SetActive(true);
                }
                
                Debug.Log($"[HUDController] HUD shown (alpha: {targetAlpha})");
            }
        }

        /// <summary>
        /// Shows failure feedback (called externally).
        /// </summary>
        public void ShowFailureFeedback()
        {
            // HUD fade out is handled by OnRunStatusChanged
            Debug.Log("[HUDController] Showing failure feedback.");
        }
    }
}

