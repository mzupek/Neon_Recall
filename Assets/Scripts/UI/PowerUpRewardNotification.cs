using NeonRecall.Core;
using NeonRecall.Game.Config;
using NeonRecall.Game.Pattern;
using NeonRecall.Game.Run;
using NeonRecall.PowerUps;
using NeonRecall.Progression;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.UI
{
    /// <summary>
    /// Shows a notification when a power-up is rewarded, pausing the game so the player can see and activate it.
    /// </summary>
    public class PowerUpRewardNotification : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject _notificationPanel;
        [SerializeField] private Image _powerUpIconImage;
        #if TMP_PRESENT || UNITY_TEXTMESHPRO
        [SerializeField] private TextMeshProUGUI _powerUpNameText;
        [SerializeField] private TextMeshProUGUI _messageText;
        #else
        [SerializeField] private UnityEngine.UI.Text _powerUpNameText;
        [SerializeField] private UnityEngine.UI.Text _messageText;
        #endif
        [SerializeField] private Button _continueButton;
        [SerializeField] private Button _activateButton;

        [Header("Settings")]
        [Tooltip("If true, pauses the game when a power-up is rewarded. If false, only shows notification without pausing.")]
        [SerializeField] private bool _pauseOnReward = true;

        [Tooltip("Duration to show notification before auto-closing (0 = never auto-close).")]
        [SerializeField] private float _autoCloseDuration = 0f;

        [Tooltip("If true, automatically closes notification after activating power-up.")]
        [SerializeField] private bool _closeAfterActivation = true;
        [SerializeField] private GameplayFeatureFlags _featureFlags;

        [Tooltip("In Endless Arcade the reward is a non-pausing toast that auto-dismisses after this many seconds (power-up goes straight to inventory). Pausing would freeze the level-up transition coroutines.")]
        [SerializeField] private float _arcadeToastDuration = 2.5f;

        private PowerUpRewardSystem _rewardSystem;
        private PowerUpManager _powerUpManager;
        private ProgressionManager _progressionManager;
        private GameStateManager _gameStateManager;
        private PowerUpType _currentRewardedPowerUp;
        private bool _wasPausedByThis = false;

        private bool _isInitialized = false;

        // The panel is often this component's own GameObject, so it must be hidden via
        // CanvasGroup - deactivating ourselves would kill event subscriptions and Invokes.
        private CanvasGroup _panelCanvasGroup;

        // Lightweight non-blocking toast used during Endless Arcade runs (built on demand)
        private GameObject _toastRoot;
        private CanvasGroup _toastCanvasGroup;
        private Image _toastIcon;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        private TextMeshProUGUI _toastText;
#endif
        private Coroutine _toastCoroutine;

        private void Awake()
        {
            Debug.Log("[PowerUpRewardNotification] ===== AWAKE START =====");
            Debug.Log($"[PowerUpRewardNotification] GameObject: {gameObject.name}, ActiveSelf: {gameObject.activeSelf}, ActiveInHierarchy: {gameObject.activeInHierarchy}, Script Enabled: {enabled}");
            
            // Check if parent is disabled
            Transform parent = transform.parent;
            if (parent != null)
            {
                Debug.Log($"[PowerUpRewardNotification] Parent: {parent.name}, Parent ActiveSelf: {parent.gameObject.activeSelf}, Parent ActiveInHierarchy: {parent.gameObject.activeInHierarchy}");
            }
            
            Initialize();
        }

        private void Start()
        {
            // Ensure initialization happens even if Awake() didn't run (e.g., GameObject was disabled)
            if (!_isInitialized)
            {
                Debug.LogWarning("[PowerUpRewardNotification] Start() called but not initialized - initializing now...");
                Initialize();
            }
        }

        private void Initialize()
        {
            if (_isInitialized)
            {
                Debug.Log("[PowerUpRewardNotification] Already initialized, skipping...");
                return;
            }

            // Auto-find references
            if (_rewardSystem == null)
                _rewardSystem = FindObjectOfType<PowerUpRewardSystem>();

            if (_powerUpManager == null)
                _powerUpManager = FindObjectOfType<PowerUpManager>();

            if (_progressionManager == null)
                _progressionManager = FindObjectOfType<ProgressionManager>();

            if (_gameStateManager == null)
                _gameStateManager = GameStateManager.Instance;

            // Diagnostic logging
            Debug.Log($"[PowerUpRewardNotification] References - RewardSystem: {(_rewardSystem != null ? "Found" : "NULL")}, " +
                     $"PowerUpManager: {(_powerUpManager != null ? "Found" : "NULL")}, " +
                     $"ProgressionManager: {(_progressionManager != null ? "Found" : "NULL")}, " +
                     $"GameStateManager: {(_gameStateManager != null ? "Found" : "NULL")}, " +
                     $"NotificationPanel: {(_notificationPanel != null ? "Assigned" : "NULL")}");

            if (_notificationPanel == null)
            {
                Debug.LogError("[PowerUpRewardNotification] ✗ Notification Panel GameObject is NULL! Please assign it in the Inspector.");
            }

            // Wire up buttons
            if (_continueButton != null)
            {
                _continueButton.onClick.AddListener(OnContinueClicked);
                Debug.Log("[PowerUpRewardNotification] Continue button wired up.");
            }
            else
            {
                Debug.LogWarning("[PowerUpRewardNotification] Continue button is NULL!");
            }

            if (_activateButton != null)
            {
                _activateButton.onClick.AddListener(OnActivateClicked);
                Debug.Log($"[PowerUpRewardNotification] Activate button wired up. Button enabled: {_activateButton.enabled}, Interactable: {_activateButton.interactable}, GameObject active: {_activateButton.gameObject.activeSelf}");
                
            }
            else
            {
                Debug.LogWarning("[PowerUpRewardNotification] Activate button is NULL!");
            }

            // CRITICAL: Subscribe to events
            SubscribeToEvents();

            // Also subscribe to EventBus as a fallback (more reliable)
            SubscribeToEventBus();

            // Initially hide notification panel (but keep this GameObject enabled so events work)
            HidePanel();
            Debug.Log("[PowerUpRewardNotification] Notification panel initially hidden (GameObject remains enabled for event subscription).");
            
            _isInitialized = true;
            Debug.Log("[PowerUpRewardNotification] ===== INITIALIZATION COMPLETE =====");
        }

        private void OnEnable()
        {
            Debug.Log("[PowerUpRewardNotification] OnEnable called - Ensuring initialization and event subscription...");
            // Ensure initialization happens
            if (!_isInitialized)
            {
                Initialize();
            }
            // Re-subscribe in case events were unsubscribed (defensive)
            SubscribeToEvents();
            SubscribeToEventBus();
        }

        private void OnDisable()
        {
            Debug.Log("[PowerUpRewardNotification] OnDisable called - Unsubscribing from events...");
            // Unsubscribe from events
            UnsubscribeFromEvents();
            UnsubscribeFromEventBus();
        }

        private void SubscribeToEvents()
        {
            if (_rewardSystem != null)
            {
                // Unsubscribe first to avoid duplicate subscriptions
                UnsubscribeFromEvents();
                
                _rewardSystem.OnPowerUpRewarded += OnPowerUpRewarded;
                _rewardSystem.OnPowerUpUnlockedAndRewarded += OnPowerUpUnlockedAndRewarded;
                
                Debug.Log("[PowerUpRewardNotification] ✓ Subscribed to PowerUpRewardSystem instance events (OnPowerUpRewarded and OnPowerUpUnlockedAndRewarded)");
            }
            else
            {
                Debug.LogWarning("[PowerUpRewardNotification] ⚠ PowerUpRewardSystem is NULL - will rely on EventBus subscription instead.");
            }
        }

        private void UnsubscribeFromEvents()
        {
            if (_rewardSystem != null)
            {
                _rewardSystem.OnPowerUpRewarded -= OnPowerUpRewarded;
                _rewardSystem.OnPowerUpUnlockedAndRewarded -= OnPowerUpUnlockedAndRewarded;
            }
        }

        private void SubscribeToEventBus()
        {
            // Subscribe to EventBus events (more reliable than instance events).
            // Unsubscribe first so repeated Awake/OnEnable calls never stack duplicates.
            EventBus.OnPowerUpRewarded -= OnPowerUpRewarded;
            EventBus.OnPowerUpRewarded += OnPowerUpRewarded;
            EventBus.OnPowerUpUnlockedAndRewarded -= OnPowerUpUnlockedAndRewarded;
            EventBus.OnPowerUpUnlockedAndRewarded += OnPowerUpUnlockedAndRewarded;
            
            Debug.Log("[PowerUpRewardNotification] ✓ Subscribed to EventBus events (OnPowerUpRewarded and OnPowerUpUnlockedAndRewarded)");
        }

        private void UnsubscribeFromEventBus()
        {
            EventBus.OnPowerUpRewarded -= OnPowerUpRewarded;
            EventBus.OnPowerUpUnlockedAndRewarded -= OnPowerUpUnlockedAndRewarded;
        }

        private void OnPowerUpRewarded(PowerUpType powerUpType)
        {
            if (!ArePowerUpsEnabled()) return;
            Debug.Log($"[PowerUpRewardNotification] ===== OnPowerUpRewarded EVENT RECEIVED: {powerUpType} =====");
            ShowNotification(powerUpType, wasUnlocked: false);
        }

        private void OnPowerUpUnlockedAndRewarded(PowerUpType powerUpType)
        {
            if (!ArePowerUpsEnabled()) return;
            Debug.Log($"[PowerUpRewardNotification] ===== OnPowerUpUnlockedAndRewarded EVENT RECEIVED: {powerUpType} =====");
            ShowNotification(powerUpType, wasUnlocked: true);
        }

        /// <summary>
        /// Shows notification for a power-up that player wants to activate manually.
        /// Used when player clicks a power-up button in the panel.
        /// Does not pause the game (player is already in control).
        /// </summary>
        public void ShowNotificationForPowerUp(PowerUpType powerUpType, bool wasUnlocked = false)
        {
            if (!ArePowerUpsEnabled()) return;
            // Don't pause for manual activation (player is already in control)
            bool originalPauseSetting = _pauseOnReward;
            _pauseOnReward = false; // Temporarily disable pause for manual activation
            
            ShowNotification(powerUpType, wasUnlocked);
            
            // Restore original setting
            _pauseOnReward = originalPauseSetting;
        }

        private void ShowNotification(PowerUpType powerUpType, bool wasUnlocked)
        {
            if (!ArePowerUpsEnabled()) return;
            Debug.Log($"[PowerUpRewardNotification] ===== ShowNotification CALLED: {powerUpType}, wasUnlocked={wasUnlocked} =====");
            
            if (_notificationPanel == null)
            {
                Debug.LogError("[PowerUpRewardNotification] ✗ Cannot show notification - Notification Panel is NULL!");
                return;
            }

            _currentRewardedPowerUp = powerUpType;

            // Endless Arcade: never touch the modal panel or pause (timeScale=0 would
            // freeze the level-up transition coroutines). Show a small self-contained
            // toast instead - the power-up is already in inventory.
            if (IsEndlessArcadeRunActive())
            {
                ShowArcadeToast(powerUpType, wasUnlocked);
                return;
            }

            bool pauseThisTime = _pauseOnReward;

            // Get power-up asset for icon and name
            PowerUpBase powerUpAsset = _powerUpManager?.FindPowerUpAsset(powerUpType);
            string powerUpName = powerUpAsset != null ? powerUpAsset.name : powerUpType.ToString();

            // Update UI
            if (_powerUpIconImage != null && powerUpAsset != null && powerUpAsset.Icon != null)
            {
                _powerUpIconImage.sprite = powerUpAsset.Icon;
                _powerUpIconImage.enabled = true;
            }
            else if (_powerUpIconImage != null)
            {
                _powerUpIconImage.enabled = false;
            }

            if (_powerUpNameText != null)
            {
                _powerUpNameText.text = powerUpName;
            }

            if (_messageText != null)
            {
                if (wasUnlocked)
                {
                    _messageText.text = $"New Power-Up Unlocked!\n{powerUpName} added to your inventory.\n\nClick 'Activate Now' to use it, or 'Continue' to save it for later.";
                }
                else
                {
                    _messageText.text = $"Power-Up Rewarded!\n{powerUpName} added to your inventory.\n\nClick 'Activate Now' to use it, or 'Continue' to save it for later.";
                }
            }

            // Update activate button state (only enable if power-up is in inventory and not on cooldown)
            if (_activateButton != null && _powerUpManager != null)
            {
                bool hasInInventory = _powerUpManager.HasPowerUpInInventory(powerUpType);
                bool isOnCooldown = _powerUpManager.IsOnCooldown(powerUpType);
                _activateButton.interactable = hasInInventory && !isOnCooldown;

                if (!hasInInventory)
                {
                    Debug.LogWarning($"[PowerUpRewardNotification] Power-up {powerUpType} not in inventory - activate button disabled.");
                }
                else if (isOnCooldown)
                {
                    Debug.LogWarning($"[PowerUpRewardNotification] Power-up {powerUpType} is on cooldown - activate button disabled.");
                }
            }

            // CRITICAL: Check Canvas structure - the panel MUST be a child of a Canvas
            Canvas notificationCanvas = _notificationPanel.GetComponentInParent<Canvas>();
            Canvas rootCanvas = _notificationPanel.GetComponentInParent<Canvas>(true);
            Canvas panelCanvas = _notificationPanel.GetComponent<Canvas>();
            
            Debug.Log($"[PowerUpRewardNotification] ===== CANVAS DIAGNOSTICS =====");
            Debug.Log($"[PowerUpRewardNotification] Panel GameObject: {_notificationPanel.name}");
            Debug.Log($"[PowerUpRewardNotification] Panel has Canvas component: {(panelCanvas != null ? "YES" : "NO")}");
            Debug.Log($"[PowerUpRewardNotification] Panel parent Canvas (active): {(notificationCanvas != null ? notificationCanvas.name : "NULL")}");
            Debug.Log($"[PowerUpRewardNotification] Panel parent Canvas (any): {(rootCanvas != null ? rootCanvas.name : "NULL")}");
            
            // Check if panel is a root GameObject (no parent)
            if (_notificationPanel.transform.parent == null)
            {
                Debug.LogError("[PowerUpRewardNotification] ✗ CRITICAL: Notification panel is a ROOT GameObject (no parent)! It must be a child of a Canvas. This will cause rendering issues.");
            }
            else
            {
                Debug.Log($"[PowerUpRewardNotification] Panel parent: {_notificationPanel.transform.parent.name}");
            }
            
            // Check if this GameObject itself has a Canvas (unusual but possible)
            Canvas thisCanvas = GetComponent<Canvas>();
            if (thisCanvas != null)
            {
                Debug.LogWarning($"[PowerUpRewardNotification] ⚠ This GameObject ({gameObject.name}) has a Canvas component! This is unusual. Canvas: {thisCanvas.name}, RenderMode: {thisCanvas.renderMode}, SortingOrder: {thisCanvas.sortingOrder}");
            }
            
            if (notificationCanvas != null)
            {
                // Ensure the notification Canvas is on top (high sorting order)
                if (notificationCanvas.sortingOrder < 100)
                {
                    notificationCanvas.sortingOrder = 100;
                    Debug.Log($"[PowerUpRewardNotification] Set Canvas sorting order to 100 for visibility.");
                }
                Debug.Log($"[PowerUpRewardNotification] Canvas RenderMode: {notificationCanvas.renderMode}, SortingOrder: {notificationCanvas.sortingOrder}");
            }
            else if (rootCanvas != null)
            {
                Debug.LogWarning($"[PowerUpRewardNotification] ⚠ Panel is on Canvas but it's inactive: {rootCanvas.name}, Sorting Order: {rootCanvas.sortingOrder}");
                // Try to enable the Canvas
                if (!rootCanvas.gameObject.activeInHierarchy)
                {
                    rootCanvas.gameObject.SetActive(true);
                    Debug.Log($"[PowerUpRewardNotification] Enabled parent Canvas: {rootCanvas.name}");
                }
            }
            else
            {
                Debug.LogError("[PowerUpRewardNotification] ✗ CRITICAL: Notification panel is NOT under any Canvas! It will not render. Please move it under a Canvas in the hierarchy.");
            }
            Debug.Log($"[PowerUpRewardNotification] ===== END CANVAS DIAGNOSTICS =====");

            // Ensure panel RectTransform is properly positioned and scaled
            RectTransform panelRect = _notificationPanel.GetComponent<RectTransform>();
            if (panelRect != null)
            {
                // CRITICAL FIX: Ensure scale is exactly Vector3.one (not 0.49 or any other value)
                if (panelRect.localScale != Vector3.one)
                {
                    Vector3 oldScale = panelRect.localScale;
                    panelRect.localScale = Vector3.one;
                    Debug.Log($"[PowerUpRewardNotification] ✓ FIXED panel scale: {oldScale} → {Vector3.one}");
                }
                
                // Ensure panel is centered on screen (if anchors are set to center)
                // Check if anchors are centered (0.5, 0.5)
                if (panelRect.anchorMin == new Vector2(0.5f, 0.5f) && panelRect.anchorMax == new Vector2(0.5f, 0.5f))
                {
                    // Center the panel
                    panelRect.anchoredPosition = Vector2.zero;
                    Debug.Log($"[PowerUpRewardNotification] Centered panel position (anchors are center).");
                }
                
                // Log position and size for debugging
                Debug.Log($"[PowerUpRewardNotification] Panel Position: {panelRect.anchoredPosition}, Size: {panelRect.sizeDelta}, Scale: {panelRect.localScale}, World Position: {panelRect.position}");
                Debug.Log($"[PowerUpRewardNotification] Panel Anchors: Min={panelRect.anchorMin}, Max={panelRect.anchorMax}, Pivot={panelRect.pivot}");
            }
            
            // Check for CanvasGroup that might be blocking visibility
            CanvasGroup panelCanvasGroup = _notificationPanel.GetComponent<CanvasGroup>();
            if (panelCanvasGroup != null)
            {
                if (panelCanvasGroup.alpha <= 0f)
                {
                    panelCanvasGroup.alpha = 1f;
                    Debug.Log($"[PowerUpRewardNotification] ✓ FIXED CanvasGroup alpha from {panelCanvasGroup.alpha} to 1.0");
                }
                if (!panelCanvasGroup.interactable)
                {
                    panelCanvasGroup.interactable = true;
                    Debug.Log($"[PowerUpRewardNotification] ✓ Enabled CanvasGroup interactable");
                }
                if (!panelCanvasGroup.blocksRaycasts)
                {
                    panelCanvasGroup.blocksRaycasts = true;
                    Debug.Log($"[PowerUpRewardNotification] ✓ Enabled CanvasGroup blocksRaycasts");
                }
                Debug.Log($"[PowerUpRewardNotification] CanvasGroup state - Alpha: {panelCanvasGroup.alpha}, Interactable: {panelCanvasGroup.interactable}, BlocksRaycasts: {panelCanvasGroup.blocksRaycasts}");
            }

            // CRITICAL: Diagnose button visibility issues
            Debug.Log($"[PowerUpRewardNotification] ===== BUTTON DIAGNOSTICS =====");
            
            // Check Continue Button
            if (_continueButton != null)
            {
                GameObject continueBtnObj = _continueButton.gameObject;
                RectTransform continueRect = continueBtnObj.GetComponent<RectTransform>();
                Image continueImage = continueBtnObj.GetComponent<Image>();
                CanvasGroup continueCanvasGroup = continueBtnObj.GetComponent<CanvasGroup>();
                
                Debug.Log($"[PowerUpRewardNotification] Continue Button:");
                Debug.Log($"  GameObject: {continueBtnObj.name}, ActiveSelf: {continueBtnObj.activeSelf}, ActiveInHierarchy: {continueBtnObj.activeInHierarchy}");
                Debug.Log($"  Parent: {(continueBtnObj.transform.parent != null ? continueBtnObj.transform.parent.name : "NULL")}");
                
                if (continueRect != null)
                {
                    Debug.Log($"  RectTransform - Position: {continueRect.anchoredPosition}, Size: {continueRect.sizeDelta}, Scale: {continueRect.localScale}");
                    Debug.Log($"  RectTransform - Anchors: Min={continueRect.anchorMin}, Max={continueRect.anchorMax}, Pivot={continueRect.pivot}");
                    Debug.Log($"  RectTransform - World Position: {continueRect.position}");
                    
                    // Check if button is within panel bounds
                    if (panelRect != null)
                    {
                        Vector2 panelMin = panelRect.anchoredPosition - panelRect.sizeDelta * 0.5f;
                        Vector2 panelMax = panelRect.anchoredPosition + panelRect.sizeDelta * 0.5f;
                        Vector2 btnPos = continueRect.anchoredPosition;
                        bool withinBounds = btnPos.x >= panelMin.x && btnPos.x <= panelMax.x && btnPos.y >= panelMin.y && btnPos.y <= panelMax.y;
                        Debug.Log($"  Within Panel Bounds: {withinBounds} (Panel: {panelMin} to {panelMax}, Button: {btnPos})");
                    }
                }
                else
                {
                    Debug.LogError("  ✗ Continue button has NO RectTransform!");
                }
                
                if (continueImage != null)
                {
                    Debug.Log($"  Image - Enabled: {continueImage.enabled}, Color: {continueImage.color}, Sprite: {(continueImage.sprite != null ? continueImage.sprite.name : "NULL")}");
                }
                else
                {
                    Debug.LogWarning("  ⚠ Continue button has NO Image component!");
                }
                
                if (continueCanvasGroup != null)
                {
                    Debug.Log($"  CanvasGroup - Alpha: {continueCanvasGroup.alpha}, Interactable: {continueCanvasGroup.interactable}, BlocksRaycasts: {continueCanvasGroup.blocksRaycasts}");
                }
                
                Debug.Log($"  Button Component - Enabled: {_continueButton.enabled}, Interactable: {_continueButton.interactable}");
                
                // Fix common issues
                if (!continueBtnObj.activeSelf)
                {
                    continueBtnObj.SetActive(true);
                    Debug.Log("  ✓ FIXED: Activated Continue button GameObject");
                }
                
                if (continueRect != null && continueRect.localScale != Vector3.one)
                {
                    Vector3 oldScale = continueRect.localScale;
                    continueRect.localScale = Vector3.one;
                    Debug.Log($"  ✓ FIXED: Continue button scale: {oldScale} → {Vector3.one}");
                }
                
                if (continueCanvasGroup != null)
                {
                    if (continueCanvasGroup.alpha <= 0f) { continueCanvasGroup.alpha = 1f; Debug.Log("  ✓ FIXED: Continue button CanvasGroup alpha set to 1"); }
                    if (!continueCanvasGroup.interactable) { continueCanvasGroup.interactable = true; Debug.Log("  ✓ FIXED: Continue button CanvasGroup interactable enabled"); }
                    if (!continueCanvasGroup.blocksRaycasts) { continueCanvasGroup.blocksRaycasts = true; Debug.Log("  ✓ FIXED: Continue button CanvasGroup blocksRaycasts enabled"); }
                }
                
                if (continueImage != null && !continueImage.enabled)
                {
                    continueImage.enabled = true;
                    Debug.Log("  ✓ FIXED: Continue button Image enabled");
                }
            }
            else
            {
                Debug.LogError("[PowerUpRewardNotification] ✗ Continue Button is NULL!");
            }
            
            // Check Activate Button
            if (_activateButton != null)
            {
                GameObject activateBtnObj = _activateButton.gameObject;
                RectTransform activateRect = activateBtnObj.GetComponent<RectTransform>();
                Image activateImage = activateBtnObj.GetComponent<Image>();
                CanvasGroup activateCanvasGroup = activateBtnObj.GetComponent<CanvasGroup>();
                
                Debug.Log($"[PowerUpRewardNotification] Activate Button:");
                Debug.Log($"  GameObject: {activateBtnObj.name}, ActiveSelf: {activateBtnObj.activeSelf}, ActiveInHierarchy: {activateBtnObj.activeInHierarchy}");
                Debug.Log($"  Parent: {(activateBtnObj.transform.parent != null ? activateBtnObj.transform.parent.name : "NULL")}");
                
                if (activateRect != null)
                {
                    Debug.Log($"  RectTransform - Position: {activateRect.anchoredPosition}, Size: {activateRect.sizeDelta}, Scale: {activateRect.localScale}");
                    Debug.Log($"  RectTransform - Anchors: Min={activateRect.anchorMin}, Max={activateRect.anchorMax}, Pivot={activateRect.pivot}");
                    Debug.Log($"  RectTransform - World Position: {activateRect.position}");
                    
                    // Check if button is within panel bounds
                    if (panelRect != null)
                    {
                        Vector2 panelMin = panelRect.anchoredPosition - panelRect.sizeDelta * 0.5f;
                        Vector2 panelMax = panelRect.anchoredPosition + panelRect.sizeDelta * 0.5f;
                        Vector2 btnPos = activateRect.anchoredPosition;
                        bool withinBounds = btnPos.x >= panelMin.x && btnPos.x <= panelMax.x && btnPos.y >= panelMin.y && btnPos.y <= panelMax.y;
                        Debug.Log($"  Within Panel Bounds: {withinBounds} (Panel: {panelMin} to {panelMax}, Button: {btnPos})");
                    }
                }
                else
                {
                    Debug.LogError("  ✗ Activate button has NO RectTransform!");
                }
                
                if (activateImage != null)
                {
                    Debug.Log($"  Image - Enabled: {activateImage.enabled}, Color: {activateImage.color}, Sprite: {(activateImage.sprite != null ? activateImage.sprite.name : "NULL")}");
                }
                else
                {
                    Debug.LogWarning("  ⚠ Activate button has NO Image component!");
                }
                
                if (activateCanvasGroup != null)
                {
                    Debug.Log($"  CanvasGroup - Alpha: {activateCanvasGroup.alpha}, Interactable: {activateCanvasGroup.interactable}, BlocksRaycasts: {activateCanvasGroup.blocksRaycasts}");
                }
                
                Debug.Log($"  Button Component - Enabled: {_activateButton.enabled}, Interactable: {_activateButton.interactable}");
                
                // Fix common issues
                if (!activateBtnObj.activeSelf)
                {
                    activateBtnObj.SetActive(true);
                    Debug.Log("  ✓ FIXED: Activated Activate button GameObject");
                }
                
                if (activateRect != null && activateRect.localScale != Vector3.one)
                {
                    Vector3 oldScale = activateRect.localScale;
                    activateRect.localScale = Vector3.one;
                    Debug.Log($"  ✓ FIXED: Activate button scale: {oldScale} → {Vector3.one}");
                }
                
                if (activateCanvasGroup != null)
                {
                    if (activateCanvasGroup.alpha <= 0f) { activateCanvasGroup.alpha = 1f; Debug.Log("  ✓ FIXED: Activate button CanvasGroup alpha set to 1"); }
                    if (!activateCanvasGroup.interactable) { activateCanvasGroup.interactable = true; Debug.Log("  ✓ FIXED: Activate button CanvasGroup interactable enabled"); }
                    if (!activateCanvasGroup.blocksRaycasts) { activateCanvasGroup.blocksRaycasts = true; Debug.Log("  ✓ FIXED: Activate button CanvasGroup blocksRaycasts enabled"); }
                }
                
                if (activateImage != null && !activateImage.enabled)
                {
                    activateImage.enabled = true;
                    Debug.Log("  ✓ FIXED: Activate button Image enabled");
                }
            }
            else
            {
                Debug.LogError("[PowerUpRewardNotification] ✗ Activate Button is NULL!");
            }
            
            Debug.Log($"[PowerUpRewardNotification] ===== END BUTTON DIAGNOSTICS =====");

            // CRITICAL FIX: If this GameObject is the panel itself and has no Canvas parent, try to find or create one
            if (_notificationPanel.transform.parent == null)
            {
                Debug.LogError("[PowerUpRewardNotification] ✗ Panel has no parent Canvas! Attempting to find HUD Canvas...");
                
                // Try to find the HUD Canvas
                Canvas hudCanvas = GameObject.Find("Canvas HUD")?.GetComponent<Canvas>();
                if (hudCanvas == null)
                {
                    // Try to find any Canvas in the scene
                    Canvas anyCanvas = FindObjectOfType<Canvas>();
                    if (anyCanvas != null)
                    {
                        Debug.LogWarning($"[PowerUpRewardNotification] Found Canvas: {anyCanvas.name} - moving panel under it.");
                        _notificationPanel.transform.SetParent(anyCanvas.transform, false);
                        Debug.Log($"[PowerUpRewardNotification] ✓ Moved panel under Canvas: {anyCanvas.name}");
                    }
                    else
                    {
                        Debug.LogError("[PowerUpRewardNotification] ✗ No Canvas found in scene! Panel will not render. Please manually move PowerUpRewardNotification under a Canvas in the Unity Editor.");
                    }
                }
                else
                {
                    Debug.LogWarning($"[PowerUpRewardNotification] Found HUD Canvas: {hudCanvas.name} - moving panel under it.");
                    _notificationPanel.transform.SetParent(hudCanvas.transform, false);
                    Debug.Log($"[PowerUpRewardNotification] ✓ Moved panel under HUD Canvas: {hudCanvas.name}");
                }
            }

            // Show notification panel
            ShowPanel();
            Debug.Log($"[PowerUpRewardNotification] ✓ Notification panel activated and shown for {powerUpType}");
            
            // Disable PowerUpPanel buttons while notification is showing (prevents accidental clicks)
            DisablePowerUpPanelButtons();

            // CRITICAL: Preserve pattern BEFORE pausing (for RevealPowerUp replay)
            // This ensures the pattern is available even if StartNewRound() cleared it
            var patternManager = FindObjectOfType<PatternManager>();
            if (patternManager != null)
            {
                patternManager.PreservePatternForReplay();
                
            }
            
            // CRITICAL: Stop any active pattern playback BEFORE pausing
            // This prevents paused coroutines from completing instantly when game resumes
            if (pauseThisTime && patternManager != null)
            {
                var sequencePlayer = FindObjectOfType<SequencePlayer>();
                if (sequencePlayer != null && sequencePlayer.IsPlaying)
                {
                    Debug.LogWarning("[PowerUpRewardNotification] Stopping active pattern playback before pausing for notification.");
                    sequencePlayer.StopPlayback();
                    
                }
            }

            // Pause game if enabled (never in Endless Arcade)
            if (pauseThisTime && _gameStateManager != null && _gameStateManager.CurrentState == GameState.Playing)
            {
                _wasPausedByThis = true;
                _gameStateManager.PauseGame();
                Debug.Log($"[PowerUpRewardNotification] Game paused for power-up reward: {powerUpType}");
            }
            else if (pauseThisTime)
            {
                Debug.LogWarning($"[PowerUpRewardNotification] Pause requested but GameStateManager is NULL or game is not Playing (CurrentState: {(_gameStateManager != null ? _gameStateManager.CurrentState.ToString() : "NULL")})");
                // Even if we can't pause, still show the notification
                Debug.Log($"[PowerUpRewardNotification] Showing notification without pause (game state: {(_gameStateManager != null ? _gameStateManager.CurrentState.ToString() : "NULL")})");
            }

            // Auto-close after duration if set
            if (_autoCloseDuration > 0f)
            {
                Invoke(nameof(OnContinueClicked), _autoCloseDuration);
            }
        }

        private bool ArePowerUpsEnabled()
        {
            return _featureFlags == null || _featureFlags.powerUpsEnabled;
        }

        /// <summary>
        /// True while an Endless Arcade run is in progress - rewards must not pause there.
        /// </summary>
        private bool IsEndlessArcadeRunActive()
        {
            var runController = FindObjectOfType<RunController>();
            return runController != null && runController.IsEndlessArcadeMode &&
                   runController.Status == RunStatus.Active;
        }

        /// <summary>
        /// Shows the panel. When the panel is this component's own GameObject we use a
        /// CanvasGroup instead of SetActive so we never deactivate ourselves (which would
        /// break event subscriptions and pending Invokes).
        /// </summary>
        private void ShowPanel()
        {
            SetPanelVisible(true);
        }

        private void HidePanel()
        {
            SetPanelVisible(false);
        }

        private void SetPanelVisible(bool visible)
        {
            if (_notificationPanel == null)
            {
                return;
            }

            if (_notificationPanel != gameObject)
            {
                _notificationPanel.SetActive(visible);
                return;
            }

            if (_panelCanvasGroup == null)
            {
                _panelCanvasGroup = _notificationPanel.GetComponent<CanvasGroup>();
                if (_panelCanvasGroup == null)
                {
                    _panelCanvasGroup = _notificationPanel.AddComponent<CanvasGroup>();
                }
            }

            _panelCanvasGroup.alpha = visible ? 1f : 0f;
            _panelCanvasGroup.interactable = visible;
            _panelCanvasGroup.blocksRaycasts = visible;
        }

        /// <summary>
        /// Small non-blocking toast for Endless Arcade: icon + "POWER-UP EARNED" banner
        /// near the top of the screen, auto-fades, never pauses or intercepts input.
        /// Built at runtime so it needs no scene setup.
        /// </summary>
        private void ShowArcadeToast(PowerUpType powerUpType, bool wasUnlocked)
        {
            BuildToastIfNeeded();
            if (_toastRoot == null)
            {
                return;
            }

            PowerUpBase powerUpAsset = _powerUpManager != null ? _powerUpManager.FindPowerUpAsset(powerUpType) : null;
            string displayName = powerUpAsset != null && !string.IsNullOrEmpty(powerUpAsset.PowerUpName)
                ? powerUpAsset.PowerUpName
                : powerUpType.ToString();

#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_toastText != null)
            {
                string header = wasUnlocked ? "NEW POWER-UP UNLOCKED" : "POWER-UP EARNED";
                _toastText.text = $"{header}\n<size=140%>{displayName.ToUpperInvariant()}</size>";
            }
#endif

            if (_toastIcon != null)
            {
                Sprite icon = powerUpAsset != null ? powerUpAsset.Icon : null;
                _toastIcon.sprite = icon;
                _toastIcon.enabled = icon != null;
            }

            _toastRoot.SetActive(true);
            if (_toastCoroutine != null)
            {
                StopCoroutine(_toastCoroutine);
            }
            _toastCoroutine = StartCoroutine(ToastRoutine());

            Debug.Log($"[PowerUpRewardNotification] Arcade toast shown for {powerUpType} (non-pausing).");
        }

        private System.Collections.IEnumerator ToastRoutine()
        {
            const float fadeIn = 0.2f;
            const float fadeOut = 0.45f;
            float hold = Mathf.Max(0.5f, _arcadeToastDuration - fadeIn - fadeOut);

            float elapsed = 0f;
            while (elapsed < fadeIn)
            {
                elapsed += Time.deltaTime;
                _toastCanvasGroup.alpha = Mathf.Clamp01(elapsed / fadeIn);
                yield return null;
            }

            yield return new WaitForSeconds(hold);

            elapsed = 0f;
            while (elapsed < fadeOut)
            {
                elapsed += Time.deltaTime;
                _toastCanvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / fadeOut);
                yield return null;
            }

            _toastRoot.SetActive(false);
            _toastCoroutine = null;
        }

        private void BuildToastIfNeeded()
        {
            if (_toastRoot != null)
            {
                return;
            }

            // Parent to the surrounding canvas, NOT to this GameObject - the panel's
            // CanvasGroup (alpha 0 while hidden) would make the toast invisible.
            Transform parent = transform.parent;
            if (parent == null)
            {
                Canvas anyCanvas = FindObjectOfType<Canvas>();
                if (anyCanvas == null)
                {
                    Debug.LogWarning("[PowerUpRewardNotification] No canvas found for arcade toast.");
                    return;
                }
                parent = anyCanvas.transform;
            }

            _toastRoot = new GameObject("PowerUpToast", typeof(RectTransform));
            var rootRect = (RectTransform)_toastRoot.transform;
            rootRect.SetParent(parent, false);
            rootRect.anchorMin = new Vector2(0.5f, 1f);
            rootRect.anchorMax = new Vector2(0.5f, 1f);
            rootRect.pivot = new Vector2(0.5f, 1f);
            rootRect.anchoredPosition = new Vector2(0f, -130f);
            rootRect.sizeDelta = new Vector2(520f, 96f);

            _toastCanvasGroup = _toastRoot.AddComponent<CanvasGroup>();
            _toastCanvasGroup.alpha = 0f;
            _toastCanvasGroup.interactable = false;
            _toastCanvasGroup.blocksRaycasts = false;

            var bgGo = new GameObject("Background", typeof(RectTransform));
            var bgRect = (RectTransform)bgGo.transform;
            bgRect.SetParent(rootRect, false);
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            var bgImage = bgGo.AddComponent<Image>();
            bgImage.color = new Color(0.05f, 0.05f, 0.12f, 0.85f);
            bgImage.raycastTarget = false;

            var iconGo = new GameObject("Icon", typeof(RectTransform));
            var iconRect = (RectTransform)iconGo.transform;
            iconRect.SetParent(rootRect, false);
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(14f, 0f);
            iconRect.sizeDelta = new Vector2(68f, 68f);
            _toastIcon = iconGo.AddComponent<Image>();
            _toastIcon.preserveAspect = true;
            _toastIcon.raycastTarget = false;
            _toastIcon.enabled = false;

#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var textGo = new GameObject("Text", typeof(RectTransform));
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(rootRect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(94f, 6f);
            textRect.offsetMax = new Vector2(-14f, -6f);
            _toastText = textGo.AddComponent<TextMeshProUGUI>();
            _toastText.fontSize = 22f;
            _toastText.fontStyle = FontStyles.Bold;
            _toastText.alignment = TextAlignmentOptions.Left;
            _toastText.color = new Color(1f, 0.9f, 0.4f, 1f);
            _toastText.raycastTarget = false;
#endif

            _toastRoot.SetActive(false);
        }

        private void OnContinueClicked()
        {
            // Hide notification
            HidePanel();

            // Resume game if we paused it
            if (_wasPausedByThis && _gameStateManager != null && _gameStateManager.CurrentState == GameState.Paused)
            {
                _gameStateManager.ResumeGame();
                _wasPausedByThis = false;
                Debug.Log("[PowerUpRewardNotification] Game resumed after power-up notification.");
            }

            // Re-enable PowerUpPanel buttons
            EnablePowerUpPanelButtons();

            // Cancel any pending auto-close
            CancelInvoke(nameof(OnContinueClicked));
        }
        
        /// <summary>
        /// Disables all buttons in the PowerUpPanel to prevent clicks while notification is showing.
        /// </summary>
        private void DisablePowerUpPanelButtons()
        {
            
            GameObject powerUpPanel = GameObject.Find("PowerUpPanel");
            if (powerUpPanel == null)
            {
                powerUpPanel = GameObject.Find("PowerUpButtons");
            }
            
            if (powerUpPanel != null)
            {
                Button[] buttons = powerUpPanel.GetComponentsInChildren<Button>(true);
                int disabledCount = 0;
                foreach (Button button in buttons)
                {
                    if (button != null)
                    {
                        button.interactable = false;
                        disabledCount++;
                    }
                }
                
                CanvasGroup canvasGroup = powerUpPanel.GetComponent<CanvasGroup>();
                if (canvasGroup != null)
                {
                    canvasGroup.interactable = false;
                }
                
                Debug.Log($"[PowerUpRewardNotification] Disabled {disabledCount} PowerUpPanel button(s) while notification is showing.");
                
            }
            else
            {
            }
        }
        
        /// <summary>
        /// Re-enables PowerUpPanel buttons after notification closes.
        /// Buttons will be re-enabled based on game state by PowerUpPanelController.
        /// </summary>
        private void EnablePowerUpPanelButtons()
        {
            GameObject powerUpPanel = GameObject.Find("PowerUpPanel");
            if (powerUpPanel == null)
            {
                powerUpPanel = GameObject.Find("PowerUpButtons");
            }
            
            if (powerUpPanel != null)
            {
                // Let PowerUpPanelController handle re-enabling based on game state
                // This ensures buttons are only enabled when game is playing
                var gameStateManager = FindObjectOfType<GameStateManager>();
                if (gameStateManager != null)
                {
                    // PowerUpPanelController will handle the update via its event subscriptions
                    Debug.Log("[PowerUpRewardNotification] PowerUpPanelController will re-enable buttons based on game state.");
                }
            }
        }

        private void OnActivateClicked()
        {
            
            Debug.Log("[PowerUpRewardNotification] ===== OnActivateClicked CALLED =====");
            
            if (_powerUpManager == null)
            {
                Debug.LogError("[PowerUpRewardNotification] Cannot activate power-up - PowerUpManager is null!");
                return;
            }

            // Always stop any active pattern playback (prevents conflicts)
            // This ensures power-ups that interact with playback (Reveal, SlowMo, Predict) have clean state
            var sequencePlayer = FindObjectOfType<SequencePlayer>();
            if (sequencePlayer != null && sequencePlayer.IsPlaying)
            {
                sequencePlayer.StopPlayback();
                Debug.Log("[PowerUpRewardNotification] Stopped active playback before power-up activation.");
                
            }
            
            // CRITICAL: Force resume FIRST, before any power-up activation
            // This ensures Time.timeScale and GameState are correct before power-ups run
            ForceResumeGame();
            
            // Disable PowerUpPanel buttons during activation
            DisablePowerUpPanelButtons();
            
            // Small delay to ensure state has propagated (critical for coroutines)
            StartCoroutine(ActivatePowerUpAfterResume());
        }

        private void ForceResumeGame()
        {
            
            // ALWAYS force timeScale to 1f first (most critical)
            Time.timeScale = 1f;
            
            // Then fix the game state if needed
            if (_gameStateManager != null)
            {
                // CRITICAL: Check if state was Paused BEFORE changing it
                bool wasPaused = (_gameStateManager.CurrentState == GameState.Paused);
                
                // Force state to Playing regardless of current state
                if (_gameStateManager.CurrentState != GameState.Playing)
                {
                    _gameStateManager.ChangeState(GameState.Playing);
                    Debug.Log($"[PowerUpRewardNotification] Forced state change to Playing (was: {_gameStateManager.CurrentState})");
                    
                }
                
                // CRITICAL: If state was Paused, call ResumeGame to fire OnGameResumed event
                // This must be called AFTER ChangeState to ensure events fire correctly
                if (wasPaused)
                {
                    // Temporarily set state back to Paused so ResumeGame() will fire the event
                    _gameStateManager.ChangeState(GameState.Paused);
                    _gameStateManager.ResumeGame();
                    
                }
            }
            
            _wasPausedByThis = false;
            
            Debug.Log($"[PowerUpRewardNotification] Game force-resumed. State: {(_gameStateManager != null ? _gameStateManager.CurrentState.ToString() : "NULL")}, TimeScale: {Time.timeScale:F2}");
        }

        private System.Collections.IEnumerator ActivatePowerUpAfterResume()
        {
            
            Debug.Log("[PowerUpRewardNotification] ActivatePowerUpAfterResume coroutine started.");
            
            // Wait one frame to ensure Time.timeScale and state have fully propagated
            yield return null;
            
            // Double-check everything is correct before activating
            if (Time.timeScale == 0f)
            {
                Debug.LogError("[PowerUpRewardNotification] Time.timeScale is still 0 after resume! Forcing to 1f.");
                Time.timeScale = 1f;
                
            }
            
            if (_gameStateManager != null && _gameStateManager.CurrentState != GameState.Playing)
            {
                Debug.LogError($"[PowerUpRewardNotification] Game state is still {_gameStateManager.CurrentState} after resume! Forcing to Playing.");
                _gameStateManager.ChangeState(GameState.Playing);
                
            }
            
            Debug.Log($"[PowerUpRewardNotification] Pre-activation check: State={(_gameStateManager != null ? _gameStateManager.CurrentState.ToString() : "NULL")}, TimeScale={Time.timeScale:F2}");
            
            // Now activate the power-up
            ActivatePowerUpNow();
        }

        private void ActivatePowerUpNow()
        {
            
            Debug.Log($"[PowerUpRewardNotification] ===== ActivatePowerUpNow CALLED: {_currentRewardedPowerUp} =====");
            
            // Try to activate the power-up
            bool success = _powerUpManager.ActivatePowerUpByType(_currentRewardedPowerUp);

            if (success)
            {
                Debug.Log($"[PowerUpRewardNotification] ✓ Successfully activated {_currentRewardedPowerUp} from notification.");

                // Close notification if enabled
                if (_closeAfterActivation)
                {
                    // Final safety check - should already be resumed, but double-check
                    if (Time.timeScale == 0f)
                    {
                        Debug.LogError("[PowerUpRewardNotification] Time.timeScale is 0 after activation! Forcing resume.");
                        Time.timeScale = 1f;
                        if (_gameStateManager != null)
                        {
                            _gameStateManager.ChangeState(GameState.Playing);
                        }
                    }
                    
                    // Close notification
                    HidePanel();
                    Debug.Log("[PowerUpRewardNotification] Notification panel closed.");
                    
                    // Re-enable PowerUpPanel buttons after notification closes
                    EnablePowerUpPanelButtons();
                    
                    CancelInvoke(nameof(OnContinueClicked));
                }
            }
            else
            {
                Debug.LogWarning($"[PowerUpRewardNotification] ✗ Failed to activate {_currentRewardedPowerUp} - check inventory or cooldown.");
                // Don't close notification on failure - let player see the error or try again
            }
        }
    }
}


