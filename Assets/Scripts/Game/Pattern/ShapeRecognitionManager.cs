using NeonRecall.Progression;
using NeonRecall.Utilities;
using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.Game.Pattern
{
    /// <summary>
    /// Tracks which pattern shapes the player has seen and displays recognition notifications.
    /// Persists seen shapes across runs via SaveSystem.
    /// </summary>
    public class ShapeRecognitionManager : MonoBehaviour
    {
        [Header("System References")]
        [SerializeField] private SaveSystem _saveSystem;

        [Header("UI References")]
        [Tooltip("Text component to display shape name (optional). If null, uses event bus only.")]
        [SerializeField] private TMPro.TextMeshProUGUI _shapeNameText;

        [Tooltip("Duration to show recognition notification (seconds).")]
        [SerializeField] private float _notificationDuration = 2f;

        [Header("Visual Feedback")]
        [Tooltip("Color for recognized shape notification.")]
        [SerializeField] private Color _recognizedColor = new Color(0.3f, 1f, 0.3f, 1f); // Bright green

        [Tooltip("Color for new shape notification.")]
        [SerializeField] private Color _newShapeColor = new Color(1f, 1f, 0.3f, 1f); // Yellow

        private HashSet<string> _seenShapesThisSession = new HashSet<string>();
        private Coroutine _hideNotificationCoroutine;

        private void Awake()
        {
            if (_saveSystem == null)
            {
                _saveSystem = FindObjectOfType<SaveSystem>();
            }

            // Hide notification on start
            if (_shapeNameText != null)
            {
                _shapeNameText.gameObject.SetActive(false);
            }

            // Subscribe to pattern events
            EventBus.OnPatternStarted += OnPatternStarted;
        }

        private void OnDestroy()
        {
            EventBus.OnPatternStarted -= OnPatternStarted;
        }

        /// <summary>
        /// Called when a new pattern starts. Checks if it's a recognized shape.
        /// </summary>
        private void OnPatternStarted(PatternShape shape)
        {
            if (shape == null)
                return;

            CheckAndNotifyRecognition(shape);
        }

        /// <summary>
        /// Checks if a shape has been seen before and displays appropriate notification.
        /// </summary>
        public void CheckAndNotifyRecognition(PatternShape shape)
        {
            if (shape == null || _saveSystem == null)
                return;

            bool wasSeenBefore = _saveSystem.IsShapeSeen(shape.shapeName);
            bool seenThisSession = _seenShapesThisSession.Contains(shape.shapeName);

            if (wasSeenBefore && !seenThisSession)
            {
                // Recognized from previous run
                ShowRecognizedNotification(shape);
            }
            else if (!wasSeenBefore)
            {
                // New shape - mark as seen
                _saveSystem.SaveSeenShape(shape.shapeName);
                ShowNewShapeNotification(shape);
            }

            // Track that we've seen this shape this session
            _seenShapesThisSession.Add(shape.shapeName);
        }

        /// <summary>
        /// Shows "Recognized: [Shape Name]" notification.
        /// </summary>
        private void ShowRecognizedNotification(PatternShape shape)
        {
            if (_shapeNameText != null)
            {
                _shapeNameText.text = $"Recognized: {shape.shapeName}";
                _shapeNameText.color = _recognizedColor;
                _shapeNameText.gameObject.SetActive(true);

                // Hide after duration
                if (_hideNotificationCoroutine != null)
                {
                    StopCoroutine(_hideNotificationCoroutine);
                }
                _hideNotificationCoroutine = StartCoroutine(HideNotificationAfterDelay());
            }

            // Publish event for other systems
            EventBus.PublishShapeRecognized(shape);

            Debug.Log($"[ShapeRecognitionManager] Recognized shape: {shape.shapeName}");
        }

        /// <summary>
        /// Shows subtle new shape notification (first time seeing it).
        /// </summary>
        private void ShowNewShapeNotification(PatternShape shape)
        {
            if (_shapeNameText != null)
            {
                _shapeNameText.text = shape.shapeName;
                _shapeNameText.color = _newShapeColor;
                _shapeNameText.gameObject.SetActive(true);

                // Hide after duration
                if (_hideNotificationCoroutine != null)
                {
                    StopCoroutine(_hideNotificationCoroutine);
                }
                _hideNotificationCoroutine = StartCoroutine(HideNotificationAfterDelay());
            }

            Debug.Log($"[ShapeRecognitionManager] New shape seen: {shape.shapeName}");
        }

        /// <summary>
        /// Hides the notification after a delay.
        /// </summary>
        private System.Collections.IEnumerator HideNotificationAfterDelay()
        {
            yield return new WaitForSeconds(_notificationDuration);

            if (_shapeNameText != null)
            {
                _shapeNameText.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Checks if a shape has been seen before (in any run).
        /// </summary>
        public bool IsShapeSeen(string shapeName)
        {
            if (_saveSystem == null)
                return false;

            return _saveSystem.IsShapeSeen(shapeName);
        }

        /// <summary>
        /// Gets the number of unique shapes seen across all runs.
        /// </summary>
        public int GetSeenShapeCount()
        {
            if (_saveSystem == null)
                return 0;

            var saveData = _saveSystem.Load();
            return saveData.seenShapeNames != null ? saveData.seenShapeNames.Length : 0;
        }

        /// <summary>
        /// Resets seen shapes for this session (does not affect saved data).
        /// </summary>
        public void ResetSessionTracking()
        {
            _seenShapesThisSession.Clear();
        }
    }
}
