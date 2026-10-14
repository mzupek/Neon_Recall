using NeonRecall.Game.Audio;
using NeonRecall.Game.Config;
using NeonRecall.Game.Pattern;
using NeonRecall.Game.Rhythm;
using NeonRecall.Game.Tiles;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NeonRecall.Game.Input
{
    /// <summary>
    /// Detects clicks/touches on tiles and reports input to PatternManager.
    /// Uses collider-based detection with raycasting.
    /// Supports on-beat timing grading when beat sync is enabled.
    /// </summary>
    public class InputManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera _mainCamera;
        [SerializeField] private LayerMask _tileLayerMask = -1;
        [SerializeField] private PatternManager _patternManager;
        
        [Header("Timing")]
        [SerializeField] private bool _inputEnabled = false;
        [SerializeField] private float tapDebounceSeconds = 0.1f;
        [SerializeField] private BeatTimingConfig _timingConfig;
        [SerializeField] private DifficultyProfile _currentDifficulty; // Simple debounce to prevent accidental rapid taps

        private float _lastTapTime = -1f;
        private int _perfectStreak = 0; // Track consecutive Perfects for locked-in combo
        
        // Timing grade events
        public event System.Action<TimingGrade, float> OnTimingGrade; // grade, distance to beat
        
        // Input history tracking for Undo power-up (minimal - only last incorrect input)
        private struct InputHistoryEntry
        {
            public int tileIndex;
            public int expectedIndex;
            public bool wasCorrect;
        }
        private InputHistoryEntry? _lastInputHistory = null; // Nullable to track if history exists

        public bool InputEnabled => _inputEnabled;
        public int PerfectStreak => _perfectStreak;
        public event System.Action<int> OnTileTapped;

        private void Awake()
        {
            if (_mainCamera == null)
                _mainCamera = Camera.main;

            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();
            
            _inputEnabled = false; // Start disabled, enabled when pattern playback completes
            _perfectStreak = 0;
            
            // Load calibration offset from PlayerPrefs
            if (_timingConfig != null)
            {
                float savedOffset = PlayerPrefs.GetFloat("AudioLatencyOffset", 0f);
                _timingConfig.globalLatencyOffset = savedOffset;
                Debug.Log($"[InputManager] Loaded calibration offset: {savedOffset}s");
            }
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

            // Check for PowerUpPickup first (pickups have priority)
            PowerUps.PowerUpPickup pickup = hit.collider.GetComponent<PowerUps.PowerUpPickup>();
            if (pickup != null && !pickup.IsCollected)
            {
                Debug.Log($"[InputManager] Power-up pickup tapped: {pickup.PowerUpType}");
                pickup.Collect();
                return; // Don't process as tile tap
            }

            TileController tile = hit.collider.GetComponent<TileController>();
            if (tile == null)
            {
                Debug.LogWarning($"[InputManager] Hit collider '{hit.collider.name}' but no TileController component found!");
                return;
            }

            Debug.Log($"[InputManager] Tile found: index={tile.TileIndex}, name={tile.name}, position={tile.transform.position}");

            // Play visual feedback (tile audio is intentionally disabled for clarity)
            tile.PlayPulse();
            Debug.Log($"[InputManager] Playing pulse for tile {tile.TileIndex}");

            // Subtle press feedback: UI click + light haptic tick
            if (Game.Audio.AudioManager.Instance != null)
            {
                Game.Audio.AudioManager.Instance.PlayTileTap();
            }
            NeonRecall.Utilities.Haptics.LightTap();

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

            // Store input history for Undo power-up (minimal tracking)
            // We'll update this after PatternManager processes the input
            // For now, store the tile index - correctness will be determined by PatternManager
            int tappedTileIndex = tile.TileIndex;

            // Pass to PatternManager (it has its own state and duplicate guards)
            if (_patternManager != null)
            {
                Debug.Log($"[InputManager] Forwarding tap to PatternManager: tileIndex={tile.TileIndex}");
            
            // Get expected index from PatternManager before processing
            int expectedIndex = GetExpectedTileIndex(_patternManager);
            
            // Calculate timing grade if beat sync is enabled
            TimingGrade timingGrade = TimingGrade.Off;
            float distanceToBeat = 0f;
            
            if (_timingConfig != null && AudioManager.Instance?.BeatClock != null && AudioManager.Instance.BeatClock.IsRunning)
            {
                // Get distance to nearest beat with calibration offset
                BeatClock beatClock = AudioManager.Instance.BeatClock;
                distanceToBeat = beatClock.GetAbsoluteDistanceToNearestBeat();
                
                // Apply calibration offset
                distanceToBeat -= _timingConfig.globalLatencyOffset;
                distanceToBeat = Mathf.Abs(distanceToBeat);
                
                // Grade the timing
                float perfectWindow = _timingConfig.GetPerfectWindow(_currentDifficulty);
                float greatWindow = _timingConfig.GetGreatWindow(_currentDifficulty);
                
                if (distanceToBeat <= perfectWindow)
                {
                    timingGrade = TimingGrade.Perfect;
                    _perfectStreak++;
                    Debug.Log($"[InputManager] PERFECT timing! Distance: {distanceToBeat * 1000f:F1}ms, streak: {_perfectStreak}");
                }
                else if (distanceToBeat <= greatWindow)
                {
                    timingGrade = TimingGrade.Great;
                    _perfectStreak = 0; // Break streak
                    Debug.Log($"[InputManager] GREAT timing! Distance: {distanceToBeat * 1000f:F1}ms");
                }
                else
                {
                    timingGrade = TimingGrade.Off;
                    _perfectStreak = 0; // Break streak
                    Debug.Log($"[InputManager] OFF-BEAT! Distance: {distanceToBeat * 1000f:F1}ms");
                }
                
                // Fire timing event
                OnTimingGrade?.Invoke(timingGrade, distanceToBeat);
            }
            
            _patternManager.HandleTileTapped(tile.TileIndex, timingGrade);
                
                // After processing, we can't directly know if it was correct from here
                // PatternManager will handle the correctness check
                // We'll store minimal history - the undo will need to work with PatternManager
                // For now, store the input (PatternManager will handle undo logic)
            }
            else
            {
                Debug.LogError("[InputManager] Cannot process tap - PatternManager is null!");
            }

            // Invoke event for any other listeners
            OnTileTapped?.Invoke(tile.TileIndex);
        }

        /// <summary>
        /// Gets the expected tile index from PatternManager (for input history).
        /// Uses reflection as a safe read-only operation.
        /// </summary>
        private int GetExpectedTileIndex(PatternManager patternManager)
        {
            // Use reflection to access private fields (safe - only reads)
            var patternField = typeof(PatternManager).GetProperty("CurrentPattern", 
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            var inputIndexField = typeof(PatternManager).GetField("_currentInputIndex", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            
            if (patternField != null && inputIndexField != null)
            {
                var pattern = patternField.GetValue(patternManager) as System.Collections.Generic.List<int>;
                int inputIndex = (int)inputIndexField.GetValue(patternManager);
                
                if (pattern != null && inputIndex >= 0 && inputIndex < pattern.Count)
                {
                    return pattern[inputIndex];
                }
            }
            
            return -1; // Fallback
        }

        /// <summary>
        /// Undoes the last input (for Undo power-up).
        /// Returns true if undo was successful, false otherwise.
        /// </summary>
        public bool UndoLastInput()
        {
            if (_patternManager == null)
            {
                Debug.LogWarning("[InputManager] Cannot undo - PatternManager is null!");
                return false;
            }

            // Delegate to PatternManager for undo logic
            // PatternManager has the state needed to revert input
            return _patternManager.UndoLastInput();
        }

        /// <summary>
        /// Sets the difficulty profile for timing window adjustments.
        /// </summary>
        public void SetDifficulty(DifficultyProfile difficulty)
        {
            _currentDifficulty = difficulty;
            Debug.Log($"[InputManager] Difficulty set for timing windows");
        }
        
        /// <summary>
        /// Sets the beat timing configuration.
        /// </summary>
        public void SetTimingConfig(BeatTimingConfig config)
        {
            _timingConfig = config;
        }
        
        /// <summary>
        /// Resets the perfect streak counter.
        /// </summary>
        public void ResetPerfectStreak()
        {
            _perfectStreak = 0;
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

