using NeonRecall.Utilities;
using UnityEngine;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.UI
{
    /// <summary>
    /// Manages particle effects for frequent bonuses.
    /// Shows particle effects with text overlay when bonuses are awarded.
    /// </summary>
    public class BonusParticleController : MonoBehaviour
    {
        [Header("Particle System")]
        [SerializeField] private ParticleSystem _particleSystem;
        [SerializeField] private Material _particleMaterial;

        [Header("Text Overlay")]
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        [SerializeField] private TMP_Text _bonusText;
#else
        [SerializeField] private UnityEngine.UI.Text _bonusText;
#endif

        [Header("Animation Settings")]
        [SerializeField] private float _displayDuration = 2f;
        [SerializeField] private float _fadeOutDuration = 0.5f;
        [SerializeField] private AnimationCurve _fadeCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

        [Header("Positioning")]
        [SerializeField] private Transform _targetPosition; // Optional: position relative to this transform
        [SerializeField] private Vector3 _worldOffset = Vector3.zero; // Offset from target position

        private CanvasGroup _canvasGroup;
        private bool _isShowing = false;

        private void Awake()
        {
            // Subscribe to bonus awarded events
            EventBus.OnBonusAwarded += OnBonusAwarded;

            // Get or create CanvasGroup for fade effects
            _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
            {
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            // Initially hide
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.blocksRaycasts = false;
            }

            // Ensure particle system is stopped initially
            if (_particleSystem != null)
            {
                _particleSystem.Stop();
            }
        }

        private void OnDestroy()
        {
            EventBus.OnBonusAwarded -= OnBonusAwarded;
        }

        /// <summary>
        /// Called when a bonus is awarded.
        /// </summary>
        private void OnBonusAwarded(EventBus.BonusType type, string message)
        {
            ShowBonusEffect(type, message);
        }

        /// <summary>
        /// Shows bonus effect with particle system and text overlay.
        /// </summary>
        public void ShowBonusEffect(EventBus.BonusType type, string message)
        {
            if (_isShowing)
            {
                // Stop current effect and start new one
                StopAllCoroutines();
            }

            _isShowing = true;

            // Update text
            if (_bonusText != null)
            {
                _bonusText.text = message;
            }

            // Position effect
            if (_targetPosition != null)
            {
                transform.position = _targetPosition.position + _worldOffset;
            }

            // Show effect
            StartCoroutine(ShowEffectCoroutine());
        }

        /// <summary>
        /// Shows point multiplier effect.
        /// </summary>
        public void ShowPointMultiplier(float multiplier)
        {
            string message = $"{multiplier}x Multiplier!";
            ShowBonusEffect(EventBus.BonusType.PointMultiplier, message);
        }

        /// <summary>
        /// Shows extra life effect.
        /// </summary>
        public void ShowExtraLife()
        {
            string message = "+1 Life!";
            ShowBonusEffect(EventBus.BonusType.ExtraLife, message);
        }

        /// <summary>
        /// Shows score boost effect.
        /// </summary>
        public void ShowScoreBoost(int points)
        {
            string message = $"+{points} Points!";
            ShowBonusEffect(EventBus.BonusType.ScoreBoost, message);
        }

        private System.Collections.IEnumerator ShowEffectCoroutine()
        {
            // Fade in
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 1f;
                _canvasGroup.blocksRaycasts = false;
            }

            // Play particle system
            if (_particleSystem != null)
            {
                _particleSystem.Play();
            }

            // Wait for display duration
            yield return new WaitForSeconds(_displayDuration);

            // Fade out
            float elapsed = 0f;
            while (elapsed < _fadeOutDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / _fadeOutDuration;
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = _fadeCurve.Evaluate(t);
                }
                yield return null;
            }

            // Stop particle system
            if (_particleSystem != null)
            {
                _particleSystem.Stop();
            }

            // Hide
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
            }

            _isShowing = false;
        }
    }
}

