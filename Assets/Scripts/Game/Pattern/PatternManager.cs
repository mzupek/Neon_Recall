using System.Collections;
using System.Collections.Generic;
using NeonRecall.Game.Config;
using NeonRecall.Game.Input;
using NeonRecall.Game.Run;
using NeonRecall.Game.Tiles;
using NeonRecall.Game.Visuals;
using NeonRecall.Scoring;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Game.Pattern
{
    /// <summary>
    /// Manages pattern generation, game state, and correctness tracking.
    /// Switches between "pattern playback" and "player input" modes.
    /// Integrates with RunController for run-level state management.
    /// </summary>
    public class PatternManager : MonoBehaviour
    {
        [SerializeField] private SequencePlayer _sequencePlayer;
        [SerializeField] private InputManager _inputManager;
        [SerializeField] private BoardVisualsController _visualsController;
        [SerializeField] private RunController _runController;
        [SerializeField] private ScoringSystem _scoringSystem;
        [SerializeField] private PowerUps.PowerUpManager _powerUpManager;
        [SerializeField] private GameplayFeatureFlags _featureFlags;
        [SerializeField] private PatternSequenceSet _sequenceSet;
        [SerializeField] private PatternShapeLibrary _shapeLibrary;
        [SerializeField] private int _initialPatternLength = 3;
        [SerializeField] private int _patternLengthIncrement = 1;
        
        [Header("Input Timing")]
        [Tooltip("Delay before enabling input after pattern playback completes (in seconds)")]
        [SerializeField] private float _inputDelayAfterPlayback = 0.5f;
        
        [Header("Pattern Timing")]
        [Tooltip("Delay before starting next pattern after user completes input (in seconds). Longer delay gives more time to prepare.")]
        [SerializeField] private float _delayBeforeNextPattern = 2.0f;
        
        private float _inputPhaseStartTime = 0f; // Track when input phase started for timing comparison

        private List<int> _pattern = new List<int>();
        private List<TileController> _allTiles = new List<TileController>();
        private int _currentInputIndex = 0;
        private int _lastResetFrame = -1; // Track when we last reset _currentInputIndex
        
        // Property wrapper to log ALL modifications to _currentInputIndex
        // Made public to expose for Predict power-up (read-only access from outside)
        public int CurrentInputIndex
        {
            get => _currentInputIndex;
            private set
            {
                if (_currentInputIndex != value)
                {
                    int oldValue = _currentInputIndex;
                    _currentInputIndex = value;
                    string callerInfo = "";
                    try
                    {
                        var stackFrames = new System.Diagnostics.StackTrace(true).GetFrames();
                        if (stackFrames != null && stackFrames.Length > 1)
                        {
                            var caller = stackFrames[1];
                            callerInfo = $" by {caller.GetMethod().Name}";
                        }
                    }
                    catch { }
                    Debug.Log($"[PatternManager] _currentInputIndex CHANGED: {oldValue} → {value} (frame={Time.frameCount}, lastResetFrame={_lastResetFrame}){callerInfo}");
                }
            }
        }
        private bool _inputPhaseStarted = false; // Track if we've entered input phase
        private int _currentRound = 1;
        private bool _isProcessingTap = false;
        private bool _tapHandledForCurrentStep = false;
        
        // Snapshot of pattern order when playback starts - used to detect if pattern is modified
        private List<int> _patternSnapshotAtPlaybackStart = new List<int>();
        
        // Flag to keep pattern tiles lit for the next round (set by Reveal power-up)
        private bool _keepTilesLitForNextPattern = false;
        
        // Preserved pattern for RevealPowerUp replay (set when playback starts, cleared when round advances)
        private List<int> _preservedPatternForReplay = new List<int>();
        
        // Preserved round number for when pattern is restored after pause
        private int _preservedRoundForReplay = 1;
        
        // Flag to track if playback was requested while game was paused
        private bool _pendingPlaybackWhilePaused = false;

        // Level-up transition support: while held, StartNewRound defers until released
        // (the board may be respawning; no pattern must play or accept input meanwhile).
        private bool _transitionHold = false;
        private bool _pendingRoundStartAfterHold = false;

        // Shuffle-bag state for SequenceSelectionMode.ShuffleBag (runtime only, never stored on the SO)
        private readonly List<int> _sequenceBag = new List<int>();
        private PatternSequenceSet _bagSourceSet;
        private int _lastDrawnSequenceIndex = -1;

        // Track which sequence sets have already logged missing tile warnings (warn once per run)
        private readonly HashSet<string> _sequenceSetMissingTileWarnings = new HashSet<string>();

        // Shape generation state
        private PatternShape _currentShape;
        private int _currentShapeTileIndex = 0; // Track which tile in the shape we're on
        private int _shapeStartIndex = 0; // Track where the shape started in the pattern
        private bool _isFirstRound = true; // Track if this is the first round to honor initialPatternLength

        // Allowed sequence-length range for shuffle-bag refills (0 = no filter).
        // Set per level by the arcade progression so early levels draw short sequences.
        private int _minSequenceLength = 0;
        private int _maxSequenceLength = 0;

        // Active gameplay twist for the current level (Arcade modifiers).
        private LevelModifierType _activeModifier = LevelModifierType.None;

        // One-time Reverse teaching hint: when set, the correct starting tile (the
        // pattern's LAST tile) is highlighted as input opens. Consumed on first use.
        private bool _reverseHintPending;

        /// <summary>Fired when the one-time Reverse hint was actually shown.</summary>
        public event System.Action OnReverseHintShown;

        public LevelModifierType ActiveModifier => _activeModifier;

        /// <summary>
        /// Requests the one-time Reverse teaching hint for the next input phase.
        /// </summary>
        public void SetReverseHintPending(bool pending)
        {
            _reverseHintPending = pending;
        }

        /// <summary>True when the Reverse modifier requires backwards input.</summary>
        private bool IsReverseActive => _activeModifier == LevelModifierType.Reverse;

        /// <summary>
        /// The tile the player must tap at a given input step, honoring the
        /// Reverse modifier (input order = playback order reversed).
        /// </summary>
        private int ExpectedTileAtStep(int inputStep)
        {
            if (_pattern.Count == 0)
            {
                return -1;
            }
            int index = IsReverseActive ? _pattern.Count - 1 - inputStep : inputStep;
            index = Mathf.Clamp(index, 0, _pattern.Count - 1);
            return _pattern[index];
        }

        // Energy bar (Endless Arcade life resource). Added at runtime by EndlessArcadeMode,
        // so it's resolved lazily instead of in Awake.
        private EnergySystem _energySystem;

        private EnergySystem GetEnergySystem()
        {
            if (_energySystem == null)
            {
                _energySystem = FindObjectOfType<EnergySystem>();
            }
            return _energySystem;
        }

        public enum RoundState
        {
            Idle,
            PlayingPattern,
            WaitingForInput,
            RoundComplete,
            Failed
        }

        private RoundState _state = RoundState.Idle;

        public RoundState State => _state;
        // CurrentPattern returns a copy to prevent external modification
        // This ensures the internal _pattern list order is never changed
        public List<int> CurrentPattern => new List<int>(_pattern);
        public int CurrentRound => _currentRound;
        // CurrentInputIndex is exposed as public property above (for Predict power-up)
        
        // Expose SequencePlayer and tile list for external use (e.g., InputManager highlight)
        public SequencePlayer SequencePlayer => _sequencePlayer;
        public List<TileController> Tiles => _allTiles;
        
        /// <summary>
        /// Sets a flag to keep pattern tiles lit for the next pattern playback.
        /// Called by Reveal power-up to provide visual assistance.
        /// </summary>
        public void SetKeepTilesLitForNextPattern(bool keepLit)
        {
            _keepTilesLitForNextPattern = keepLit;
            Debug.Log($"[PatternManager] Keep tiles lit flag set to: {keepLit}");
        }
        
        /// <summary>
        /// Keeps pattern tiles lit after playback completes (for Reveal power-up effect).
        /// Sets glow intensity high on all tiles in the current pattern.
        /// </summary>
        private void KeepPatternTilesLit()
        {
            KeepPatternTilesLit(_pattern);
        }
        
        /// <summary>
        /// Keeps specific pattern tiles lit (for Reveal power-up effect).
        /// Sets glow intensity high on all tiles in the provided pattern.
        /// </summary>
        public void KeepPatternTilesLit(List<int> patternToKeepLit)
        {
            if (patternToKeepLit == null || patternToKeepLit.Count == 0)
            {
                Debug.LogWarning("[PatternManager] Cannot keep tiles lit - pattern is empty!");
                return;
            }
            
            Debug.Log($"[PatternManager] Keeping {patternToKeepLit.Count} pattern tiles lit for visual assistance: [{string.Join(",", patternToKeepLit)}]");
            
            // Use _allTiles if available, otherwise find tiles from scene
            List<TileController> tilesToUse = _allTiles;
            if (tilesToUse == null || tilesToUse.Count == 0)
            {
                TileController[] sceneTiles = FindObjectsOfType<TileController>();
                if (sceneTiles != null && sceneTiles.Length > 0)
                {
                    tilesToUse = new List<TileController>(sceneTiles);
                    Debug.Log($"[PatternManager] Using {tilesToUse.Count} tiles from scene for keeping pattern lit.");
                }
                else
                {
                    Debug.LogError("[PatternManager] Cannot keep tiles lit - no tiles available!");
                    return;
                }
            }
            
            // Set high glow intensity on all pattern tiles and show order numbers
            int orderNumber = 1;
            foreach (int tileIndex in patternToKeepLit)
            {
                TileController tile = tilesToUse.Find(t => t != null && t.TileIndex == tileIndex);
                if (tile != null)
                {
                    // Set glow intensity to high (0.8 = 80% of max intensity)
                    tile.SetGlowIntensity(0.8f);
                    
                    // Show order number on tile
                    
                    tile.ShowOrderNumber(orderNumber);
                    
                    Debug.Log($"[PatternManager] Tile {tileIndex} kept lit with high glow intensity and order number {orderNumber}.");
                }
                else
                {
                    Debug.LogWarning($"[PatternManager] Tile {tileIndex} not found - cannot keep it lit.");
                }
                
                orderNumber++;
            }
        }
        
        /// <summary>
        /// Clears order numbers from all tiles (called when pattern is completed or power-up effect ends).
        /// </summary>
        public void ClearOrderNumbers()
        {
            if (_allTiles != null)
            {
                foreach (TileController tile in _allTiles)
                {
                    if (tile != null)
                    {
                        tile.HideOrderNumber();
                    }
                }
            }
            
            // Also check scene tiles as fallback
            TileController[] sceneTiles = FindObjectsOfType<TileController>();
            foreach (TileController tile in sceneTiles)
            {
                if (tile != null)
                {
                    tile.HideOrderNumber();
                }
            }
            
            Debug.Log("[PatternManager] Cleared order numbers from all tiles.");
        }

        /// <summary>
        /// Sets the state with logging for debugging.
        /// </summary>
        private void SetState(RoundState newState, string reason)
        {
            Debug.Log($"[PatternManager] State change: {_state} → {newState} ({reason})");
            _state = newState;
            OnStateChanged?.Invoke(_state);
        }

        public event System.Action<RoundState> OnStateChanged;
        public event System.Action<int> OnRoundComplete;
        public event System.Action OnPatternFailed;

        public void SetFeatureFlags(GameplayFeatureFlags featureFlags)
        {
            _featureFlags = featureFlags;
        }

        private bool ArePowerUpsEnabled()
        {
            return _featureFlags == null || _featureFlags.powerUpsEnabled;
        }

        private void Awake()
        {
            if (_sequencePlayer == null)
            {
                _sequencePlayer = FindObjectOfType<SequencePlayer>();
                
            }

            if (_inputManager == null)
                _inputManager = FindObjectOfType<InputManager>();

            if (_visualsController == null)
                _visualsController = FindObjectOfType<BoardVisualsController>();

            if (_runController == null)
                _runController = FindObjectOfType<RunController>();

            if (_scoringSystem == null)
                _scoringSystem = FindObjectOfType<ScoringSystem>();

            if (_powerUpManager == null)
                _powerUpManager = FindObjectOfType<PowerUps.PowerUpManager>();

            if (_inputManager != null)
            {
                // NOTE: InputManager calls HandleTileTapped() directly AND invokes the event
                // So we should NOT subscribe to the event to avoid double-calls
                // _inputManager.OnTileTapped += HandleTileTapped; // DISABLED to prevent double-calls
                Debug.Log("[PatternManager] InputManager found. HandleTileTapped() will be called directly by InputManager.");
            }

            if (_sequencePlayer != null)
            {
                _sequencePlayer.OnPlaybackComplete += OnPatternPlaybackComplete;
            }
            
            // Subscribe to game resume event to handle pending playback
            EventBus.OnGameResumed += OnGameResumed;
        }
        
        private void OnDestroy()
        {
            // Unsubscribe from events
            EventBus.OnGameResumed -= OnGameResumed;
        }
        
        /// <summary>
        /// Called when game resumes - starts pending playback if one was requested while paused.
        /// </summary>
        private void OnGameResumed()
        {
            
            if (_pendingPlaybackWhilePaused)
            {
                _pendingPlaybackWhilePaused = false;
                Debug.Log("[PatternManager] Game resumed - starting pending pattern playback.");
                
                // CRITICAL: If _pattern is empty but preserved pattern exists, restore it
                // This happens when StartNewRound was paused before adding the new tile
                if (_pattern.Count == 0 && _preservedPatternForReplay.Count > 0)
                {
                    _pattern = new List<int>(_preservedPatternForReplay);
                    // CRITICAL: Also restore the round number if it was preserved
                    if (_preservedRoundForReplay > 0)
                    {
                        _currentRound = _preservedRoundForReplay;
                        Debug.Log($"[PatternManager] Restored round number from preserved: {_currentRound}");
                    }
                    Debug.Log($"[PatternManager] Restored pattern from preserved pattern: [{string.Join(",", _pattern)}]");
                    
                }
                
                // CRITICAL: Ensure state is correct before starting playback
                // If state is Idle, we need to set it to PlayingPattern
                if (_state == RoundState.Idle)
                {
                    SetState(RoundState.PlayingPattern, "resuming from pause");
                    Debug.Log($"[PatternManager] State was Idle, set to PlayingPattern for playback. CurrentRound: {_currentRound}");
                    
                }
                
                StartPatternPlayback(); // Retry now that game is resumed
                
            }
            else
            {
            }
        }

        /// <summary>
        /// Initializes PatternManager with configuration from RunController.
        /// </summary>
        public void Initialize(RunController runController)
        {
            _runController = runController;

            // New run: clear any modifier left over from a previous run's level
            SetActiveModifier(LevelModifierType.None);

            // Reset first round flag and warning trackers
            _isFirstRound = true;
            _currentShape = null;
            _currentShapeTileIndex = 0;
            _sequenceSetMissingTileWarnings.Clear();

            if (_runController != null && _runController.ActiveProfile != null)
            {
                var profile = _runController.ActiveProfile;
                _initialPatternLength = profile.initialPatternLength;
                _patternLengthIncrement = profile.patternLengthIncrement;
                _sequenceSet = profile.sequenceSet;

                // Override with LevelConfig if in Guided mode
                if (_runController.CurrentLevel != null)
                {
                    _initialPatternLength = _runController.CurrentLevel.initialPatternLength;
                    _patternLengthIncrement = _runController.CurrentLevel.patternLengthIncrement;
                    if (_runController.CurrentLevel.sequenceSet != null)
                    {
                        _sequenceSet = _runController.CurrentLevel.sequenceSet;
                    }
                }

                Debug.Log($"[PatternManager] Initialized - InitialLength: {_initialPatternLength}, Increment: {_patternLengthIncrement}, DeterministicSet: {(_sequenceSet != null ? _sequenceSet.name : "none")}, ShapeLibrary: {(_shapeLibrary != null ? _shapeLibrary.name : "none")}");
            }
        }

        /// <summary>
        /// Swaps the active sequence set mid-run (used by Endless Arcade level-ups).
        /// Resets shuffle-bag state so the new pack starts fresh.
        /// </summary>
        public void SetSequenceSet(PatternSequenceSet sequenceSet)
        {
            _sequenceSet = sequenceSet;
            _sequenceBag.Clear();
            _bagSourceSet = sequenceSet;
            _lastDrawnSequenceIndex = -1;
            Debug.Log($"[PatternManager] Sequence set swapped to: {(sequenceSet != null ? sequenceSet.name : "none")}");
        }

        /// <summary>
        /// Restricts shuffle-bag draws to sequences whose length falls in [min, max].
        /// Pass 0/0 to clear the filter. The bag is rebuilt on the next draw; if the
        /// filter matches nothing in the pack, refills fall back to the full pack.
        /// </summary>
        public void SetSequenceLengthRange(int minLength, int maxLength)
        {
            if (_minSequenceLength == minLength && _maxSequenceLength == maxLength)
            {
                return;
            }

            _minSequenceLength = minLength;
            _maxSequenceLength = maxLength;
            _sequenceBag.Clear(); // Force a refill so the new filter takes effect immediately
            Debug.Log($"[PatternManager] Sequence length range set to {minLength}-{maxLength}.");
        }

        /// <summary>
        /// Sets the gameplay twist for the current level (Arcade modifiers).
        /// Reverse flips input order, Blackout dims the board during recall, and
        /// Decoy flags are forwarded to the SequencePlayer.
        /// </summary>
        public void SetActiveModifier(LevelModifierType modifier, Color? decoyColor = null)
        {
            // Always forward the decoy state: the contrast color changes per world
            // even when the modifier type itself is unchanged.
            if (_sequencePlayer != null)
            {
                _sequencePlayer.SetDecoysEnabled(modifier == LevelModifierType.Decoy, decoyColor);
            }

            if (_activeModifier == modifier)
            {
                return;
            }

            _activeModifier = modifier;
            Debug.Log($"[PatternManager] Active level modifier: {modifier}");
        }

        /// <summary>
        /// While held, StartNewRound requests are deferred instead of executed.
        /// Used by level-up transitions so no pattern starts while the board is respawning.
        /// Releasing the hold starts the deferred round, if one was requested.
        /// </summary>
        public void SetTransitionHold(bool hold)
        {
            if (_transitionHold == hold)
            {
                return;
            }

            _transitionHold = hold;
            Debug.Log($"[PatternManager] Transition hold {(hold ? "SET" : "RELEASED")}.");

            if (!hold && _pendingRoundStartAfterHold)
            {
                _pendingRoundStartAfterHold = false;
                Debug.Log("[PatternManager] Starting round that was deferred during transition.");
                StartNewRound();
            }
        }

        /// <summary>
        /// Registers a tile with the pattern manager.
        /// </summary>
        public void RegisterTile(TileController tile)
        {
            if (tile != null && !_allTiles.Contains(tile))
            {
                Debug.Log($"[PatternManager] RegisterTile: TileIndex={tile.TileIndex}");
                _allTiles.Add(tile);
                
                // Update SequencePlayer with current tile list
                if (_sequencePlayer != null)
                {
                    _sequencePlayer.SetTiles(_allTiles);
                }
            }
        }

        /// <summary>
        /// Starts a new game round.
        /// If state is Failed, Idle, or RoundComplete, appends ONE new random tile index.
        /// </summary>
        public void StartNewRound()
        {

            // Level-up transition in progress (board respawn / theme swap): defer this round
            if (_transitionHold)
            {
                _pendingRoundStartAfterHold = true;
                Debug.Log("[PatternManager] StartNewRound deferred - level transition in progress.");
                return;
            }
            
            // CRITICAL: Reset currentStep to 0 when starting new round
            _currentInputIndex = 0;
            _tapHandledForCurrentStep = false; // Reset per-step lock for new round
            _inputPhaseStarted = false; // Reset input phase flag
            Debug.Log($"[PatternManager] StartNewRound: resetting currentStep=0, _inputPhaseStarted=false");

            // Clear preserved pattern when starting a new round (old pattern is no longer valid)
            _preservedPatternForReplay.Clear();
            _preservedRoundForReplay = 1; // Reset preserved round

            // Log current state before starting round
            string patternStr = string.Join(",", _pattern);
            Debug.Log($"[PatternManager] StartNewRound: currentStep={_currentInputIndex}, pattern=[{patternStr}], patternLength={_pattern.Count}");

            // If starting fresh or after completion/failure, append one new tile
            if (_state == RoundState.Failed || _state == RoundState.Idle || _state == RoundState.RoundComplete)
            {
                
                // Update RunController phase to Playback
                if (_runController != null && _runController.Status == RunStatus.Active)
                {
                    _runController.SetPhase(RunPhase.Playback);
                }
                if (_allTiles.Count == 0)
                {
                    // Safety net: tiles exist on the board but the list was cleared (same-layout reshuffle)
                    foreach (var t in FindObjectsByType<TileController>(FindObjectsSortMode.None))
                    {
                        RegisterTile(t);
                    }
                    Debug.Log($"[PatternManager] Re-registered {_allTiles.Count} board tiles before generating pattern.");
                }
                if (_allTiles.Count == 0)
                {
                    Debug.LogWarning("[PatternManager] No tiles registered! Cannot generate pattern.");
                    return;
                }

                bool runOpeningRound = _isFirstRound && _pattern.Count == 0;
                int keepPrefix = _pattern.Count; // tiles carried over from earlier rounds stay fixed

                // Honor initialPatternLength on first round
                if (_isFirstRound && _pattern.Count == 0)
                {
                    int tilesToAdd = Mathf.Max(1, _initialPatternLength);
                    Debug.Log($"[PatternManager] First round - initializing pattern with {tilesToAdd} tiles (initialPatternLength={_initialPatternLength})");
                    
                    for (int i = 0; i < tilesToAdd; i++)
                    {
                        AddNextPatternTile();
                    }
                    
                    _isFirstRound = false;
                }
                else
                {
                    // Normal round - add tiles based on increment
                    int tilesToAdd = Mathf.Max(1, _patternLengthIncrement);
                    for (int i = 0; i < tilesToAdd; i++)
                    {
                        AddNextPatternTile();
                    }
                }

                // CRITICAL: Final validation - if any tile in pattern doesn't exist, regenerate with connected walk
                if (!ValidatePatternTiles())
                {
                    Debug.LogWarning("[PatternManager] Pattern contains missing tiles after generation - regenerating with connected walk");
                    GenerateConnectedRandomWalk();
                }

                // HARD FLOOR (Matt's rule): never a 1-tile pattern. Opening round of a run = 2,
                // every other round >= 3 (or the level's min length if higher).
                int floorLength = runOpeningRound ? 2 : Mathf.Max(3, _minSequenceLength);
                int guard = 0;
                while (_pattern.Count < floorLength && guard++ < 32)
                {
                    AddConnectedRandomTile();
                }

                // Variety pass: replace lazy back-and-forth / one-corner patterns
                if (PatternLacksVariety())
                {
                    int len = _pattern.Count;
                    for (int attempt = 0; attempt < 6 && PatternLacksVariety(); attempt++)
                    {
                        _pattern.RemoveRange(keepPrefix, _pattern.Count - keepPrefix);
                        while (_pattern.Count < len) AddConnectedRandomTile();
                    }
                    Debug.Log($"[PatternManager] Re-rolled pattern for variety: [{string.Join(",", _pattern)}]");
                }
                DecayRecentTileUse();

                string newPatternStr = string.Join(",", _pattern);
                Debug.Log($"[PatternManager] Starting new round {_currentRound}. Pattern length: {_pattern.Count}, pattern=[{newPatternStr}], currentStep={_currentInputIndex}");
            }
            else
            {
                // If already in a round, just continue with existing pattern
                Debug.Log($"[PatternManager] Continuing round {_currentRound}. Pattern length: {_pattern.Count}, currentStep={_currentInputIndex}");
            }

            // Start pattern playback
            // CRITICAL: Check if game was paused by power-up reward notification
            // If so, set pending playback flag and return - playback will start when game resumes
            if (Time.timeScale == 0f)
            {
                _pendingPlaybackWhilePaused = true;
                Debug.LogWarning("[PatternManager] Game paused before pattern playback - playback will start when game resumes.");
                return; // Don't start playback while paused
            }
            
            StartPatternPlayback();
        }

        /// <summary>
        /// Adds the next tile to the pattern.
        /// Uses shape library if available and shape is active, otherwise uses deterministic sequence or random.
        /// </summary>
        private void AddNextPatternTile()
        {
            // Try deterministic sequence first
            bool appliedDeterministicSequence = TryApplyDeterministicSequenceForRound(_currentRound);
            if (appliedDeterministicSequence)
            {
                // Validate that all tiles in the pattern exist
                if (!ValidatePatternTiles())
                {
                    Debug.LogWarning("[PatternManager] Sequence set contains missing tiles - regenerating with connected walk");
                    GenerateConnectedRandomWalk();
                }
                return;
            }

            // Try shape-based generation
            if (_shapeLibrary != null && _shapeLibrary.ShouldUseShape())
            {
                // Check if we're continuing an existing shape
                if (_currentShape != null && _currentShapeTileIndex < _currentShape.GetOffsets().Length)
                {
                    // Continue current shape
                    AddNextShapeTile();
                    return;
                }
                else if (_currentShape != null)
                {
                    // Current shape is complete - notify recognition system
                    EventBus.PublishPatternStarted(_currentShape);
                    Debug.Log($"[PatternManager] Completed shape: {_currentShape.shapeName}");
                }

                // Start a new shape
                StartNewShape();
                
                // If we successfully started a shape, return
                if (_currentShape != null)
                {
                    return;
                }
            }

            // Fallback to connected random walk over present tiles
            AddConnectedRandomTile();
        }

        /// <summary>
        /// Starts a new pattern shape at a random valid position.
        /// Validates that all shape tiles exist on the board before using the shape.
        /// </summary>
        private void StartNewShape()
        {
            if (_shapeLibrary == null)
                return;

            int gridSize = GetGridSize();
            
            // Try multiple shapes to find one that fits the present tiles
            const int maxShapeAttempts = 10;
            for (int attempt = 0; attempt < maxShapeAttempts; attempt++)
            {
                PatternShape shape = _shapeLibrary.GetRandomShape(gridSize);
                
                if (shape == null)
                {
                    continue;
                }

                int[] shapeTiles = _shapeLibrary.GenerateShapeTiles(shape, gridSize);
                
                if (shapeTiles.Length == 0)
                {
                    continue;
                }

                // CRITICAL: Validate that ALL tiles in the shape exist on the board
                bool allTilesExist = true;
                foreach (int tileIndex in shapeTiles)
                {
                    if (!TileExists(tileIndex))
                    {
                        allTilesExist = false;
                        break;
                    }
                }

                if (!allTilesExist)
                {
                    Debug.Log($"[PatternManager] Shape {shape.shapeName} references missing tiles - trying another shape (attempt {attempt + 1}/{maxShapeAttempts})");
                    continue;
                }

                // Successfully found a valid shape
                _currentShape = shape;
                _currentShapeTileIndex = 0;
                _shapeStartIndex = _pattern.Count;

                Debug.Log($"[PatternManager] Starting new shape: {shape.shapeName} with {shapeTiles.Length} tiles");

                // Add first tile of the shape
                _pattern.Add(shapeTiles[_currentShapeTileIndex]);
                _currentShapeTileIndex++;
                return;
            }

            Debug.LogWarning($"[PatternManager] Could not find valid shape after {maxShapeAttempts} attempts - falling back to connected walk");
        }

        /// <summary>
        /// Adds the next tile from the current shape.
        /// Validates that the tile exists before adding it.
        /// </summary>
        private void AddNextShapeTile()
        {
            if (_currentShape == null)
            {
                AddConnectedRandomTile();
                return;
            }

            int gridSize = GetGridSize();
            int[] shapeTiles = _shapeLibrary.GenerateShapeTiles(_currentShape, gridSize);
            
            if (shapeTiles.Length == 0 || _currentShapeTileIndex >= shapeTiles.Length)
            {
                Debug.LogWarning($"[PatternManager] Shape {_currentShape.shapeName} ended unexpectedly - falling back to connected walk");
                _currentShape = null;
                AddConnectedRandomTile();
                return;
            }

            int tileToAdd = shapeTiles[_currentShapeTileIndex];
            
            // CRITICAL: Validate that the tile exists
            if (!TileExists(tileToAdd))
            {
                Debug.LogWarning($"[PatternManager] Shape tile {tileToAdd} not found on board - aborting shape, falling back to connected walk");
                _currentShape = null;
                AddConnectedRandomTile();
                return;
            }

            _pattern.Add(tileToAdd);
            Debug.Log($"[PatternManager] Added tile {_currentShapeTileIndex + 1}/{shapeTiles.Length} of shape {_currentShape.shapeName}");
            _currentShapeTileIndex++;
        }

        /// <summary>
        /// Adds a random tile connected to the last tile in the pattern (connected walk).
        /// Falls back to any random tile if pattern is empty or no neighbors found.
        /// </summary>
        // How often each tile has shown up in recent patterns (decays each round).
        // Used to spread patterns across the whole layout instead of one corner.
        private readonly Dictionary<int, float> _recentTileUse = new Dictionary<int, float>();

        private void DecayRecentTileUse()
        {
            var keys = new List<int>(_recentTileUse.Keys);
            foreach (var k in keys) _recentTileUse[k] *= 0.6f;
        }

        /// <summary>
        /// Adds a tile chosen for variety: never the same tile twice in a row, avoids A-B-A
        /// ping-pong, favors tiles not yet in this pattern and not used much lately.
        /// Neighbors of the last tile get a small bonus so patterns still flow.
        /// </summary>
        private void AddConnectedRandomTile()
        {
            if (_allTiles.Count == 0)
            {
                Debug.LogWarning("[PatternManager] No tiles available to add!");
                return;
            }

            int n = _pattern.Count;
            int last = n > 0 ? _pattern[n - 1] : -1;
            int beforeLast = n > 1 ? _pattern[n - 2] : -1;
            var neighbors = last >= 0 ? GetNeighborTiles(last) : new List<int>();

            var candidates = new List<int>();
            var weights = new List<float>();
            float total = 0f;
            foreach (var tile in _allTiles)
            {
                if (tile == null) continue;
                int idx = tile.TileIndex;
                if (idx == last && _allTiles.Count > 1) continue;
                float w = 1f;
                if (idx == beforeLast && _allTiles.Count > 2) w *= 0.05f;   // no back-and-forth
                int inPattern = 0;
                foreach (var p in _pattern) if (p == idx) inPattern++;
                w /= (1f + inPattern) * (1f + inPattern);                   // spread within pattern
                _recentTileUse.TryGetValue(idx, out float recent);
                w /= 1f + recent;                                           // spread across rounds
                if (neighbors.Contains(idx)) w *= 1.5f;                     // gentle flow
                candidates.Add(idx);
                weights.Add(w);
                total += w;
            }

            int tileIndex = candidates.Count > 0 ? candidates[0] : _allTiles[0].TileIndex;
            float roll = Random.value * total;
            for (int c = 0; c < candidates.Count; c++)
            {
                roll -= weights[c];
                if (roll <= 0f) { tileIndex = candidates[c]; break; }
            }

            _pattern.Add(tileIndex);
            _recentTileUse.TryGetValue(tileIndex, out float used);
            _recentTileUse[tileIndex] = used + 1f;
        }

        /// <summary>True if the pattern is a lazy 2-tile toggle or ignores most of the board.</summary>
        private bool PatternLacksVariety()
        {
            if (_pattern.Count < 3) return false;
            var distinct = new HashSet<int>(_pattern);
            int wanted = Mathf.Min(_allTiles.Count, Mathf.Max(3, Mathf.CeilToInt(_pattern.Count * 0.6f)));
            if (distinct.Count < wanted) return true;
            int pingPongs = 0;
            for (int k = 2; k < _pattern.Count; k++)
                if (_pattern[k] == _pattern[k - 2]) pingPongs++;
            return pingPongs > 0 && _allTiles.Count > 2;
        }

        /// <summary>
        /// Generates a full pattern using connected random walk over present tiles.
        /// Used when sequence sets can't be satisfied.
        /// </summary>
        private void GenerateConnectedRandomWalk()
        {
            if (_allTiles.Count == 0)
            {
                Debug.LogWarning("[PatternManager] No tiles available for connected walk!");
                return;
            }

            _pattern.Clear();
            
            // Determine pattern length (honor initialPatternLength on first round)
            int targetLength = _isFirstRound ? Mathf.Max(1, _initialPatternLength) : Mathf.Max(1, _patternLengthIncrement);
            
            // Start with a random tile
            int startIndex = Random.Range(0, _allTiles.Count);
            _pattern.Add(_allTiles[startIndex].TileIndex);
            
            // Build the rest via connected walk
            for (int i = 1; i < targetLength; i++)
            {
                AddConnectedRandomTile();
            }
            
            Debug.Log($"[PatternManager] Generated connected random walk: [{string.Join(",", _pattern)}]");
        }

        /// <summary>
        /// Checks if a tile index exists in the registered tiles.
        /// </summary>
        private bool TileExists(int tileIndex)
        {
            return _allTiles.Exists(t => t != null && t.TileIndex == tileIndex);
        }

        /// <summary>
        /// Gets the neighbor tiles of a given tile (4-connected).
        /// </summary>
        private List<int> GetNeighborTiles(int tileIndex)
        {
            List<int> neighbors = new List<int>();
            
            if (!TileExists(tileIndex))
                return neighbors;

            int gridSize = GetGridSize();
            int x = tileIndex % gridSize;
            int y = tileIndex / gridSize;

            // Check 4 neighbors (up, down, left, right)
            int[] dx = { 0, 0, -1, 1 };
            int[] dy = { -1, 1, 0, 0 };

            for (int i = 0; i < 4; i++)
            {
                int nx = x + dx[i];
                int ny = y + dy[i];

                if (nx >= 0 && nx < gridSize && ny >= 0 && ny < gridSize)
                {
                    int neighborIndex = ny * gridSize + nx;
                    if (TileExists(neighborIndex))
                    {
                        neighbors.Add(neighborIndex);
                    }
                }
            }

            return neighbors;
        }

        /// <summary>
        /// Validates that all tiles in the current pattern exist on the board.
        /// </summary>
        private bool ValidatePatternTiles()
        {
            foreach (int tileIndex in _pattern)
            {
                if (!TileExists(tileIndex))
                {
                    Debug.LogWarning($"[PatternManager] Pattern validation failed: tile {tileIndex} not found on board");
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Gets the current grid size from registered tiles.
        /// </summary>
        private int GetGridSize()
        {
            if (_allTiles.Count == 0)
                return 3; // Default

            // Calculate grid size from tile count (assumes square grid)
            return Mathf.RoundToInt(Mathf.Sqrt(_allTiles.Count));
        }

        /// <summary>
        /// Starts playing back the current pattern.
        /// Can be called to replay the pattern (e.g., by RewindPowerUp).
        /// </summary>
        public void StartPatternPlayback()
        {
            
            // CRITICAL FIX: Never start playback when game is paused - coroutines will complete instantly when resumed
            if (Time.timeScale == 0f)
            {
                Debug.LogWarning("[PatternManager] Cannot start playback while game is paused. Will start when game resumes.");
                _pendingPlaybackWhilePaused = true;
                
                return;
            }
            
            // CRITICAL FIX: Always stop any running/paused coroutines before starting a new playback.
            // This prevents paused coroutines from completing when the game resumes and clearing the pattern.
            // This ensures RevealPowerUp can replay the pattern even if a previous playback was paused.
            if (_sequencePlayer != null)
            {
                // Stop any running coroutines (including paused ones) to prevent them from completing
                // when Time.timeScale changes back to 1
                if (_sequencePlayer.IsPlaying)
                {
                    Debug.LogWarning("[PatternManager] Stopping paused/interrupted playback before starting new one.");
                    _sequencePlayer.StopPlayback();
                    
                }
                else
                {
                    // Even if IsPlaying is false, there might be a paused coroutine still running
                    // Stop all coroutines to be safe (this is a no-op if no coroutines are running)
                    _sequencePlayer.StopPlayback();
                    
                }
            }
            
            // CRITICAL FIX: If pattern is empty but we have a preserved pattern, use it for replay
            // This handles the case where a paused playback completed and cleared the pattern
            if (_pattern.Count == 0 && _preservedPatternForReplay.Count > 0)
            {
                Debug.LogWarning($"[PatternManager] Pattern is empty, but using preserved pattern for replay: [{string.Join(",", _preservedPatternForReplay)}]");
                _pattern = new List<int>(_preservedPatternForReplay);
                
            }
            else if (_pattern.Count == 0)
            {
                Debug.LogWarning("[PatternManager] No pattern to play!");
                
                return;
            }

            // CRITICAL: Reset currentStep to 0 before playback begins
            _currentInputIndex = 0;
            _tapHandledForCurrentStep = false;
            _inputPhaseStarted = false; // Reset input phase flag before playback
            Debug.Log($"[PatternManager] ENTER playback, resetting currentStep=0, _inputPhaseStarted=false");

            string patternStr = string.Join(",", _pattern);
            Debug.Log($"[PatternManager] StartPatternPlayback: currentStep={_currentInputIndex}, pattern=[{patternStr}], patternLength={_pattern.Count}");
            Debug.Log($"[PatternManager] Playback pattern order = {patternStr}");
            
            // Take snapshot of pattern order to detect any modifications
            _patternSnapshotAtPlaybackStart = new List<int>(_pattern);
            
            // CRITICAL: Preserve pattern for RevealPowerUp replay
            // This ensures the pattern is available even if playback completes and clears it
            _preservedPatternForReplay = new List<int>(_pattern);
            Debug.Log($"[PatternManager] Preserved pattern for replay: [{string.Join(",", _preservedPatternForReplay)}]");
            
            SetState(RoundState.PlayingPattern, "starting pattern playback");

            if (_inputManager != null)
            {
                Debug.Log($"[PatternManager] Disabling input - starting pattern playback. Pattern length={_pattern.Count}, state={_state}");
                _inputManager.SetInputEnabled(false);
            }

            if (_sequencePlayer != null)
            {
                
                // Ensure event subscription is active (defensive check)
                // CRITICAL: The -= operator only removes the specific delegate instance, not all subscribers
                // So this is safe - it won't remove RevealPowerUp's subscription
                // Remove our subscription if it exists (safe even if it doesn't exist)
                int subscriberCountBefore = _sequencePlayer.GetOnPlaybackCompleteSubscriberCount();
                _sequencePlayer.OnPlaybackComplete -= OnPatternPlaybackComplete;
                int subscriberCountAfterRemove = _sequencePlayer.GetOnPlaybackCompleteSubscriberCount();
                
                // Add our subscription (will be a no-op if already subscribed, but safe to do)
                _sequencePlayer.OnPlaybackComplete += OnPatternPlaybackComplete;
                int subscriberCountAfterAdd = _sequencePlayer.GetOnPlaybackCompleteSubscriberCount();
                
                // Pass a copy to SequencePlayer to ensure it cannot modify the original
                List<int> patternCopy = new List<int>(_pattern);
                
                _sequencePlayer.PlaySequence(patternCopy, _allTiles);
                
            }
            else
            {
                Debug.LogError("[PatternManager] StartPatternPlayback: _sequencePlayer is null! Cannot play pattern.");
                
            }
        }

        /// <summary>
        /// Handles completion of pattern playback.
        /// </summary>
        public void OnPatternPlaybackComplete()
        {
            
            Debug.Log($"[PatternManager] ===== OnPatternPlaybackComplete CALLED =====");
            Debug.Log($"[PatternManager] Pattern playback complete. Waiting for input... currentStep BEFORE reset={_currentInputIndex}, _inputPhaseStarted={_inputPhaseStarted}");
            
            // CRITICAL: Reset current input index to 0 when input phase begins
            // This ensures currentStep is always 0 when entering input mode
            int oldValue = _currentInputIndex;
            
            // BULLETPROOF: Force reset to 0, no matter what
            CurrentInputIndex = 0;
            _tapHandledForCurrentStep = false; // Reset per-step lock for new input phase
            _inputPhaseStarted = true; // Mark that we've entered input phase
            _lastResetFrame = Time.frameCount; // Track when we reset
            
            // IMMEDIATE VERIFICATION: Check that reset worked
            if (CurrentInputIndex != 0)
            {
                Debug.LogError($"[PatternManager] CRITICAL: Reset to 0 FAILED immediately! currentStep={CurrentInputIndex}. This should be impossible!");
                CurrentInputIndex = 0; // Force again
            }
            
            Debug.Log($"[PatternManager] OnPatternPlaybackComplete: Reset {oldValue} → {CurrentInputIndex}. Verified: {CurrentInputIndex == 0}, frame={Time.frameCount}");
            
            string patternStr = string.Join(",", _pattern);
            string snapshotStr = string.Join(",", _patternSnapshotAtPlaybackStart);
            int expectedFirstTile = ExpectedTileAtStep(0); // Reverse modifier aware
            Debug.Log($"[PatternManager] OnPatternPlaybackComplete → RESET currentStep: {oldValue} → 0. pattern=[{patternStr}], patternLength={_pattern.Count}");
            Debug.Log($"[PatternManager] INPUT pattern order (after playback) = {patternStr}");
            Debug.Log($"[PatternManager] ENTER input mode, currentStep={_currentInputIndex}, expected={expectedFirstTile}");
            Debug.Log($"[PatternManager] ===== OnPatternPlaybackComplete COMPLETE =====");
            
            // Validate pattern order hasn't changed
            if (_pattern.Count != _patternSnapshotAtPlaybackStart.Count)
            {
                Debug.LogError($"[PatternManager] CRITICAL: Pattern length changed! Was {_patternSnapshotAtPlaybackStart.Count}, now {_pattern.Count}");
            }
            else
            {
                bool orderChanged = false;
                for (int i = 0; i < _pattern.Count; i++)
                {
                    if (_pattern[i] != _patternSnapshotAtPlaybackStart[i])
                    {
                        orderChanged = true;
                        Debug.LogError($"[PatternManager] CRITICAL: Pattern order changed at index {i}! Was {_patternSnapshotAtPlaybackStart[i]}, now {_pattern[i]}");
                        break;
                    }
                }
                if (!orderChanged)
                {
                    Debug.Log($"[PatternManager] Pattern order validated: unchanged from playback start. pattern=[{patternStr}]");
                }
            }
            
            SetState(RoundState.WaitingForInput, "pattern playback completed");

            // Update RunController phase to WaitingForInput
            if (_runController != null && _runController.Status == RunStatus.Active)
            {
                _runController.SetPhase(RunPhase.WaitingForInput);
            }

            // CRITICAL: Double-check that reset worked (we already reset above, but verify)
            if (_currentInputIndex != 0)
            {
                Debug.LogError($"[PatternManager] CRITICAL: OnPatternPlaybackComplete() reset failed! currentStep={_currentInputIndex} should be 0. Forcing reset now.");
                _currentInputIndex = 0;
                _tapHandledForCurrentStep = false;
            }
            
            Debug.Log($"[PatternManager] OnPatternPlaybackComplete: Verified currentStep={_currentInputIndex}. Ready for input.");

            // Blackout modifier: the board goes dark for the recall phase. Applied
            // BEFORE the Reveal check below so Reveal can still light pattern tiles
            // over the darkness (a satisfying counter to this twist).
            if (_activeModifier == LevelModifierType.Blackout && _visualsController != null)
            {
                _visualsController.DimAllInstant(LevelModifierInfo.BlackoutBrightness);
                Debug.Log("[PatternManager] Blackout modifier: board dimmed for recall phase.");
            }

            // Check if we should keep tiles lit for this pattern (set by Reveal power-up)
            if (_keepTilesLitForNextPattern)
            {
                KeepPatternTilesLit();
                _keepTilesLitForNextPattern = false; // Clear flag after using it
                Debug.Log("[PatternManager] Pattern tiles kept lit (Reveal power-up effect).");
            }

            // TIMING FIX: Add delay before enabling input to give player time to prepare
            // This prevents the pattern from feeling like it's jumping in too quick
            StartCoroutine(EnableInputAfterDelay(expectedFirstTile));
        }
        
        /// <summary>
        /// Coroutine that waits before enabling input after pattern playback completes.
        /// </summary>
        private IEnumerator EnableInputAfterDelay(int expectedFirstTile)
        {
            
            yield return new WaitForSeconds(_inputDelayAfterPlayback);
            
            if (_inputManager != null)
            {
                // CRITICAL: Final safety check right before enabling input
                // This is the LAST chance to fix _currentInputIndex before input is enabled
                if (_currentInputIndex != 0)
                {
                    Debug.LogError($"[PatternManager] CRITICAL BUG: currentStep={_currentInputIndex} right before enabling input! Forcing reset.");
                    _currentInputIndex = 0;
                    _tapHandledForCurrentStep = false;
                }
                
                // Track when input phase actually starts for timing comparison
                _inputPhaseStartTime = Time.time;
                
                // expectedFirstTile is already declared above, reuse it
                Debug.Log($"[PatternManager] ENABLING INPUT - playback complete. currentStep={_currentInputIndex}, expected first tile={expectedFirstTile}, _inputPhaseStarted={_inputPhaseStarted}, pattern=[{string.Join(",", _pattern)}]");
                _inputManager.SetInputEnabled(true);
                Debug.Log($"[InputManager] Input enabled by PatternManager. Ready for player taps. Expected first tile: {expectedFirstTile}");

                // One-time Reverse teaching hint: point at the correct starting tile
                // (the LAST tile of the pattern) so "enter backwards" is learned by
                // seeing, not by reading. Shown once per player, ever.
                if (_reverseHintPending && IsReverseActive && _pattern.Count > 0 && _sequencePlayer != null)
                {
                    _reverseHintPending = false;
                    _sequencePlayer.PreviewNextTile(ExpectedTileAtStep(0), _allTiles, 2.5f);
                    Debug.Log("[PatternManager] Reverse hint shown: highlighted the pattern's last tile as the starting tap.");
                    OnReverseHintShown?.Invoke();
                }
                
                // CRITICAL: One final verification AFTER enabling input
                // This catches any race conditions or unexpected modifications
                if (_currentInputIndex != 0)
                {
                    Debug.LogError($"[PatternManager] CRITICAL: currentStep changed to {_currentInputIndex} AFTER enabling input! Something is modifying it. Forcing reset.");
                    _currentInputIndex = 0;
                    _tapHandledForCurrentStep = false;
                }
                
                // Store the value for later verification
                int savedInputIndex = _currentInputIndex;
                Debug.Log($"[PatternManager] OnPatternPlaybackComplete EXIT: _currentInputIndex={savedInputIndex}, _inputPhaseStarted={_inputPhaseStarted}");
            }
        }

        /// <summary>
        /// Handles tile tap input from the player.
        /// 
        /// Expected behavior:
        /// Round 1: pattern [A]
        ///  - Playback: A
        ///  - Input: tap A → success
        ///
        /// Round 2: pattern [A, B]
        ///  - Playback: A, B
        ///  - Input: tap A → correct (step 1/2)
        ///           tap B → correct (step 2/2) → success
        ///
        /// Any extra or duplicate tap while State != WaitingForInput or while a tap is already processing
        /// must be ignored by guards above.
        /// </summary>
        public void HandleTileTapped(int tileIndex, Game.Rhythm.TimingGrade timingGrade = Game.Rhythm.TimingGrade.Off)
        {
            // Global guard: ignore taps if not in input phase
            if (_state != RoundState.WaitingForInput)
            {
                Debug.Log($"[PatternManager] Ignoring tap {tileIndex} - state={_state}");
                return;
            }
            
            // SIMPLE FIX: Only reset to 0 if _currentInputIndex is out of bounds (>= pattern.Count)
            // This handles the case where _currentInputIndex wasn't properly reset before input phase
            // BUT we don't reset if it's a valid index (0 to pattern.Count-1) because that would break subsequent taps
            if (_currentInputIndex >= _pattern.Count)
            {
                Debug.LogWarning($"[PatternManager] Resetting currentStep from {_currentInputIndex} to 0 (out of bounds, pattern length={_pattern.Count}).");
                _currentInputIndex = 0;
                _tapHandledForCurrentStep = false;
            }
            // Also reset if it's negative (shouldn't happen, but safety check)
            else if (_currentInputIndex < 0)
            {
                Debug.LogWarning($"[PatternManager] Resetting currentStep from {_currentInputIndex} to 0 (negative value).");
                _currentInputIndex = 0;
                _tapHandledForCurrentStep = false;
            }

            // Re-entrancy guard: prevent double-processing in same frame or overlapping coroutines
            if (_isProcessingTap)
            {
                Debug.Log($"[PatternManager] Ignoring tap {tileIndex} - already processing a tap this frame.");
                return;
            }

            // Per-step lock: only ONE tap allowed per step, even if InputManager fires multiple times
            if (_tapHandledForCurrentStep)
            {
                Debug.Log($"[PatternManager] Ignoring duplicate tap {tileIndex} at step {_currentInputIndex} - step already handled.");
                return;
            }

            _isProcessingTap = true;
            _tapHandledForCurrentStep = true; // Lock this step
            try
            {
                // Bounds safety
                if (_currentInputIndex < 0 || _currentInputIndex >= _pattern.Count)
                {
                    Debug.LogWarning($"[PatternManager] Invalid currentStep {_currentInputIndex} for patternLength={_pattern.Count}. Clamping to 0 and ignoring tap.");
                    _currentInputIndex = 0;
                    return;
                }
                
                // Additional check: if this is the first tap and _inputPhaseStarted is false, something is wrong
                if (!_inputPhaseStarted && _currentInputIndex == 0)
                {
                    Debug.LogWarning($"[PatternManager] WARNING: First tap received but _inputPhaseStarted=false. OnPatternPlaybackComplete() may not have been called. Setting flag now.");
                    _inputPhaseStarted = true;
                }

                string patternStr = string.Join(",", _pattern);
                int expectedTile = ExpectedTileAtStep(_currentInputIndex); // Reverse modifier aware
                float tapTime = Time.time;
                float timeSinceInputPhaseStart = tapTime - _inputPhaseStartTime;
                
                Debug.Log($"[PatternManager] INPUT pattern order = {patternStr}");
                Debug.Log($"[PatternManager] HandleTileTapped EVALUATING: tile={tileIndex}, step={_currentInputIndex}/{_pattern.Count}, expected={expectedTile}, pattern=[{patternStr}], state={_state}");
                Debug.Log($"[PatternManager] Input timing: timeSinceInputStart={timeSinceInputPhaseStart:F3}s");

                if (tileIndex != expectedTile)
                {
                    Debug.LogWarning($"[PatternManager] WRONG tile. Expected {expectedTile}, got {tileIndex}. Failing round.");
                    _tapHandledForCurrentStep = false; // Unlock on failure
                    // Wrong input - pattern failed - use coroutine for visual feedback
                    TileController wrongTile = _allTiles.Find(t => t.TileIndex == tileIndex);
                    StartCoroutine(HandleFailure(wrongTile));
                    return;
                }

                // Correct tile
                // CRITICAL: This is the ONLY place _currentInputIndex should increment
                int oldStep = CurrentInputIndex;
                CurrentInputIndex = oldStep + 1;
                Debug.Log($"[PatternManager] INCREMENT: _currentInputIndex {oldStep} → {CurrentInputIndex} (after correct tile match), frame={Time.frameCount}, lastResetFrame={_lastResetFrame}");
                _tapHandledForCurrentStep = false; // Unlock for next step
                Debug.Log($"[PatternManager] Step advanced to {_currentInputIndex}");
                Debug.Log($"[PatternManager] Incrementing step: oldStep={oldStep}, newStep={_currentInputIndex}, patternLength={_pattern.Count}");
                Debug.Log($"[PatternManager] Correct tile at step {_currentInputIndex}/{_pattern.Count}");
                
                // Record timing grade for scoring
                if (_scoringSystem != null)
                {
                    _scoringSystem.RecordTimingGrade(timingGrade);
                }

                if (_currentInputIndex >= _pattern.Count)
                {
                    Debug.Log("[PatternManager] Pattern completed successfully. Triggering success feedback.");
                    // Pattern complete: success handling
                    StartCoroutine(HandleSuccess());
                }
                else
                {
                    Debug.Log("[PatternManager] Correct so far. Waiting for next input.");
                }
            }
            finally
            {
                _isProcessingTap = false;
            }
        }

        /// <summary>
        /// Handles successful pattern completion with visual feedback.
        /// Integrates with RunController and ScoringSystem.
        /// </summary>
        private IEnumerator HandleSuccess()
        {
            
            Debug.Log("[PatternManager] Pattern completed successfully. Playing success feedback.");
            
            // CRITICAL: Preserve pattern BEFORE clearing it (for RevealPowerUp replay)
            // This ensures the pattern is available even if power-up notification appears after round completion
            if (_pattern.Count > 0)
            {
                _preservedPatternForReplay = new List<int>(_pattern);
                // CRITICAL: Also preserve the current round number
                _preservedRoundForReplay = _currentRound;
                Debug.Log($"[PatternManager] Preserved pattern for replay on round completion: [{string.Join(",", _preservedPatternForReplay)}], round: {_currentRound}");
                
            }
            
            SetState(RoundState.RoundComplete, "pattern completed successfully");
            OnRoundComplete?.Invoke(_currentRound);
            
            if (_inputManager != null)
            {
                Debug.Log($"[PatternManager] Disabling input - pattern completed successfully. Round={_currentRound}");
                _inputManager.SetInputEnabled(false);
            }

            // Blackout modifier: lift the darkness before the success flash
            if (_activeModifier == LevelModifierType.Blackout && _visualsController != null)
            {
                _visualsController.RestoreAllTilesInstant();
            }

            // Update RunController: Increment streak
            if (_runController != null)
            {
                _runController.IncrementStreak();

                // Level meter: +1 per completed sequence. Doing this on COMPLETION (not at
                // sequence start) means the meter fills the moment the player succeeds, and
                // any level-up triggered by crossing the threshold fires while the round is
                // safely in RoundComplete state (before the next pattern starts).
                _runController.IncrementDepth();
            }

            // Energy bar: completing a sequence restores some life (Endless Arcade)
            var successEnergy = GetEnergySystem();
            if (successEnergy != null && successEnergy.EnabledForRun)
            {
                successEnergy.OnSequenceCompleted();
            }

            // Calculate and add score via ScoringSystem
            if (_scoringSystem != null)
            {
                _scoringSystem.OnSequenceCompleted();
            }

            // Flash success feedback
            if (_visualsController != null)
            {
                yield return _visualsController.FlashSuccess();
            }

            // Wait a brief moment before advancing
            yield return new WaitForSeconds(0.1f);

            // Advance to next round
            _currentRound++;
            StartCoroutine(AdvanceToNextRound());
        }

        /// <summary>
        /// Skips the current round, completing it instantly.
        /// Fires the same completion events as a successful player input.
        /// Used by Skip power-up.
        /// </summary>
        public void SkipRound()
        {
            if (_state != RoundState.WaitingForInput)
            {
                Debug.LogWarning($"[PatternManager] Cannot skip round - not in input phase. State: {_state}");
                return;
            }

            Debug.Log("[PatternManager] Round skipped via power-up. Triggering completion logic.");

            // Fire completion events (same as HandleSuccess but without visual feedback)
            SetState(RoundState.RoundComplete, "round skipped via power-up");
            OnRoundComplete?.Invoke(_currentRound);

            if (_inputManager != null)
            {
                _inputManager.SetInputEnabled(false);
            }

            // Blackout modifier: lift the darkness (no flash restores it on skip)
            if (_activeModifier == LevelModifierType.Blackout && _visualsController != null)
            {
                _visualsController.RestoreAllTilesInstant();
            }

            // Update RunController: Increment streak + level meter (same as HandleSuccess)
            if (_runController != null)
            {
                _runController.IncrementStreak();
                _runController.IncrementDepth();
            }

            // Calculate and add score via ScoringSystem
            if (_scoringSystem != null)
            {
                _scoringSystem.OnSequenceCompleted();
            }

            // Advance to next round immediately (no visual feedback delay)
            _currentRound++;
            StartCoroutine(AdvanceToNextRound());
        }

        /// <summary>
        /// Undoes the last input (for Undo power-up).
        /// Reverts _currentInputIndex and unlocks the step for retry.
        /// Returns true if undo was successful, false otherwise.
        /// </summary>
        public bool UndoLastInput()
        {
            if (_state != RoundState.WaitingForInput)
            {
                Debug.LogWarning($"[PatternManager] Cannot undo - not in input phase. State: {_state}");
                return false;
            }

            // Can only undo if we've made at least one input
            if (_currentInputIndex <= 0)
            {
                Debug.LogWarning("[PatternManager] Cannot undo - no input to undo.");
                return false;
            }

            // Revert to previous step
            int previousStep = _currentInputIndex - 1;
            CurrentInputIndex = previousStep;
            _tapHandledForCurrentStep = false; // Unlock the step for retry

            Debug.Log($"[PatternManager] Undo successful - reverted to step {previousStep}/{_pattern.Count}");
            return true;
        }

        /// <summary>
        /// Handles pattern failure with visual feedback.
        /// Integrates with RunController for mistake tolerance and run failure.
        /// </summary>
        private IEnumerator HandleFailure(TileController wrongTile)
        {
            int wrongTileIndex = wrongTile != null ? wrongTile.TileIndex : -1;
            int expectedIndex = (_currentInputIndex > 0 && _currentInputIndex <= _pattern.Count) 
                ? _pattern[_currentInputIndex - 1] 
                : (_pattern.Count > 0 ? _pattern[0] : -1);
            Debug.LogWarning($"[PatternManager] WRONG tile. Expected {expectedIndex}, got {wrongTileIndex}. Round failed.");
            
            // Disable input immediately
            if (_inputManager != null)
            {
                Debug.Log($"[PatternManager] Disabling input - pattern failed. Wrong tile tapped. Round={_currentRound}");
                _inputManager.SetInputEnabled(false);
            }

            // NOTE: Streak is NOT reset on failure - it persists so it can be shown in Game Over panel
            // Streak will only reset when a new run starts (via RunController.Reset())

            // Blackout modifier: lift the darkness so the failure flash reads clearly
            if (_activeModifier == LevelModifierType.Blackout && _visualsController != null)
            {
                _visualsController.RestoreAllTilesInstant();
            }

            // Flash failure feedback
            if (_visualsController != null)
            {
                yield return _visualsController.FlashFailure(wrongTile);
            }

            // Check for SecondChancePowerUp before failing
            bool mistakeForgiven = false;
            if (ArePowerUpsEnabled() && _powerUpManager != null)
            {
                var secondChance = _powerUpManager.GetActivePowerUp<PowerUps.SecondChancePowerUp>();
                if (secondChance != null && secondChance.IsActive)
                {
                    mistakeForgiven = secondChance.ForgiveMistake();
                    if (mistakeForgiven)
                    {
                        Debug.Log("[PatternManager] Mistake forgiven by SecondChancePowerUp. Continuing run...");
                        // Don't fail - continue the round
                        SetState(RoundState.WaitingForInput, "mistake forgiven by power-up");
                        if (_inputManager != null)
                        {
                            _inputManager.SetInputEnabled(true);
                        }
                        // Reset input index to allow retry
                        CurrentInputIndex = 0;
                        _tapHandledForCurrentStep = false;
                        yield break; // Exit coroutine - don't fail
                    }
                }

                // Check ExtraLifePowerUp
                if (!mistakeForgiven)
                {
                    var extraLife = _powerUpManager.GetActivePowerUp<PowerUps.ExtraLifePowerUp>();
                    if (extraLife != null && extraLife.IsActive)
                    {
                        mistakeForgiven = extraLife.ForgiveMistake();
                        if (mistakeForgiven)
                        {
                            Debug.Log("[PatternManager] Mistake forgiven by ExtraLifePowerUp. Continuing run...");
                            // Don't fail - continue the round
                            SetState(RoundState.WaitingForInput, "mistake forgiven by extra life");
                            if (_inputManager != null)
                            {
                                _inputManager.SetInputEnabled(true);
                            }
                            // Reset input index to allow retry
                            CurrentInputIndex = 0;
                            _tapHandledForCurrentStep = false;
                            yield break; // Exit coroutine - don't fail
                        }
                    }
                }

                // Also check ShieldPowerUp (legacy support)
                if (!mistakeForgiven && _powerUpManager.CheckShield())
                {
                    mistakeForgiven = true;
                    Debug.Log("[PatternManager] Mistake absorbed by ShieldPowerUp. Continuing run...");
                    SetState(RoundState.WaitingForInput, "mistake absorbed by shield");
                    if (_inputManager != null)
                    {
                        _inputManager.SetInputEnabled(true);
                    }
                    CurrentInputIndex = 0;
                    _tapHandledForCurrentStep = false;
                    yield break;
                }
            }

            // Energy bar (Endless Arcade): the mistake drains energy. If any remains,
            // the player survives and the SAME sequence replays from the start.
            if (!mistakeForgiven)
            {
                var energySystem = GetEnergySystem();
                if (energySystem != null && energySystem.EnabledForRun &&
                    _runController != null && _runController.IsEndlessArcadeMode &&
                    _runController.Status == RunStatus.Active)
                {
                    if (energySystem.TryAbsorbMistake())
                    {
                        Debug.Log("[PatternManager] Mistake absorbed by energy bar - replaying the same sequence.");

                        // Let the red flash read before the replay starts
                        yield return new WaitForSeconds(0.5f);

                        CurrentInputIndex = 0;
                        _tapHandledForCurrentStep = false;
                        StartPatternPlayback(); // Re-uses _pattern: same sequence, from the top
                        yield break;
                    }

                    Debug.Log("[PatternManager] Energy bar empty - run over.");
                }
            }

            // If mistake was not forgiven, proceed with failure
            if (!mistakeForgiven)
            {
                // Set state to Failed after animation
                SetState(RoundState.Failed, "wrong tile selected");
                OnPatternFailed?.Invoke();

                // Missing always causes game over (no mistake tolerance)
                // Power-ups can forgive mistakes, but if not forgiven, run fails immediately
                if (_runController != null)
                {
                    _runController.SetStatus(RunStatus.Failed);
                    Debug.Log("[PatternManager] Pattern failed - run ended. Streak preserved for Game Over display.");
                }
            }
        }

        /// <summary>
        /// Advances to the next round after a short delay.
        /// </summary>
        private IEnumerator AdvanceToNextRound()
        {
            // Clear order numbers from tiles (in case they were shown by Reveal power-up)
            ClearOrderNumbers();
            
            // Restore tiles to normal brightness before starting next round
            // (in case they were kept lit by Reveal power-up)
            if (_visualsController != null)
            {
                _visualsController.RestoreAllTilesInstant();
                Debug.Log("[PatternManager] Restored all tiles to normal brightness before next round.");
            }
            
            // CRITICAL: Reset currentStep to 0 before advancing to next round
            _currentInputIndex = 0;
            Debug.Log($"[PatternManager] AdvanceToNextRound: resetting currentStep=0 before starting new round");
            yield return new WaitForSeconds(_delayBeforeNextPattern);
            StartNewRound();
        }

        private bool TryApplyDeterministicSequenceForRound(int roundNumber)
        {
            if (_sequenceSet == null)
            {
                return false;
            }

            List<int> sequenceForRound;
            if (_sequenceSet.selectionMode == SequenceSelectionMode.ShuffleBag)
            {
                if (!TryDrawFromShuffleBag(out sequenceForRound))
                {
                    return false;
                }
            }
            else if (!_sequenceSet.TryGetSequenceForRound(roundNumber, out sequenceForRound))
            {
                return false;
            }

            if (sequenceForRound == null || sequenceForRound.Count == 0)
            {
                return false;
            }

            foreach (int tileIndex in sequenceForRound)
            {
                bool tileExists = _allTiles.Exists(t => t != null && t.TileIndex == tileIndex);
                if (!tileExists)
                {
                    // Warn only once per sequence set per run
                    string warningKey = $"{_sequenceSet.name}_{roundNumber}";
                    if (!_sequenceSetMissingTileWarnings.Contains(warningKey))
                    {
                        Debug.LogWarning($"[PatternManager] Sequence set '{_sequenceSet.name}' references inactive/missing tile index {tileIndex} for round {roundNumber}. Falling back to connected walk (warning shown once per level).");
                        _sequenceSetMissingTileWarnings.Add(warningKey);
                    }
                    return false;
                }
            }

            _pattern = new List<int>(sequenceForRound);

            Debug.Log($"[PatternManager] Using deterministic sequence for round {roundNumber}: [{string.Join(",", _pattern)}]");
            return true;
        }

        /// <summary>
        /// Draws the next sequence index from the shuffle bag (Tetris-style):
        /// all sequences play once in random order before any repeats, and the
        /// first draw after a refill never repeats the previously drawn sequence.
        /// </summary>
        private bool TryDrawFromShuffleBag(out List<int> sequence)
        {
            sequence = null;
            if (_sequenceSet == null || _sequenceSet.sequences == null || _sequenceSet.sequences.Count == 0)
            {
                return false;
            }

            // Reset bag state if the sequence set was swapped without going through SetSequenceSet
            if (_bagSourceSet != _sequenceSet)
            {
                _sequenceBag.Clear();
                _bagSourceSet = _sequenceSet;
                _lastDrawnSequenceIndex = -1;
            }

            // At most one refill per draw; entries with empty tile lists are skipped
            for (int refills = 0; refills < 2; refills++)
            {
                while (_sequenceBag.Count > 0)
                {
                    int drawnIndex = _sequenceBag[_sequenceBag.Count - 1];
                    _sequenceBag.RemoveAt(_sequenceBag.Count - 1);

                    if (_sequenceSet.TryGetSequenceAt(drawnIndex, out sequence))
                    {
                        _lastDrawnSequenceIndex = drawnIndex;
                        Debug.Log($"[PatternManager] ShuffleBag drew sequence {drawnIndex} from '{_sequenceSet.name}' ({_sequenceBag.Count} left in bag).");
                        return true;
                    }
                }

                RefillShuffleBag();
            }

            return false;
        }

        private void RefillShuffleBag()
        {
            _sequenceBag.Clear();

            // Length filter first (arcade progression sets a per-level range)
            bool filterActive = _minSequenceLength > 0 && _maxSequenceLength >= _minSequenceLength;
            if (filterActive)
            {
                for (int i = 0; i < _sequenceSet.sequences.Count; i++)
                {
                    PatternSequenceEntry entry = _sequenceSet.sequences[i];
                    int length = entry?.tileIndices != null ? entry.tileIndices.Count : 0;
                    if (length >= _minSequenceLength && length <= _maxSequenceLength)
                    {
                        _sequenceBag.Add(i);
                    }
                }

                if (_sequenceBag.Count == 0)
                {
                    Debug.LogWarning($"[PatternManager] No sequences in '{_sequenceSet.name}' match length range " +
                                     $"{_minSequenceLength}-{_maxSequenceLength} - falling back to the full pack.");
                }
            }

            // No filter (or filter matched nothing): use the full pack
            if (_sequenceBag.Count == 0)
            {
                for (int i = 0; i < _sequenceSet.sequences.Count; i++)
                {
                    _sequenceBag.Add(i);
                }
            }

            // Fisher-Yates shuffle
            for (int i = _sequenceBag.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                int temp = _sequenceBag[i];
                _sequenceBag[i] = _sequenceBag[j];
                _sequenceBag[j] = temp;
            }

            // Draws pop from the end of the list - make sure the first draw of the new
            // bag doesn't repeat the last sequence the player just played
            int lastSlot = _sequenceBag.Count - 1;
            if (_sequenceBag.Count > 1 && _sequenceBag[lastSlot] == _lastDrawnSequenceIndex)
            {
                int temp = _sequenceBag[0];
                _sequenceBag[0] = _sequenceBag[lastSlot];
                _sequenceBag[lastSlot] = temp;
            }

            Debug.Log($"[PatternManager] ShuffleBag refilled with {_sequenceBag.Count} sequences.");
        }

        /// <summary>
        /// Preserves the current pattern for replay (used by RevealPowerUp).
        /// Can be called externally to ensure pattern is preserved even if it gets cleared.
        /// </summary>
        public void PreservePatternForReplay()
        {
            if (_pattern.Count > 0)
            {
                _preservedPatternForReplay = new List<int>(_pattern);
                // CRITICAL: Also preserve the current round number
                _preservedRoundForReplay = _currentRound;
                Debug.Log($"[PatternManager] Pattern preserved for replay (external call): [{string.Join(",", _preservedPatternForReplay)}], round: {_currentRound}");
                
            }
            else if (_preservedPatternForReplay.Count > 0)
            {
                Debug.Log($"[PatternManager] Current pattern is empty, but preserved pattern exists: [{string.Join(",", _preservedPatternForReplay)}]");
            }
            else
            {
                Debug.LogWarning("[PatternManager] Cannot preserve pattern - both current and preserved patterns are empty!");
            }
        }
        
        /// <summary>
        /// Gets the preserved pattern for replay (used by RevealPowerUp to keep tiles lit).
        /// </summary>
        public List<int> GetPreservedPatternForReplay()
        {
            return new List<int>(_preservedPatternForReplay);
        }

        /// <summary>
        /// Resets the pattern and starts over.
        /// Stops all pending coroutines to prevent phantom rounds.
        /// Does NOT reset _isFirstRound - that's only for run initialization.
        /// </summary>
        public void ResetPattern()
        {
            // BUGFIX: Stop all coroutines to prevent phantom rounds during restart
            StopAllCoroutines();
            Debug.Log("[PatternManager] Stopped all coroutines during ResetPattern");

            _pattern.Clear();
            _allTiles.Clear();
            _currentInputIndex = 0;
            Debug.Log("[PatternManager] Reset currentStep to 0 (reason: pattern reset)");
            _currentRound = 1;
            
            // Reset shape generation state
            _currentShape = null;
            _currentShapeTileIndex = 0;
            
            // DO NOT reset _isFirstRound here - it's only for the very first round of a run
            // Resetting it during level transitions causes initialPatternLength=2 to trigger at wrong times
            
            // During a level-up transition the board is reset mid-flow and the deferred
            // round request must survive (it's what starts play on the new board when the
            // hold releases). On real resets (quit to menu, run end) there is no hold,
            // so stale deferred rounds are cleared as before.
            if (!_transitionHold)
            {
                _pendingRoundStartAfterHold = false;
            }
            SetState(RoundState.Idle, "pattern reset");

            if (_sequencePlayer != null)
            {
                _sequencePlayer.StopPlayback();
                _sequencePlayer.SetTiles(_allTiles);
            }

            if (_inputManager != null)
            {
                Debug.Log($"[PatternManager] Disabling input - Reset() called. Cleaning up state.");
                _inputManager.SetInputEnabled(false);
            }
            
            Debug.Log("[PatternManager] Pattern and tile list reset.");
        }
    }
}
