using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Handles iOS safe area (notches, home indicators) for UI elements.
    /// Automatically adjusts RectTransform to respect device safe areas.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaHandler : MonoBehaviour
    {
        [Header("Safe Area Settings")]
        [SerializeField] private bool _applyTopSafeArea = true;
        [SerializeField] private bool _applyBottomSafeArea = true;
        [SerializeField] private bool _applyLeftSafeArea = true;
        [SerializeField] private bool _applyRightSafeArea = true;
        
        [Header("Additional Padding")]
        [SerializeField] private float _topPadding = 0f;
        [SerializeField] private float _bottomPadding = 0f;
        [SerializeField] private float _leftPadding = 0f;
        [SerializeField] private float _rightPadding = 0f;

        private RectTransform _rectTransform;
        private Rect _lastSafeArea = Rect.zero;
        private Vector2Int _lastScreenSize = Vector2Int.zero;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
        }

        private void Start()
        {
            ApplySafeArea();
        }

        private void Update()
        {
            // Re-apply safe area if screen size changes (e.g., rotation)
            Rect safeArea = Screen.safeArea;
            Vector2Int screenSize = new Vector2Int(Screen.width, Screen.height);
            
            if (safeArea != _lastSafeArea || screenSize != _lastScreenSize)
            {
                ApplySafeArea();
            }
        }

        /// <summary>
        /// Applies safe area insets to the RectTransform.
        /// </summary>
        public void ApplySafeArea()
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
                if (_rectTransform == null) return;
            }

            Rect safeArea = Screen.safeArea;
            _lastSafeArea = safeArea;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);

            // Get Canvas for scaling
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                Debug.LogWarning("[SafeAreaHandler] No Canvas found in parent hierarchy. Safe area may not apply correctly.");
                return;
            }

            RectTransform canvasRect = canvas.GetComponent<RectTransform>();
            if (canvasRect == null) return;

            // Calculate safe area insets in canvas space
            Vector2 anchorMin = _rectTransform.anchorMin;
            Vector2 anchorMax = _rectTransform.anchorMax;

            // Convert safe area from screen space to canvas space
            float canvasWidth = canvasRect.rect.width;
            float canvasHeight = canvasRect.rect.height;

            // Calculate insets
            float topInset = (Screen.height - safeArea.yMax) / Screen.height * canvasHeight;
            float bottomInset = safeArea.yMin / Screen.height * canvasHeight;
            float leftInset = safeArea.xMin / Screen.width * canvasWidth;
            float rightInset = (Screen.width - safeArea.xMax) / Screen.width * canvasWidth;

            // Apply safe area with padding
            if (_applyTopSafeArea)
            {
                anchorMax.y = 1f - (topInset + _topPadding) / canvasHeight;
            }
            if (_applyBottomSafeArea)
            {
                anchorMin.y = (bottomInset + _bottomPadding) / canvasHeight;
            }
            if (_applyLeftSafeArea)
            {
                anchorMin.x = (leftInset + _leftPadding) / canvasWidth;
            }
            if (_applyRightSafeArea)
            {
                anchorMax.x = 1f - (rightInset + _rightPadding) / canvasWidth;
            }

            _rectTransform.anchorMin = anchorMin;
            _rectTransform.anchorMax = anchorMax;

            Debug.Log($"[SafeAreaHandler] Applied safe area. Screen: {Screen.width}×{Screen.height}, SafeArea: {safeArea}, Insets: T={topInset:F1}, B={bottomInset:F1}, L={leftInset:F1}, R={rightInset:F1}");
        }

        /// <summary>
        /// Gets the current safe area insets in pixels.
        /// </summary>
        public Rect GetSafeAreaInsets()
        {
            Rect safeArea = Screen.safeArea;
            return new Rect(
                safeArea.xMin,
                safeArea.yMin,
                Screen.width - safeArea.xMax,
                Screen.height - safeArea.yMax
            );
        }
    }
}

