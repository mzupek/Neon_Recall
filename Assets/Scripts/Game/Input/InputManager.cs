using NeonRecall.Game.Pattern;
using NeonRecall.Game.Tiles;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NeonRecall.Game.Input
{
    /// <summary>
    /// Detects clicks/touches on tiles and reports input to PatternManager.
    /// Uses collider-based detection with raycasting.
    /// </summary>
    public class InputManager : MonoBehaviour
    {
        [SerializeField] private Camera _mainCamera;
        [SerializeField] private LayerMask _tileLayerMask = -1;
        [SerializeField] private PatternManager _patternManager;
        [SerializeField] private bool _inputEnabled = false;
        [SerializeField] private float tapDebounceSeconds = 0.1f; // Simple debounce to prevent accidental rapid taps

        private float _lastTapTime = -1f;

        public bool InputEnabled => _inputEnabled;
        public event System.Action<int> OnTileTapped;

        private void Awake()
        {
            if (_mainCamera == null)
                _mainCamera = Camera.main;

            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();
            
            _inputEnabled = false; // Start disabled, enabled when pattern playback completes
        }

        private void Update()
        {
            if (!_inputEnabled) return;

#if UNITY_EDITOR
            // Prevent fake editor touches from generating ghost inputs
            // Unity Editor on macOS often fires BOTH GetMouseButtonDown and a fake touch event
            if (UnityEngine.Input.touchCount > 0)
                return;
#endif

#if !UNITY_EDITOR
            // Handle touch input (mobile/device only)
            if (UnityEngine.Input.touchCount > 0)
            {
                Touch touch = UnityEngine.Input.GetTouch(0);
                if (touch.phase == TouchPhase.Began && CanProcessTap())
                {
                    HandleInput(touch.position);
                    return;
                }
                return; // Touch has priority over mouse on device
            }
#endif

            // Handle mouse input (editor/testing)
            if (UnityEngine.Input.GetMouseButtonDown(0) && CanProcessTap())
            {
                HandleInput(UnityEngine.Input.mousePosition);
            }
        }

        /// <summary>
        /// Simple time-based debouncing to prevent accidental rapid taps.
        /// PatternManager has its own guards for duplicate processing.
        /// </summary>
        private bool CanProcessTap()
        {
            float currentTime = Time.time;
            if (_lastTapTime >= 0f && (currentTime - _lastTapTime) < tapDebounceSeconds)
                return false;

            _lastTapTime = currentTime;
            return true;
        }

        /// <summary>
        /// Handles input at the given screen position.
        /// </summary>
        private void HandleInput(Vector2 screenPosition)
        {
            if (_mainCamera == null)
                return;

            // Prevent UI clicks from triggering tile taps
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            // Convert screen position to world position and raycast
            Vector3 worldPosition = _mainCamera.ScreenToWorldPoint(screenPosition);
            worldPosition.z = 0f;
            RaycastHit2D hit = Physics2D.Raycast(worldPosition, Vector2.zero, Mathf.Infinity, _tileLayerMask);

            if (hit.collider == null)
                return;

            TileController tile = hit.collider.GetComponent<TileController>();
            if (tile == null)
                return;

            // Play audio and visual feedback
            if (tile.TileAudio != null)
                tile.TileAudio.PlayNote();

            tile.PlayPulse();

            // Trigger the same neon highlight used in pattern playback
            if (_patternManager != null && _patternManager.SequencePlayer != null)
            {
                _patternManager.SequencePlayer.HighlightTileImmediate(
                    tile.TileIndex,
                    _patternManager.Tiles
                );
            }

            // Pass to PatternManager (it has its own state and duplicate guards)
            if (_patternManager != null)
                _patternManager.HandleTileTapped(tile.TileIndex);

            // Invoke event for any other listeners
            OnTileTapped?.Invoke(tile.TileIndex);
        }

        /// <summary>
        /// Enables or disables input detection.
        /// </summary>
        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
        }
    }
}

