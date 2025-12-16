using System.Collections;
using System.Collections.Generic;
using NeonRecall.Game.Config;
using NeonRecall.Game.Input;
using NeonRecall.Game.Run;
using NeonRecall.Game.Tiles;
using NeonRecall.Game.Visuals;
using NeonRecall.Scoring;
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
        [SerializeField] private int _initialPatternLength = 3;
        [SerializeField] private int _patternLengthIncrement = 1;

        private List<int> _pattern = new List<int>();
        private List<TileController> _allTiles = new List<TileController>();
        private int _currentInputIndex = 0;
        private int _lastResetFrame = -1; // Track when we last reset _currentInputIndex
        
        // Property wrapper to log ALL modifications to _currentInputIndex
        private int CurrentInputIndex
        {
            get => _currentInputIndex;
            set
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
        
        // Expose SequencePlayer and tile list for external use (e.g., InputManager highlight)
        public SequencePlayer SequencePlayer => _sequencePlayer;
        public List<TileController> Tiles => _allTiles;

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

        private void Awake()
        {
            if (_sequencePlayer == null)
                _sequencePlayer = FindObjectOfType<SequencePlayer>();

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
        }

        /// <summary>
        /// Initializes PatternManager with configuration from RunController.
        /// </summary>
        public void Initialize(RunController runController)
        {
            _runController = runController;

            if (_runController != null && _runController.ActiveProfile != null)
            {
                var profile = _runController.ActiveProfile;
                _initialPatternLength = profile.initialPatternLength;
                _patternLengthIncrement = profile.patternLengthIncrement;

                // Override with LevelConfig if in Guided mode
                if (_runController.CurrentLevel != null)
                {
                    _initialPatternLength = _runController.CurrentLevel.initialPatternLength;
                    _patternLengthIncrement = _runController.CurrentLevel.patternLengthIncrement; // LevelConfig takes precedence
                }

                Debug.Log($"[PatternManager] Initialized - InitialLength: {_initialPatternLength}, Increment: {_patternLengthIncrement}");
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
            // CRITICAL: Reset currentStep to 0 when starting new round
            _currentInputIndex = 0;
            _tapHandledForCurrentStep = false; // Reset per-step lock for new round
            _inputPhaseStarted = false; // Reset input phase flag
            Debug.Log($"[PatternManager] StartNewRound: resetting currentStep=0, _inputPhaseStarted=false");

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
                    Debug.LogWarning("[PatternManager] No tiles registered! Cannot generate pattern.");
                    return;
                }

                // Generate random tile index and add to pattern
                // CRITICAL: Use .Add() to append, NEVER .Insert(0, ...) which would reverse order
                int randomTileIndex = Random.Range(0, _allTiles.Count);
                int tileIndex = _allTiles[randomTileIndex].TileIndex;
                _pattern.Add(tileIndex);
                
                // Increment depth in RunController (only when adding new tile)
                if (_runController != null)
                {
                    _runController.IncrementDepth();
                }
                
                string newPatternStr = string.Join(",", _pattern);
                Debug.Log($"[PatternManager] Pattern creation: Added tile {tileIndex} to pattern. pattern=[{newPatternStr}], patternLength={_pattern.Count}, Depth: {_runController?.CurrentDepth ?? 0}");
                Debug.Log($"[PatternManager] Starting new round {_currentRound}. Pattern length: {_pattern.Count}, pattern=[{newPatternStr}], currentStep={_currentInputIndex}");
            }
            else
            {
                // If already in a round, just continue with existing pattern
                Debug.Log($"[PatternManager] Continuing round {_currentRound}. Pattern length: {_pattern.Count}, currentStep={_currentInputIndex}");
            }

            // Start pattern playback
            StartPatternPlayback();
        }

        /// <summary>
        /// Starts playing back the current pattern.
        /// Can be called to replay the pattern (e.g., by RewindPowerUp).
        /// </summary>
        public void StartPatternPlayback()
        {
            if (_pattern.Count == 0)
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
            
            SetState(RoundState.PlayingPattern, "starting pattern playback");

            if (_inputManager != null)
            {
                Debug.Log($"[PatternManager] Disabling input - starting pattern playback. Pattern length={_pattern.Count}, state={_state}");
                _inputManager.SetInputEnabled(false);
            }

            if (_sequencePlayer != null)
            {
                // Ensure event subscription is active (defensive check)
                _sequencePlayer.OnPlaybackComplete -= OnPatternPlaybackComplete; // Remove old subscription
                _sequencePlayer.OnPlaybackComplete += OnPatternPlaybackComplete; // Add fresh subscription
                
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
            int expectedFirstTile = _pattern.Count > 0 ? _pattern[0] : -1;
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
                
                // expectedFirstTile is already declared above, reuse it
                Debug.Log($"[PatternManager] ENABLING INPUT - playback complete. currentStep={_currentInputIndex}, expected first tile={expectedFirstTile}, _inputPhaseStarted={_inputPhaseStarted}, pattern=[{string.Join(",", _pattern)}]");
                _inputManager.SetInputEnabled(true);
                Debug.Log($"[InputManager] Input enabled by PatternManager. Ready for player taps. Expected first tile: {expectedFirstTile}");
                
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
        public void HandleTileTapped(int tileIndex)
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
                int expectedTile = _pattern[_currentInputIndex];
                Debug.Log($"[PatternManager] INPUT pattern order = {patternStr}");
                Debug.Log($"[PatternManager] HandleTileTapped EVALUATING: tile={tileIndex}, step={_currentInputIndex}/{_pattern.Count}, expected={expectedTile}, pattern=[{patternStr}], state={_state}");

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
            
            SetState(RoundState.RoundComplete, "pattern completed successfully");
            OnRoundComplete?.Invoke(_currentRound);
            
            if (_inputManager != null)
            {
                Debug.Log($"[PatternManager] Disabling input - pattern completed successfully. Round={_currentRound}");
                _inputManager.SetInputEnabled(false);
            }

            // Update RunController: Increment streak
            if (_runController != null)
            {
                _runController.IncrementStreak();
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

            // Flash failure feedback
            if (_visualsController != null)
            {
                yield return _visualsController.FlashFailure(wrongTile);
            }

            // Check for SecondChancePowerUp before failing
            bool mistakeForgiven = false;
            if (_powerUpManager != null)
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
            // CRITICAL: Reset currentStep to 0 before advancing to next round
            _currentInputIndex = 0;
            Debug.Log($"[PatternManager] AdvanceToNextRound: resetting currentStep=0 before starting new round");
            
            yield return new WaitForSeconds(1.0f);
            StartNewRound();
        }

        /// <summary>
        /// Resets the pattern and starts over.
        /// </summary>
        public void ResetPattern()
        {
            _pattern.Clear();
            _allTiles.Clear(); // Clear tile references when resetting (tiles may have been destroyed)
            _currentInputIndex = 0;
            Debug.Log("[PatternManager] Reset currentStep to 0 (reason: pattern reset)");
            _currentRound = 1;
            SetState(RoundState.Idle, "pattern reset");

            if (_sequencePlayer != null)
            {
                _sequencePlayer.StopPlayback();
                _sequencePlayer.SetTiles(_allTiles); // Update SequencePlayer with empty list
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
