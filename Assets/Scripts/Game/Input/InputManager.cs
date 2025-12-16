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
            if (!_inputEnabled)
            {
                // Log when input is attempted but disabled (only once per frame to avoid spam)
                if (UnityEngine.Input.GetMouseButtonDown(0) || (UnityEngine.Input.touchCount > 0 && UnityEngine.Input.GetTouch(0).phase == TouchPhase.Began))
                {
                    Debug.Log($"[InputManager] Input detected but DISABLED. _inputEnabled={_inputEnabled}, frame={Time.frameCount}");
                }
                return;
            }

            // Prioritize touch input (works on mobile and in editor for testing)
            // Handle touch input first (mobile devices and editor with touch support)
            if (UnityEngine.Input.touchCount > 0)
            {
                Touch touch = UnityEngine.Input.GetTouch(0);
                
                // Only process Began phase to avoid multiple triggers per touch
                if (touch.phase == TouchPhase.Began)
                {
#if UNITY_EDITOR
                    // In editor, check if this is a real touch or a fake macOS touch
                    // Real touches usually have fingerId >= 0, fake ones might have different characteristics
                    // For now, allow all touches in editor for testing (can be refined if needed)
                    if (CanProcessTap())
                    {
                        Debug.Log($"[InputManager] Touch detected (Editor): position={touch.position}, fingerId={touch.fingerId}, phase={touch.phase}");
                        HandleInput(touch.position, isTouch: true);
                    }
                    else
                    {
                        Debug.Log($"[InputManager] Touch blocked by debounce. Time since last tap: {Time.time - _lastTapTime:F3}s");
                    }
#else
                    // On device, always process touch
                    if (CanProcessTap())
                    {
                        Debug.Log($"[InputManager] Touch detected: position={touch.position}, fingerId={touch.fingerId}, phase={touch.phase}");
                        HandleInput(touch.position, isTouch: true);
                    }
                    else
                    {
                        Debug.Log($"[InputManager] Touch blocked by debounce. Time since last tap: {Time.time - _lastTapTime:F3}s");
                    }
#endif
                }
                return; // Touch has priority over mouse
            }

            // Handle mouse input (fallback for editor/testing without touch)
            if (UnityEngine.Input.GetMouseButtonDown(0))
            {
                if (CanProcessTap())
                {
                    Debug.Log($"[InputManager] Mouse click detected: position={UnityEngine.Input.mousePosition}");
                    HandleInput(UnityEngine.Input.mousePosition, isTouch: false);
                }
                else
                {
                    Debug.Log($"[InputManager] Mouse click blocked by debounce. Time since last tap: {Time.time - _lastTapTime:F3}s");
                }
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
            {
                Debug.Log($"[InputManager] Tap debounced: {currentTime - _lastTapTime:F3}s < {tapDebounceSeconds}s threshold");
                return false;
            }

            _lastTapTime = currentTime;
            return true;
        }

        /// <summary>
        /// Handles input at the given screen position.
        /// </summary>
        /// <param name="screenPosition">Screen position in pixels (works for both mouse and touch)</param>
        /// <param name="isTouch">True if input is from touch, false if from mouse</param>
        private void HandleInput(Vector2 screenPosition, bool isTouch = false)
        {
            Debug.Log($"[InputManager] HandleInput called: screenPos={screenPosition}, isTouch={isTouch}");

            if (_mainCamera == null)
            {
                Debug.LogError("[InputManager] Cannot process input - _mainCamera is null!");
                return;
            }

            // Prevent UI clicks from triggering tile taps
            // BUT: Allow clicks through HUD elements (they shouldn't block game input)
            // Works for both mouse and touch input
            if (EventSystem.current != null)
            {
                // Check if pointer/touch is over UI (works for both mouse and touch)
                bool isOverUI = false;
                
                // Use appropriate method based on input type
                if (isTouch && UnityEngine.Input.touchCount > 0)
                {
                    // For touch input, use touch-specific check with finger ID
                    Touch touch = UnityEngine.Input.GetTouch(0);
                    isOverUI = EventSystem.current.IsPointerOverGameObject(touch.fingerId);
                }
                else
                {
                    // For mouse input, use default check
                    isOverUI = EventSystem.current.IsPointerOverGameObject();
                }
                
                if (isOverUI)
                {
                    // Check if the UI element is actually interactive (button, etc.) or just HUD text
                    UnityEngine.EventSystems.PointerEventData pointerData;
                    
                    if (isTouch && UnityEngine.Input.touchCount > 0)
                    {
                        // Create touch-specific pointer data
                        Touch touch = UnityEngine.Input.GetTouch(0);
                        pointerData = new UnityEngine.EventSystems.PointerEventData(EventSystem.current);
                        pointerData.position = screenPosition;
                        pointerData.pointerId = touch.fingerId;
                    }
                    else
                    {
                        // Create mouse-specific pointer data
                        pointerData = new UnityEngine.EventSystems.PointerEventData(EventSystem.current);
                        pointerData.position = screenPosition;
                    }
                    
                    var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                    EventSystem.current.RaycastAll(pointerData, results);
                    
                    bool hasInteractiveUI = false;
                    foreach (var result in results)
                    {
                        // Check if it's an interactive UI element (Button, Toggle, etc.)
                        if (result.gameObject.GetComponent<UnityEngine.UI.Button>() != null ||
                            result.gameObject.GetComponent<UnityEngine.UI.Toggle>() != null ||
                            result.gameObject.GetComponent<UnityEngine.UI.InputField>() != null ||
                            result.gameObject.GetComponent<UnityEngine.UI.Slider>() != null ||
                            result.gameObject.GetComponent<UnityEngine.UI.Scrollbar>() != null)
                        {
                            hasInteractiveUI = true;
                            Debug.Log($"[InputManager] Input blocked - pointer/touch is over interactive UI: {result.gameObject.name}. screenPos={screenPosition}");
                            break;
                        }
                    }
                    
                    if (hasInteractiveUI)
                    {
                        return;
                    }
                    
                    // If it's just HUD text/images, allow the click/touch through
                    Debug.Log($"[InputManager] Pointer/touch over UI but non-interactive (likely HUD). Allowing input through. screenPos={screenPosition}");
                }
            }

            // Convert screen position to world position and raycast
            Vector3 worldPosition = _mainCamera.ScreenToWorldPoint(screenPosition);
            worldPosition.z = 0f;
            Debug.Log($"[InputManager] Raycasting from worldPos={worldPosition}, layerMask={_tileLayerMask.value}");
            
            RaycastHit2D hit = Physics2D.Raycast(worldPosition, Vector2.zero, Mathf.Infinity, _tileLayerMask);

            if (hit.collider == null)
            {
                Debug.LogWarning($"[InputManager] Raycast MISSED - no collider hit at worldPos={worldPosition}, screenPos={screenPosition}");
                // Debug: Check if any tiles exist
                TileController[] allTiles = FindObjectsOfType<TileController>();
                Debug.Log($"[InputManager] Debug: Found {allTiles.Length} tiles in scene. Checking positions...");
                foreach (TileController t in allTiles)
                {
                    float distance = Vector3.Distance(worldPosition, t.transform.position);
                    Debug.Log($"[InputManager]   Tile {t.TileIndex} at {t.transform.position}, distance={distance:F2}");
                }
                return;
            }

            Debug.Log($"[InputManager] Raycast HIT: collider={hit.collider.name}, point={hit.point}");

            TileController tile = hit.collider.GetComponent<TileController>();
            if (tile == null)
            {
                Debug.LogWarning($"[InputManager] Hit collider '{hit.collider.name}' but no TileController component found!");
                return;
            }

            Debug.Log($"[InputManager] Tile found: index={tile.TileIndex}, name={tile.name}, position={tile.transform.position}");

            // Play audio and visual feedback
            if (tile.TileAudio != null)
            {
                tile.TileAudio.PlayNote();
                Debug.Log($"[InputManager] Playing audio for tile {tile.TileIndex}");
            }
            else
            {
                Debug.LogWarning($"[InputManager] Tile {tile.TileIndex} has no TileAudio component!");
            }

            tile.PlayPulse();
            Debug.Log($"[InputManager] Playing pulse for tile {tile.TileIndex}");

            // Trigger the same neon highlight used in pattern playback
            if (_patternManager != null && _patternManager.SequencePlayer != null)
            {
                _patternManager.SequencePlayer.HighlightTileImmediate(
                    tile.TileIndex,
                    _patternManager.Tiles
                );
                Debug.Log($"[InputManager] Highlighted tile {tile.TileIndex}");
            }
            else
            {
                Debug.LogWarning($"[InputManager] Cannot highlight tile - PatternManager or SequencePlayer is null!");
            }

            // Pass to PatternManager (it has its own state and duplicate guards)
            if (_patternManager != null)
            {
                Debug.Log($"[InputManager] Forwarding tap to PatternManager: tileIndex={tile.TileIndex}");
                _patternManager.HandleTileTapped(tile.TileIndex);
            }
            else
            {
                Debug.LogError("[InputManager] Cannot process tap - PatternManager is null!");
            }

            // Invoke event for any other listeners
            OnTileTapped?.Invoke(tile.TileIndex);
        }

        /// <summary>
        /// Enables or disables input detection.
        /// </summary>
        public void SetInputEnabled(bool enabled)
        {
            bool wasEnabled = _inputEnabled;
            _inputEnabled = enabled;
            Debug.Log($"[InputManager] SetInputEnabled: {wasEnabled} → {enabled} (frame={Time.frameCount})");
            
            if (enabled)
            {
                Debug.Log($"[InputManager] Input ENABLED - ready to accept tile taps");
            }
            else
            {
                Debug.Log($"[InputManager] Input DISABLED - tile taps will be ignored");
            }
        }
    }
}

