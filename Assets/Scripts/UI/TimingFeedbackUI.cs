using NeonRecall.Game.Rhythm;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Displays timing feedback (Perfect/Great/Off) on successful taps.
    /// Shows a pop-up text near the tapped tile with fade-out animation.
    /// </summary>
    public class TimingFeedbackUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TextMeshProUGUI _feedbackText;
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private RectTransform _rectTransform;
        
        [Header("Feedback Settings")]
        [SerializeField] private Color _perfectColor = new Color(1f, 0.84f, 0f, 1f); // Gold
        [SerializeField] private Color _greatColor = new Color(0.4f, 1f, 0.4f, 1f); // Light green
        [SerializeField] private Color _offColor = new Color(0.8f, 0.8f, 0.8f, 0.6f); // Gray/transparent
        
        [SerializeField] private float _displayDuration = 0.5f;
        [SerializeField] private float _fadeOutDuration = 0.3f;
        [SerializeField] private float _floatDistance = 30f;

        private float _displayTimer = 0f;
        private Vector3 _startPosition;
        private bool _isAnimating = false;

        private void Awake()
        {
            if (_canvasGroup == null)
                _canvasGroup = GetComponent<CanvasGroup>();
            
            if (_rectTransform == null)
                _rectTransform = GetComponent<RectTransform>();
            
            // Start hidden
            Hide();
        }

        private void Update()
        {
            if (!_isAnimating) return;

            _displayTimer -= Time.deltaTime;

            if (_displayTimer <= 0f)
            {
                // Fade out
                float fadeProgress = 1f - Mathf.Clamp01(-_displayTimer / _fadeOutDuration);
                _canvasGroup.alpha = fadeProgress;

                // Float upward
                float floatProgress = 1f - fadeProgress;
                _rectTransform.anchoredPosition = _startPosition + Vector3.up * (_floatDistance * floatProgress);

                if (fadeProgress <= 0f)
                {
                    Hide();
                }
            }
        }

        /// <summary>
        /// Shows timing feedback at the specified screen position.
        /// </summary>
        public void Show(TimingGrade grade, Vector3 worldPosition)
        {
            if (_feedbackText == null) return;

            // Set text and color based on grade
            switch (grade)
            {
                case TimingGrade.Perfect:
                    _feedbackText.text = "PERFECT";
                    _feedbackText.color = _perfectColor;
                    break;
                case TimingGrade.Great:
                    _feedbackText.text = "GREAT";
                    _feedbackText.color = _greatColor;
                    break;
                case TimingGrade.Off:
                    // Don't show feedback for off-beat (too distracting)
                    return;
                default:
                    return;
            }

            // Position at world position (above tile)
            if (Camera.main != null)
            {
                Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPosition);
                _rectTransform.position = screenPos + Vector3.up * 50f; // Offset above tile
                _startPosition = _rectTransform.anchoredPosition;
            }

            // Show and start animation
            gameObject.SetActive(true);
            _canvasGroup.alpha = 1f;
            _displayTimer = _displayDuration;
            _isAnimating = true;
        }

        /// <summary>
        /// Hides the feedback display.
        /// </summary>
        public void Hide()
        {
            _isAnimating = false;
            _canvasGroup.alpha = 0f;
            gameObject.SetActive(false);
        }
    }
}
