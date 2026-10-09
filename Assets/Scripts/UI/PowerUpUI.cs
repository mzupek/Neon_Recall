using NeonRecall.PowerUps;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Displays active power-ups and their remaining duration.
    /// Shows power-up icons and countdown timers.
    /// </summary>
    public class PowerUpUI : MonoBehaviour
    {
        [SerializeField] private Transform _powerUpContainer;
        [SerializeField] private GameObject _powerUpIconPrefab;

        private PowerUpManager _powerUpManager;

        private void Awake()
        {
            if (_powerUpManager == null)
                _powerUpManager = FindObjectOfType<PowerUpManager>();
        }

        private void OnEnable()
        {
            EventBus.OnPowerUpActivated += OnPowerUpActivated;
            EventBus.OnPowerUpExpired += OnPowerUpExpired;
        }

        private void OnDisable()
        {
            EventBus.OnPowerUpActivated -= OnPowerUpActivated;
            EventBus.OnPowerUpExpired -= OnPowerUpExpired;
        }

        private void OnPowerUpActivated(PowerUpBase powerUp)
        {
            
            Debug.Log($"[PowerUpUI] ===== OnPowerUpActivated EVENT RECEIVED: {powerUp.name} =====");
            Debug.Log($"[PowerUpUI] Power-up Icon: {(powerUp.Icon != null ? powerUp.Icon.name : "NULL")}, Duration: {powerUp.Duration}s");
            Debug.Log($"[PowerUpUI] Power-up Type: {powerUp.GetType().Name}, IsActive: {powerUp.IsActive}");
            
            // For RevealPowerUp and other instant power-ups that need visual feedback,
            // show the icon even if duration is 0 (it will be removed when the power-up deactivates)
            // Skip icon creation only if duration is 0 AND it's not a power-up that needs visual feedback
            bool isInstantPowerUp = powerUp.Duration <= 0f;
            bool needsVisualFeedback = powerUp is RevealPowerUp; // Add other instant power-ups here if needed
            
            if (isInstantPowerUp && !needsVisualFeedback)
            {
                
                Debug.Log($"[PowerUpUI] ✓ Skipping icon creation for instant power-up: {powerUp.name} (duration: {powerUp.Duration}s)");
                return;
            }
            
            if (isInstantPowerUp && needsVisualFeedback)
            {
                Debug.Log($"[PowerUpUI] Showing icon for instant power-up {powerUp.name} - will be removed when effect completes");
            }
            
            // Check if icon already exists for this power-up (prevent duplicates)
            PowerUpIcon[] existingIcons = _powerUpContainer.GetComponentsInChildren<PowerUpIcon>();
            foreach (PowerUpIcon existingIcon in existingIcons)
            {
                if (existingIcon.PowerUp == powerUp)
                {
                    Debug.LogWarning($"[PowerUpUI] ⚠ Icon already exists for {powerUp.name} - skipping duplicate creation. This may indicate the power-up was activated multiple times.");
                    return;
                }
            }
            
            if (_powerUpIconPrefab == null)
            {
                Debug.LogError("[PowerUpUI] ✗ PowerUpIconPrefab is NULL! Cannot create icon.");
                return;
            }
            
            if (_powerUpContainer == null)
            {
                Debug.LogError("[PowerUpUI] ✗ PowerUpContainer is NULL! Cannot create icon.");
                return;
            }

            Debug.Log($"[PowerUpUI] Creating icon GameObject from prefab: {_powerUpIconPrefab.name}");
            GameObject iconObj = Instantiate(_powerUpIconPrefab, _powerUpContainer);
            Debug.Log($"[PowerUpUI] Icon GameObject created: {iconObj.name}");
            
            // Get the Image component - check both the root and children
            Image iconImage = iconObj.GetComponent<Image>();
            if (iconImage == null)
            {
                iconImage = iconObj.GetComponentInChildren<Image>();
            }
            
            if (iconImage != null && powerUp.Icon != null)
            {
                iconImage.sprite = powerUp.Icon;
                Debug.Log($"[PowerUpUI] ✓ Icon sprite assigned: {powerUp.Icon.name} to Image component on {iconImage.gameObject.name}");
                Debug.Log($"[PowerUpUI] Power-up type: {powerUp.GetType().Name}, Power-up name: {powerUp.name}, Icon sprite: {powerUp.Icon.name}");
            }
            else
            {
                Debug.LogError($"[PowerUpUI] ✗ Failed to assign icon sprite! Image: {(iconImage != null ? $"Found on {iconImage.gameObject.name}" : "NULL")}, Sprite: {(powerUp.Icon != null ? powerUp.Icon.name : "NULL")}, Power-up: {powerUp.name} ({powerUp.GetType().Name})");
                
                // List all Image components for debugging
                Image[] allImages = iconObj.GetComponentsInChildren<Image>(true);
                Debug.Log($"[PowerUpUI] Found {allImages.Length} Image component(s) in icon GameObject hierarchy:");
                foreach (Image img in allImages)
                {
                    Debug.Log($"[PowerUpUI]   - Image on {img.gameObject.name}, Sprite: {(img.sprite != null ? img.sprite.name : "NULL")}");
                }
            }

            // Store reference to power-up for removal
            PowerUpIcon icon = iconObj.GetComponent<PowerUpIcon>();
            if (icon == null)
            {
                icon = iconObj.AddComponent<PowerUpIcon>();
                Debug.Log("[PowerUpUI] Added PowerUpIcon component to icon GameObject");
            }
            icon.SetPowerUp(powerUp);
            Debug.Log($"[PowerUpUI] ✓ Power-up icon setup complete: {powerUp.name}");
        }

        private void OnPowerUpExpired(PowerUpBase powerUp)
        {
            // Find and remove the icon
            PowerUpIcon[] icons = _powerUpContainer.GetComponentsInChildren<PowerUpIcon>();
            foreach (PowerUpIcon icon in icons)
            {
                if (icon.PowerUp == powerUp)
                {
                    Destroy(icon.gameObject);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Helper component for power-up icons to track their associated power-up.
    /// </summary>
    public class PowerUpIcon : MonoBehaviour
    {
        private PowerUpBase _powerUp;
        private Image _fillImage;

        public PowerUpBase PowerUp => _powerUp;

        public void SetPowerUp(PowerUpBase powerUp)
        {
            _powerUp = powerUp;
            _fillImage = GetComponentInChildren<Image>();
        }

        private void Update()
        {
            if (_powerUp != null && _fillImage != null)
            {
                float fillAmount = _powerUp.RemainingDuration / _powerUp.Duration;
                _fillImage.fillAmount = fillAmount;
            }
        }
    }
}

