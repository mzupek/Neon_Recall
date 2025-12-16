using System.Collections;
using UnityEngine;

namespace NeonRecall.Game.Visuals
{
    /// <summary>
    /// Visual highlight indicator that follows and highlights tiles during pattern playback.
    /// Provides a clear visual indicator of which tile is currently active.
    /// </summary>
    public class TileHighlight : MonoBehaviour
    {
        [Header("Visual Settings")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private bool useSimpleShowHide = false; // Use subtle pulse animation for visibility
        [SerializeField] private float fadeDuration = 0.15f;
        [SerializeField] private float pulseScaleAmount = 1.15f; // Slight scale pulse for visibility
        [SerializeField] private float pulseSpeed = 2f; // Pulses per second
        [SerializeField] private int sortingOrder = 10; // Higher than tiles to render on top
        
        // Legacy fields for old animation system (kept for compatibility)
        private float scaleAnimationDuration => fadeDuration;
        private float scaleAmount => pulseScaleAmount;

        private Transform _targetTransform;
        private Vector3 _baseScale;
        private Coroutine _showCoroutine;
        private Coroutine _hideCoroutine;
        private bool _isVisible = false;

        private void Awake()
        {
            // Auto-assign components
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();

            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();

            // Set sorting order to render above tiles
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = sortingOrder;
            }

            _baseScale = transform.localScale;

            // Start hidden
            HideInstant();
        }

        private void Update()
        {
            // Follow target position
            if (_targetTransform != null && _isVisible)
            {
                transform.position = _targetTransform.position;
            }
        }

        /// <summary>
        /// Sets the target tile transform to follow.
        /// Also matches the tile's scale so highlight fits perfectly.
        /// </summary>
        public void SetTarget(Transform tileTransform)
        {
            _targetTransform = tileTransform;
            if (tileTransform != null)
            {
                transform.position = tileTransform.position;
                
                // Match tile's scale so highlight ring fits the tile perfectly
                // Get scale from tile's sprite renderer or transform
                SpriteRenderer tileSprite = tileTransform.GetComponent<SpriteRenderer>();
                if (tileSprite != null && tileSprite.transform != null)
                {
                    transform.localScale = tileSprite.transform.localScale;
                    _baseScale = transform.localScale; // Update base scale to match tile
                    
                    // Ensure highlight renders above tile
                    if (spriteRenderer != null && tileSprite != null)
                    {
                        spriteRenderer.sortingOrder = tileSprite.sortingOrder + 1; // Always above tile
                    }
                }
                else
                {
                    transform.localScale = tileTransform.localScale;
                    _baseScale = transform.localScale;
                }
            }
        }

        /// <summary>
        /// Shows the highlight with fade-in and scale animation.
        /// </summary>
        public void Show()
        {
            if (_targetTransform == null)
            {
                Debug.LogWarning("[TileHighlight] Cannot show highlight - no target set.");
                return;
            }

            // Stop any existing animations
            if (_hideCoroutine != null)
            {
                StopCoroutine(_hideCoroutine);
                _hideCoroutine = null;
            }

            if (_showCoroutine != null)
            {
                StopCoroutine(_showCoroutine);
            }

            // Simple instant show for performance (no animations)
            if (useSimpleShowHide)
            {
                ShowInstant();
            }
            else
            {
                _showCoroutine = StartCoroutine(ShowCoroutine());
            }
        }

        /// <summary>
        /// Instantly shows the highlight and starts a subtle pulse animation.
        /// </summary>
        private void ShowInstant()
        {
            _isVisible = true;

            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                Color color = spriteRenderer.color;
                color.a = 1f;
                spriteRenderer.color = color;
                Debug.Log($"[TileHighlight] ShowInstant - Sprite enabled, alpha={color.a}, position={transform.position}, scale={transform.localScale}");
            }
            else
            {
                Debug.LogWarning("[TileHighlight] ShowInstant - spriteRenderer is null!");
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = false;
            }

            transform.localScale = _baseScale;
            
            // Start subtle pulse animation for visibility
            if (_showCoroutine != null)
            {
                StopCoroutine(_showCoroutine);
            }
            _showCoroutine = StartCoroutine(PulseCoroutine());
        }
        
