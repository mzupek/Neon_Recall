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
        [SerializeField] private float fadeDuration = 0.1f;
        [SerializeField] private float scaleAnimationDuration = 0.15f;
        [SerializeField] private float scaleAmount = 1.1f;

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
        /// </summary>
        public void SetTarget(Transform tileTransform)
        {
            _targetTransform = tileTransform;
            if (tileTransform != null)
            {
                transform.position = tileTransform.position;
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

            _showCoroutine = StartCoroutine(ShowCoroutine());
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

            _hideCoroutine = StartCoroutine(HideCoroutine());
        }

        /// <summary>
        /// Instantly hides the highlight without animation.
        /// </summary>
        private void HideInstant()
        {
            _isVisible = false;

            if (spriteRenderer != null)
            {
                Color color = spriteRenderer.color;
                color.a = 0f;
                spriteRenderer.color = color;
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
            }

            transform.localScale = _baseScale;
        }

        /// <summary>
        /// Coroutine that shows the highlight with animation.
        /// </summary>
        private IEnumerator ShowCoroutine()
        {
            _isVisible = true;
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

