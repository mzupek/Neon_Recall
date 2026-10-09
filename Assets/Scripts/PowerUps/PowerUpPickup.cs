using NeonRecall.Utilities;
using System.Collections;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Component for visual power-up pickup GameObjects.
    /// Handles collection, animation, and visual feedback.
    /// </summary>
    public class PowerUpPickup : MonoBehaviour
    {
        [Header("Power-Up Configuration")]
        [SerializeField] private PowerUpType _powerUpType = PowerUpType.Reveal;
        [SerializeField] private Sprite _powerUpIcon;

        [Header("Visual Settings")]
        [SerializeField] private float _rotationSpeed = 90f; // Degrees per second
        [SerializeField] private float _pulseSpeed = 2f; // Pulses per second
        [SerializeField] private float _pulseScale = 1.2f; // Scale multiplier for pulse
        [SerializeField] private float _glowIntensity = 1.5f;

        [Header("Collection Settings")]
        [SerializeField] private float _collectionRadius = 0.5f;
        [SerializeField] private bool _autoCollectOnProximity = false; // If true, collects when player is near

        private SpriteRenderer _spriteRenderer;
        private CircleCollider2D _collider;
        private PowerUpManager _powerUpManager;
        private Vector3 _originalScale;
        private bool _isCollected = false;
        private float _spawnTime;

        public PowerUpType PowerUpType => _powerUpType;
        public bool IsCollected => _isCollected;

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
            if (_spriteRenderer == null)
            {
                _spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            }

            _collider = GetComponent<CircleCollider2D>();
            if (_collider == null)
            {
                _collider = gameObject.AddComponent<CircleCollider2D>();
                _collider.isTrigger = true;
                _collider.radius = _collectionRadius;
            }

            _powerUpManager = FindObjectOfType<PowerUpManager>();
            _originalScale = transform.localScale;
            _spawnTime = Time.time;
        }

        private void Start()
        {
            // Set sprite if assigned
            if (_spriteRenderer != null && _powerUpIcon != null)
            {
                _spriteRenderer.sprite = _powerUpIcon;
            }

            // Start animation coroutines
            StartCoroutine(RotationAnimation());
            StartCoroutine(PulseAnimation());
        }

        private void Update()
        {
            // Auto-collect on proximity (if enabled)
            if (_autoCollectOnProximity && !_isCollected)
            {
                CheckProximityCollection();
            }
        }

        /// <summary>
        /// Sets the power-up type and icon for this pickup.
        /// </summary>
        public void SetPowerUp(PowerUpType powerUpType, Sprite icon = null)
        {
            _powerUpType = powerUpType;
            if (icon != null)
            {
                _powerUpIcon = icon;
                if (_spriteRenderer != null)
                {
                    _spriteRenderer.sprite = icon;
                }
            }
        }

        /// <summary>
        /// Called when player taps/collides with pickup.
        /// </summary>
        public void Collect()
        {
            if (_isCollected) return;

            _isCollected = true;

            if (_powerUpManager != null)
            {
                // Add to inventory
                _powerUpManager.AddPowerUpToInventory(_powerUpType, 1);
                Debug.Log($"[PowerUpPickup] Collected: {_powerUpType}");
            }
            else
            {
                Debug.LogWarning("[PowerUpPickup] PowerUpManager not found - cannot collect power-up!");
            }

            // Play collection effect
            StartCoroutine(CollectionEffect());

            // Fire event
            EventBus.PublishPowerUpCollected(null); // Pass null since we're using type, not instance
        }

        /// <summary>
        /// Checks if player is within collection radius (for auto-collect).
        /// </summary>
        private void CheckProximityCollection()
        {
            // Find player/camera position (center of screen for 2D)
            Vector3 playerPosition = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            float distance = Vector3.Distance(transform.position, playerPosition);

            if (distance <= _collectionRadius)
            {
                Collect();
            }
        }

        /// <summary>
        /// Handles tap/click detection (called by InputManager or similar).
        /// </summary>
        public void OnTapped()
        {
            Collect();
        }

        /// <summary>
        /// Rotation animation coroutine.
        /// </summary>
        private IEnumerator RotationAnimation()
        {
            while (!_isCollected)
            {
                transform.Rotate(0f, 0f, _rotationSpeed * Time.deltaTime);
                yield return null;
            }
        }

        /// <summary>
        /// Pulse animation coroutine.
        /// </summary>
        private IEnumerator PulseAnimation()
        {
            while (!_isCollected)
            {
                float t = (Time.time - _spawnTime) * _pulseSpeed;
                float scale = 1f + (Mathf.Sin(t * Mathf.PI * 2f) * 0.5f + 0.5f) * (_pulseScale - 1f);
                transform.localScale = _originalScale * scale;
                yield return null;
            }
        }

        /// <summary>
        /// Collection effect coroutine (scale up and fade out).
        /// </summary>
        private IEnumerator CollectionEffect()
        {
            float duration = 0.3f;
            float elapsed = 0f;
            Vector3 startScale = transform.localScale;
            Color startColor = _spriteRenderer.color;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                // Scale up
                transform.localScale = Vector3.Lerp(startScale, startScale * 1.5f, t);

                // Fade out
                Color color = startColor;
                color.a = Mathf.Lerp(1f, 0f, t);
                _spriteRenderer.color = color;

                yield return null;
            }

            // Destroy after effect
            Destroy(gameObject);
        }

        /// <summary>
        /// Auto-despawns after lifetime expires.
        /// </summary>
        public void StartLifetime(float lifetime)
        {
            StartCoroutine(LifetimeCoroutine(lifetime));
        }

        private IEnumerator LifetimeCoroutine(float lifetime)
        {
            yield return new WaitForSeconds(lifetime);
            
            if (!_isCollected)
            {
                // Fade out and despawn
                StartCoroutine(DespawnEffect());
            }
        }

        private IEnumerator DespawnEffect()
        {
            float duration = 0.5f;
            float elapsed = 0f;
            Color startColor = _spriteRenderer.color;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                Color color = startColor;
                color.a = Mathf.Lerp(1f, 0f, t);
                _spriteRenderer.color = color;

                yield return null;
            }

            Destroy(gameObject);
        }
    }
}