        /// <summary>
        /// Subtle pulse animation to make highlight visible.
        /// </summary>
        private IEnumerator PulseCoroutine()
        {
            while (_isVisible)
            {
                float time = 0f;
                float pulseDuration = 1f / pulseSpeed;
                
                while (time < pulseDuration && _isVisible)
                {
                    time += Time.deltaTime;
                    float t = Mathf.PingPong(time * pulseSpeed * 2f, 1f);
                    float scale = Mathf.Lerp(1f, pulseScaleAmount, t);
                    transform.localScale = _baseScale * scale;
                    yield return null;
                }
            }
        }

        /// <summary>
        /// Hides the highlight with fade-out animation.
        /// </summary>
        public void Hide()
        {
            // Stop any existing animations
            if (_showCoroutine != null)
            {
                StopCoroutine(_showCoroutine);
                _showCoroutine = null;
            }

            if (_hideCoroutine != null)
            {
                StopCoroutine(_hideCoroutine);
            }

            // Simple instant hide for performance (no animations)
            if (useSimpleShowHide)
            {
                HideInstant();
            }
            else
            {
                _hideCoroutine = StartCoroutine(HideCoroutine());
            }
        }

        /// <summary>
        /// Instantly hides the highlight without animation.
        /// </summary>
        public void HideInstant()
        {
            _isVisible = false;
            _targetTransform = null; // Clear target

            // Stop any running coroutines
            if (_showCoroutine != null)
            {
                StopCoroutine(_showCoroutine);
                _showCoroutine = null;
            }
            if (_hideCoroutine != null)
            {
                StopCoroutine(_hideCoroutine);
                _hideCoroutine = null;
            }

            if (spriteRenderer != null)
            {
                Color color = spriteRenderer.color;
                color.a = 0f;
                spriteRenderer.color = color;
                // Don't disable renderer - keep it enabled but invisible for performance
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }

            transform.localScale = _baseScale;
            // Don't move off-screen - keep position for smooth transitions
        }

        /// <summary>
        /// Coroutine that shows the highlight with animation.
        /// </summary>
        private IEnumerator ShowCoroutine()
        {
            _isVisible = true;
            
            // Re-enable sprite renderer if it was disabled
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
            }
            
            float elapsed = 0f;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / fadeDuration;

                // Fade in
                if (spriteRenderer != null)
                {
                    Color color = spriteRenderer.color;
                    color.a = Mathf.Lerp(0f, 1f, t);
                    spriteRenderer.color = color;
                }

                if (canvasGroup != null)
                {
                    canvasGroup.alpha = Mathf.Lerp(0f, 1f, t);
                    canvasGroup.blocksRaycasts = true;
                }

                // Scale up animation
                float scaleT = Mathf.Clamp01(elapsed / scaleAnimationDuration);
                float scale = Mathf.Lerp(0.8f, scaleAmount, scaleT);
                transform.localScale = _baseScale * scale;

                yield return null;
            }

            // Ensure fully visible
            if (spriteRenderer != null)
            {
                Color color = spriteRenderer.color;
                color.a = 1f;
                spriteRenderer.color = color;
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
            }

            transform.localScale = _baseScale * scaleAmount;
            _showCoroutine = null;
        }

        /// <summary>
        /// Coroutine that hides the highlight with fade-out animation.
        /// </summary>
        private IEnumerator HideCoroutine()
        {
            float elapsed = 0f;
            float startAlpha = spriteRenderer != null ? spriteRenderer.color.a : (canvasGroup != null ? canvasGroup.alpha : 1f);

            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / fadeDuration;

                // Fade out
                if (spriteRenderer != null)
                {
                    Color color = spriteRenderer.color;
                    color.a = Mathf.Lerp(startAlpha, 0f, t);
                    spriteRenderer.color = color;
                }

                if (canvasGroup != null)
                {
                    canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
                }

                // Scale down animation
                float scaleT = Mathf.Clamp01(elapsed / scaleAnimationDuration);
                float scale = Mathf.Lerp(scaleAmount, 0.8f, scaleT);
                transform.localScale = _baseScale * scale;

                yield return null;
            }

            HideInstant();
            _hideCoroutine = null;
        }
    }
}

