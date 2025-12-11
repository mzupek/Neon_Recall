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
            if (_powerUpIconPrefab != null && _powerUpContainer != null)
            {
                GameObject iconObj = Instantiate(_powerUpIconPrefab, _powerUpContainer);
                Image iconImage = iconObj.GetComponent<Image>();
                if (iconImage != null && powerUp.Icon != null)
                {
                    iconImage.sprite = powerUp.Icon;
                }

                // Store reference to power-up for removal
                PowerUpIcon icon = iconObj.GetComponent<PowerUpIcon>();
                if (icon == null)
                {
                    icon = iconObj.AddComponent<PowerUpIcon>();
                }
                icon.SetPowerUp(powerUp);
            }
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

