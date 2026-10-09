using NeonRecall.Core;
using NeonRecall.PowerUps;
using UnityEngine;
using UnityEngine.UI;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.UI
{
    /// <summary>
    /// Controller for power-up buttons in the UI.
    /// Handles button clicks and calls PowerUpManager to activate power-ups.
    /// Automatically updates button state based on inventory availability and cooldown.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class PowerUpButtonController : MonoBehaviour
    {
        [Header("Power-Up Configuration")]
        [Tooltip("The type of power-up this button activates.")]
        [SerializeField] private PowerUpType _powerUpType = PowerUpType.Reveal;

        [Header("References")]
        [SerializeField] private Button _button;
        [SerializeField] private PowerUpManager _powerUpManager;
        [SerializeField] private PowerUpRewardNotification _rewardNotification;
        
        [Header("Optional UI Elements")]
        [Tooltip("Optional text to display inventory count (e.g., 'x3').")]
        [SerializeField] private TextMeshProUGUI _countText;
        [Tooltip("Optional image overlay to show when button is disabled (e.g., cooldown overlay).")]
        [SerializeField] private Image _disabledOverlay;

        private void Awake()
        {
            // Get button component if not assigned
            if (_button == null)
                _button = GetComponent<Button>();

            // Find PowerUpManager if not assigned
            if (_powerUpManager == null)
                _powerUpManager = FindObjectOfType<PowerUpManager>();
            
            // Find notification system if not assigned
            if (_rewardNotification == null)
                _rewardNotification = FindObjectOfType<PowerUpRewardNotification>();

            // Auto-find count text if not assigned
            if (_countText == null)
            {
                Transform countTextTransform = transform.Find("CountText");
                if (countTextTransform != null)
                    _countText = countTextTransform.GetComponent<TextMeshProUGUI>();
            }

            // Auto-find disabled overlay if not assigned
            if (_disabledOverlay == null)
            {
                Transform overlayTransform = transform.Find("DisabledOverlay");
                if (overlayTransform != null)
                    _disabledOverlay = overlayTransform.GetComponent<Image>();
            }

            // Subscribe to button click
            if (_button != null)
            {
                _button.onClick.AddListener(OnButtonClicked);
            }
        }

        private void OnEnable()
        {
            // Subscribe to inventory and cooldown updates
            if (_powerUpManager != null)
            {
                _powerUpManager.OnInventoryUpdated += OnInventoryUpdated;
                _powerUpManager.OnCooldownUpdated += OnCooldownUpdated;
            }

            // Update button state on enable
            UpdateButtonState();
        }

        private void OnDisable()
        {
            // Unsubscribe from events
            if (_powerUpManager != null)
            {
                _powerUpManager.OnInventoryUpdated -= OnInventoryUpdated;
                _powerUpManager.OnCooldownUpdated -= OnCooldownUpdated;
            }
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(OnButtonClicked);
            }
        }

        /// <summary>
        /// Called when inventory count changes for any power-up.
        /// Updates button state if it's for this button's power-up type.
        /// </summary>
        private void OnInventoryUpdated(PowerUpType powerUpType, int newCount)
        {
            Debug.Log($"[PowerUpButtonController] ===== OnInventoryUpdated EVENT RECEIVED: {powerUpType}, count={newCount} =====");
            Debug.Log($"[PowerUpButtonController] This button's type: {_powerUpType}, Match: {powerUpType == _powerUpType}");
            
            if (powerUpType == _powerUpType)
            {
                Debug.Log($"[PowerUpButtonController] ✓ Match! Updating button state for {_powerUpType}");
                UpdateButtonState();
            }
            else
            {
                Debug.Log($"[PowerUpButtonController] No match - ignoring event (this button is for {_powerUpType})");
            }
        }

        /// <summary>
        /// Called when cooldown changes for any power-up.
        /// Updates button state if it's for this button's power-up type.
        /// </summary>
        private void OnCooldownUpdated(PowerUpType powerUpType, float remainingCooldown)
        {
            if (powerUpType == _powerUpType)
            {
                UpdateButtonState();
            }
        }

        /// <summary>
        /// Updates button enabled state and UI elements based on inventory and cooldown.
        /// </summary>
        private void UpdateButtonState()
        {
            if (_button == null || _powerUpManager == null)
            {
                Debug.LogWarning($"[PowerUpButtonController] UpdateButtonState - Button: {(_button != null ? "OK" : "NULL")}, PowerUpManager: {(_powerUpManager != null ? "OK" : "NULL")}");
                return;
            }

            bool hasInInventory = _powerUpManager.HasPowerUpInInventory(_powerUpType);
            bool isOnCooldown = _powerUpManager.IsOnCooldown(_powerUpType);
            int inventoryCount = _powerUpManager.GetInventoryCount(_powerUpType);

            // Button is enabled if we have it in inventory AND it's not on cooldown
            bool shouldBeEnabled = hasInInventory && !isOnCooldown;
            _button.interactable = shouldBeEnabled;

            // Check for CanvasGroup blocking interaction
            CanvasGroup canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup != null && (!canvasGroup.interactable || canvasGroup.alpha <= 0f))
            {
                Debug.LogWarning($"[PowerUpButtonController] {_powerUpType} - CanvasGroup is blocking interaction! Interactable: {canvasGroup.interactable}, Alpha: {canvasGroup.alpha}");
            }

            // Update count text if available
            if (_countText != null)
            {
                if (inventoryCount > 0)
                {
                    _countText.text = $"x{inventoryCount}";
                    _countText.gameObject.SetActive(true);
                    Debug.Log($"[PowerUpButtonController] {_powerUpType} - Count text updated to 'x{inventoryCount}' and set active");
                }
                else
                {
                    _countText.gameObject.SetActive(false);
                    Debug.Log($"[PowerUpButtonController] {_powerUpType} - Count text hidden (inventory count is 0)");
                }
            }
            else
            {
                Debug.LogWarning($"[PowerUpButtonController] {_powerUpType} - Count text is NULL! If you want to show inventory count, assign a TextMeshProUGUI to the _countText field.");
            }

            // Update disabled overlay if available
            if (_disabledOverlay != null)
            {
                _disabledOverlay.gameObject.SetActive(!shouldBeEnabled);
            }

            Debug.Log($"[PowerUpButtonController] {_powerUpType} - Inventory: {inventoryCount}, Cooldown: {isOnCooldown}, Button.Interactable: {shouldBeEnabled}, GameObject.Active: {gameObject.activeSelf}, GameObject.ActiveInHierarchy: {gameObject.activeInHierarchy}");
        }

        private void OnButtonClicked()
        {
            Debug.Log($"[PowerUpButtonController] ===== BUTTON CLICKED: {_powerUpType} =====");
            Debug.Log($"[PowerUpButtonController] Button GameObject: {gameObject.name}, Active: {gameObject.activeSelf}, Enabled: {gameObject.activeInHierarchy}");
            Debug.Log($"[PowerUpButtonController] Button Component - Interactable: {(_button != null ? _button.interactable.ToString() : "NULL")}, Enabled: {(_button != null ? _button.enabled.ToString() : "NULL")}");
            
            // CRITICAL: Prevent activation when game is paused
            var gameStateManager = FindObjectOfType<GameStateManager>();
            if (gameStateManager != null && gameStateManager.CurrentState == GameState.Paused)
            {
                Debug.LogWarning($"[PowerUpButtonController] ✗ Cannot activate {_powerUpType} - game is paused! Button should be disabled.");
                return;
            }
            
            if (Time.timeScale == 0f)
            {
                Debug.LogWarning($"[PowerUpButtonController] ✗ Cannot activate {_powerUpType} - Time.timeScale is 0 (game is paused)!");
                return;
            }
            
            if (_powerUpManager == null)
            {
                Debug.LogError("[PowerUpButtonController] PowerUpManager is NULL! Cannot activate power-up.");
                return;
            }

            // Check if power-up is available
            if (!_powerUpManager.HasPowerUpInInventory(_powerUpType))
            {
                Debug.LogWarning($"[PowerUpButtonController] Power-up {_powerUpType} not in inventory!");
                return;
            }
            
            if (_powerUpManager.IsOnCooldown(_powerUpType))
            {
                Debug.LogWarning($"[PowerUpButtonController] Power-up {_powerUpType} is on cooldown!");
                return;
            }

            // Show notification for consistent flow (same as reward-triggered activation)
            if (_rewardNotification != null)
            {
                Debug.Log($"[PowerUpButtonController] Showing notification for {_powerUpType} (manual activation from panel)");
                _rewardNotification.ShowNotificationForPowerUp(_powerUpType, wasUnlocked: false);
            }
            else
            {
                Debug.LogWarning("[PowerUpButtonController] PowerUpRewardNotification not found - activating directly");
                // Fallback: activate directly if notification system not available
                bool success = _powerUpManager.ActivatePowerUpByType(_powerUpType);
                if (!success)
                {
                    Debug.LogWarning($"[PowerUpButtonController] ✗ FAILED to activate {_powerUpType}");
                }
                else
                {
                    Debug.Log($"[PowerUpButtonController] ✓ SUCCESSFULLY activated {_powerUpType}");
                }
            }
        }

        /// <summary>
        /// Sets the power-up type for this button.
        /// </summary>
        public void SetPowerUpType(PowerUpType powerUpType)
        {
            _powerUpType = powerUpType;
            UpdateButtonState();
        }
    }
}

