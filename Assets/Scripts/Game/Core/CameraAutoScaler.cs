using UnityEngine;

namespace NeonRecall.Game.Core
{
    /// <summary>
    /// Automatically adjusts the orthographic size of the main camera
    /// so the entire board fits on screen for any device aspect ratio.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [ExecuteAlways]
    public class CameraAutoScaler : MonoBehaviour
    {
        [SerializeField] private int gridSize = 9;
        [SerializeField] private float spacing = 1.2f;
        [SerializeField] private float padding = 1f;

        private Camera _camera;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            
            if (_camera != null)
            {
                _camera.orthographic = true;
            }
        }

        private void Start()
        {
            UpdateCameraSize();
        }

        private void Update()
        {
            // Update in editor when values change
            #if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UpdateCameraSize();
            }
            #endif
        }

        /// <summary>
        /// Updates the camera's orthographic size to fit the board.
        /// </summary>
        public void UpdateCameraSize()
        {
            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
                if (_camera == null) return;
            }

            if (!_camera.orthographic)
            {
                _camera.orthographic = true;
            }

            // Calculate board size
            float boardSize = (gridSize - 1) * spacing;
            float halfBoard = boardSize / 2f;

            // Calculate vertical size needed
            float verticalSize = halfBoard + padding;

            // Adjust for wide screens (aspect ratio)
            float aspect = (float)Screen.width / Screen.height;
            float horizontalSize = (halfBoard + padding) / aspect;

            // Use the larger of the two to ensure board fits both dimensions
            _camera.orthographicSize = Mathf.Max(verticalSize, horizontalSize);
        }

        /// <summary>
        /// Sets the grid parameters (called by BoardSpawner if needed).
        /// </summary>
        public void SetGridParameters(int size, float tileSpacing, float boardPadding = 1f)
        {
            gridSize = size;
            spacing = tileSpacing;
            padding = boardPadding;
            UpdateCameraSize();
        }
    }
}

