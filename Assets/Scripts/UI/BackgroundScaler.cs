using UnityEngine;

namespace NeonRecall.UI
{
    /// <summary>
    /// Automatically scales a 2D sprite background to fill the camera view.
    /// Attach this to a SpriteRenderer GameObject to make it fill the screen.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class BackgroundScaler : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private bool _scaleOnStart = true;
        [SerializeField] private bool _scaleOnUpdate = false; // For dynamic camera changes
        [SerializeField] private float _padding = 0f; // Extra padding around edges

        private SpriteRenderer _spriteRenderer;
        private Camera _camera;

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
            _camera = Camera.main;
            if (_camera == null)
            {
                _camera = FindObjectOfType<Camera>();
            }
        }

        private void Start()
        {
            if (_scaleOnStart)
            {
                ScaleToFitCamera();
            }
        }

        private void Update()
        {
            if (_scaleOnUpdate)
            {
                ScaleToFitCamera();
            }
        }

        /// <summary>
        /// Scales the sprite to fill the camera's orthographic view.
        /// </summary>
        public void ScaleToFitCamera()
        {
            if (_spriteRenderer == null || _camera == null)
            {
                Debug.LogWarning("[BackgroundScaler] Missing SpriteRenderer or Camera!");
                return;
            }

            if (!_camera.orthographic)
            {
                Debug.LogWarning("[BackgroundScaler] Camera is not orthographic! This script only works with orthographic cameras.");
                return;
            }

            // Calculate camera view size
            float orthoHeight = _camera.orthographicSize * 2f;
            float orthoWidth = orthoHeight * _camera.aspect;

            // Get sprite size
            Sprite sprite = _spriteRenderer.sprite;
            if (sprite == null)
            {
                Debug.LogWarning("[BackgroundScaler] SpriteRenderer has no sprite assigned!");
                return;
            }

            float spriteWidth = sprite.bounds.size.x;
            float spriteHeight = sprite.bounds.size.y;

            // Calculate scale needed to fill camera view (with padding)
            float scaleX = (orthoWidth + _padding) / spriteWidth;
            float scaleY = (orthoHeight + _padding) / spriteHeight;

            // Use the larger scale to ensure full coverage
            float scale = Mathf.Max(scaleX, scaleY);

            // Apply scale
            transform.localScale = new Vector3(scale, scale, 1f);

            // Position at camera center
            transform.position = new Vector3(_camera.transform.position.x, _camera.transform.position.y, transform.position.z);

            Debug.Log($"[BackgroundScaler] Scaled background to {scale:F2}x. Camera view: {orthoWidth:F2}×{orthoHeight:F2}");
        }

        /// <summary>
        /// Manually trigger scaling (useful for runtime camera changes).
        /// </summary>
        [ContextMenu("Scale to Fit Camera")]
        public void ManualScale()
        {
            ScaleToFitCamera();
        }
    }
}

