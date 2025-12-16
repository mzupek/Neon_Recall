using NeonRecall.Game.Audio;
using NeonRecall.Game.Board;
using NeonRecall.Game.Config;
using NeonRecall.Game.Run;
using NeonRecall.Game.Pattern;
using NeonRecall.Game.Visuals;
using NeonRecall.Game.Input;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Orchestrates game mode selection, run initialization, and mode-specific rules.
    /// Coordinates between Guided Level Progression and Endless Arcade modes.
    /// </summary>
    public class GameModeController : MonoBehaviour
    {
        [Header("System References")]
        [SerializeField] private BoardSpawner _boardSpawner;
        [SerializeField] private PatternManager _patternManager;
        [SerializeField] private BoardVisualsController _visualsController;
        [SerializeField] private RunController _runControllerPrefab;
        [SerializeField] private GuidedLevelMode _guidedLevelMode;
        [SerializeField] private EndlessArcadeMode _endlessArcadeMode;
        [SerializeField] private UI.HUDController _hudController;
        [SerializeField] private Scoring.ScoringSystem _scoringSystem;
        [SerializeField] private InputManager _inputManager;

        [Header("Default Configs")]
        [SerializeField] private DifficultyProfile[] _difficultyProfiles; // Easy, Normal, Hard
        [SerializeField] private LevelConfig[] _levelConfigs; // For Guided mode

        private RunController _currentRun = null;
        private GameMode _currentMode = GameMode.EndlessArcade;

        public GameMode CurrentMode => _currentMode;
        public RunController CurrentRun => _currentRun;

        private void Awake()
        {
            if (_boardSpawner == null)
                _boardSpawner = FindObjectOfType<BoardSpawner>();

            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();

            if (_visualsController == null)
                _visualsController = FindObjectOfType<BoardVisualsController>();

            if (_guidedLevelMode == null)
                _guidedLevelMode = FindObjectOfType<GuidedLevelMode>();

            if (_endlessArcadeMode == null)
                _endlessArcadeMode = FindObjectOfType<EndlessArcadeMode>();

            if (_hudController == null)
                _hudController = FindObjectOfType<UI.HUDController>();

            if (_scoringSystem == null)
                _scoringSystem = FindObjectOfType<Scoring.ScoringSystem>();

            if (_inputManager == null)
                _inputManager = FindObjectOfType<InputManager>();

            // Initialize mode classes
            if (_guidedLevelMode != null && _levelConfigs != null)
            {
                _guidedLevelMode.Initialize(_levelConfigs);
            }

            if (_endlessArcadeMode != null && _difficultyProfiles != null && _difficultyProfiles.Length >= 3)
            {
                _endlessArcadeMode.Initialize(
                    _difficultyProfiles[0], // Easy
                    _difficultyProfiles[1], // Normal
                    _difficultyProfiles[2]  // Hard
                );
            }

            // Subscribe to run status changes to detect when run fails or completes
            EventBus.OnRunStatusChanged += OnRunStatusChanged;
            Debug.Log("[GameModeController] Subscribed to OnRunStatusChanged event.");
        }

        private void OnDestroy()
        {
            // Unsubscribe from events
            EventBus.OnRunStatusChanged -= OnRunStatusChanged;
        }

        /// <summary>
        /// Called when run status changes. Ends the run if it failed or completed.
        /// </summary>
        private void OnRunStatusChanged(RunStatus status)
        {
            Debug.Log($"[GameModeController] OnRunStatusChanged called with status: {status}, _currentRun: {(_currentRun != null ? "exists" : "null")}");
            
            if (_currentRun == null)
            {
                Debug.LogWarning("[GameModeController] OnRunStatusChanged called but _currentRun is null!");
                return;
            }

            // Only end the run if it's the current run that changed status
            if (status == RunStatus.Failed || status == RunStatus.Completed)
            {
                Debug.Log($"[GameModeController] Run status changed to {status}. Ending run...");
                EndRun();
            }
        }

        /// <summary>
        /// Starts a new run in Endless Arcade mode with the specified difficulty.
        /// </summary>
        public void StartEndlessArcadeRun(DifficultyProfile difficultyProfile)
        {
            if (difficultyProfile == null)
            {
                Debug.LogError("[GameModeController] Cannot start Endless Arcade run - difficulty profile is null!");
                return;
            }

            Debug.Log($"[GameModeController] Starting Endless Arcade run with difficulty: {difficultyProfile.name}");

            // Hide start button(s) immediately
            HideStartButtons();

            _currentMode = GameMode.EndlessArcade;
            StartRun(difficultyProfile, null);

            // Initialize EndlessArcadeMode
            if (_endlessArcadeMode != null && _currentRun != null)
            {
                _endlessArcadeMode.StartRun(_currentRun, difficultyProfile);
            }
        }

        /// <summary>
        /// Starts a new run in Guided Level Progression mode with the specified level.
        /// </summary>
        public void StartGuidedLevelRun(LevelConfig levelConfig)
        {
            if (levelConfig == null)
            {
                Debug.LogError("[GameModeController] Cannot start Guided Level run - level config is null!");
                return;
            }

            Debug.Log($"[GameModeController] Starting Guided Level run: {levelConfig.levelName}");

            // Hide start button(s) immediately
            HideStartButtons();

            _currentMode = GameMode.GuidedLevelProgression;
            
            // Create a temporary DifficultyProfile from LevelConfig for consistency
            DifficultyProfile tempProfile = CreateProfileFromLevelConfig(levelConfig);
            
            StartRun(tempProfile, levelConfig);

            // Initialize GuidedLevelMode
            if (_guidedLevelMode != null && _currentRun != null)
            {
                _guidedLevelMode.StartLevel(_currentRun);
            }
        }

        /// <summary>
        /// Creates a temporary DifficultyProfile from LevelConfig for internal use.
        /// </summary>
        private DifficultyProfile CreateProfileFromLevelConfig(LevelConfig levelConfig)
        {
            DifficultyProfile profile = ScriptableObject.CreateInstance<DifficultyProfile>();
            profile.gridSize = levelConfig.gridSize;
            profile.initialPatternLength = levelConfig.initialPatternLength;
            profile.patternLengthIncrement = levelConfig.patternLengthIncrement; // LevelConfig takes precedence
            profile.playbackSpeedBase = levelConfig.playbackSpeed;
            // Path visualizer: if forceRecallTrace is true, show at pattern length 1, otherwise use default threshold
            profile.recallTraceMinPatternLength = levelConfig.forceRecallTrace ? 1 : 5; // Default to 5 if not forced
            profile.hudIntensity = 1.0f;
            profile.mistakeTolerance = 0; // Guided mode: no mistakes allowed
            profile.scoreMultiplier = 1.0f;
            return profile;
        }

        /// <summary>
        /// Core run initialization flow.
        /// </summary>
        private void StartRun(DifficultyProfile profile, LevelConfig levelConfig)
        {
            // CRITICAL: Stop ALL audio before starting new run (prevent premature pulse audio)
            StopAllPatternAudio();
            
            // Ensure highlight is hidden before starting new run
            if (_patternManager != null && _patternManager.SequencePlayer != null)
            {
                _patternManager.SequencePlayer.StopPlayback();
            }
            
            // Clean up any existing run
            if (_currentRun != null)
            {
                Destroy(_currentRun.gameObject);
            }

            // Create RunController instance
            GameObject runObj = new GameObject("RunController");
            runObj.transform.SetParent(transform);
            _currentRun = runObj.AddComponent<RunController>();

            // Initialize run controller
            _currentRun.Initialize(_currentMode, profile, levelConfig);
            _currentRun.SetStatus(RunStatus.Initializing);

            // Lock difficulty profile (publish event)
            EventBus.PublishDifficultyProfileLocked(profile);

            // Clear existing board if any
            if (_boardSpawner != null && _boardSpawner.HasSpawned)
            {
                _boardSpawner.ClearBoard();
            }

            // Spawn board with grid size from profile
            if (_boardSpawner != null)
            {
                // Subscribe to board spawn event to start first round
                _boardSpawner.OnBoardSpawned += OnBoardSpawned;
                _boardSpawner.SpawnBoard(profile.gridSize);
            }

            // Initialize systems with profile configuration
            InitializeSystems(profile, levelConfig);

            // Initialize PatternManager with RunController and reset state
            if (_patternManager != null)
            {
                // Reset PatternManager state first
                _patternManager.ResetPattern();
                
                // Then initialize with new run controller
                _patternManager.Initialize(_currentRun);
            }

            // Initialize HUDController with RunController and profile
            // This will reset the HUD display to show the new run's initial values (0 score, 0 streak, initial depth)
            if (_hudController != null)
            {
                _hudController.Initialize(_currentRun, profile);
                Debug.Log("[GameModeController] HUDController initialized with new run (scores reset).");
            }

            // Initialize ScoringSystem with RunController reference and reset score
            if (_scoringSystem != null)
            {
                // Reset score first (clears old score data)
                _scoringSystem.ResetScore();
                // Then set the new RunController reference
                _scoringSystem.SetRunController(_currentRun);
                // Reset again to ensure the new RunController's score is also reset
                _scoringSystem.ResetScore();
                Debug.Log("[GameModeController] ScoringSystem reset and initialized with new RunController.");
            }

            // Initialize audio system
            InitializeAudio(profile);

            // Set run status to Active
            _currentRun.SetStatus(RunStatus.Active);
            _currentRun.SetPhase(RunPhase.Playback);

            // Publish run started event
            EventBus.PublishRunStarted(_currentRun);

            Debug.Log("[GameModeController] Run initialization complete.");
        }

        /// <summary>
        /// Initializes audio system: stops any existing music (including menu music) and sets pitch based on difficulty.
        /// Background music will start during countdown (if countdown is enabled) to prevent overlap with first pulse.
        /// </summary>
        private void InitializeAudio(DifficultyProfile profile)
        {
            // Stop any existing background music first (including menu music from previous menu state)
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.StopBackgroundMusic();
                
                // Set music pitch based on difficulty (but don't start music yet - countdown will handle it)
                // The countdown will start gameplay music (backbeat.mp3)
                AudioManager.Instance.SetMusicPitchByDifficulty(profile);
                Debug.Log($"[GameModeController] Audio initialized - Stopped existing music (including menu music), pitch set to {profile.musicPitchMultiplier:F2}x (gameplay music will start during countdown)");
            }
            else
            {
                Debug.LogWarning("[GameModeController] AudioManager.Instance is null! Audio will not play.");
            }

            // PatternAudioController will be initialized automatically when SequencePlayer uses it
            // (auto-finds in Awake() or can be assigned in Inspector)
        }

        /// <summary>
        /// Called when board spawning is complete. Shows countdown, then starts the first round.
        /// </summary>
        private void OnBoardSpawned()
        {
            // Unsubscribe from event
            if (_boardSpawner != null)
            {
                _boardSpawner.OnBoardSpawned -= OnBoardSpawned;
            }

            // Start countdown, then start the first round after countdown completes
            StartCountdownThenRound();
        }

        /// <summary>
        /// Starts countdown sequence, then begins the first round after countdown completes.
        /// </summary>
        private void StartCountdownThenRound()
        {
            // Try to find CountdownController
            var countdownController = FindObjectOfType<UI.CountdownController>();
            
            if (countdownController != null)
            {
                // Start countdown, then start round when it completes
                countdownController.StartCountdown(() =>
                {
                    if (_patternManager != null)
                    {
                        _patternManager.StartNewRound();
                        Debug.Log("[GameModeController] First round started after countdown.");
                    }
                });
                Debug.Log("[GameModeController] Countdown started. Pattern will begin after countdown.");
            }
            else
            {
                // No countdown controller found - start round immediately
                Debug.LogWarning("[GameModeController] CountdownController not found. Starting round immediately (no countdown).");
                if (_patternManager != null)
                {
                    _patternManager.StartNewRound();
                    Debug.Log("[GameModeController] First round started immediately (no countdown).");
                }
            }
        }

        /// <summary>
        /// Initializes all game systems with the locked profile configuration.
        /// </summary>
        private void InitializeSystems(DifficultyProfile profile, LevelConfig levelConfig)
        {
            // Initialize PatternManager
            if (_patternManager != null)
            {
                // PatternManager will use profile/level config values
                Debug.Log($"[GameModeController] PatternManager initialized with pattern config.");
            }

            // Initialize Path Visualizer settings
            // Path visualizer is always enabled, but only shows when pattern length >= threshold
            if (_visualsController != null)
            {
                // Always enable path visualizer (it will only show when pattern length >= threshold)
                _visualsController.SetPathVisualizerEnabled(true);
                
                // Update PathTimingConfig threshold based on difficulty
                // Easy = 4, Normal = 5, Hard = 6
                var timingConfig = _visualsController.GetPathTimingConfig();
                if (timingConfig != null)
                {
                    timingConfig.minPatternLengthForPath = profile.recallTraceMinPatternLength;
                }

                Debug.Log($"[GameModeController] Path Visualizer enabled with threshold: pattern length >= {profile.recallTraceMinPatternLength} (Easy=4, Normal=5, Hard=6)");
            }
        }

        /// <summary>
        /// Pauses the current run.
        /// </summary>
        public void PauseRun()
        {
            if (_currentRun != null && _currentRun.Status == RunStatus.Active)
            {
                _currentRun.SetStatus(RunStatus.Paused);
            }
        }

        /// <summary>
        /// Resumes the current run.
        /// </summary>
        public void ResumeRun()
        {
            if (_currentRun != null && _currentRun.Status == RunStatus.Paused)
            {
                _currentRun.SetStatus(RunStatus.Active);
            }
        }

        /// <summary>
        /// Ends the current run (cleanup).
        /// </summary>
        public void EndRun()
        {
            // Stop background music when run ends
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.StopBackgroundMusic();
                Debug.Log("[GameModeController] Stopped background music on run end.");
            }

            // Also stop any old MusicManager audio (if it exists)
            var oldMusicManager = FindObjectOfType<NeonRecall.Audio.MusicManager>();
            if (oldMusicManager != null)
            {
                oldMusicManager.StopMusic();
                Debug.Log("[GameModeController] Stopped old MusicManager audio on run end.");
            }

            if (_currentRun != null)
            {
                // IMPORTANT: Check status BEFORE changing it, so we can publish the correct event
                RunStatus finalStatus = _currentRun.Status;
                
                // Set status to NotStarted before destroying to trigger HUD hiding
                _currentRun.SetStatus(RunStatus.NotStarted);
                
                // Publish events based on the status BEFORE we changed it
                if (finalStatus == RunStatus.Completed)
                {
                    EventBus.PublishRunCompleted(_currentRun);
                    Debug.Log("[GameModeController] Published OnRunCompleted event.");
                }
                else if (finalStatus == RunStatus.Failed)
                {
                    EventBus.PublishRunFailed(_currentRun);
                    Debug.Log("[GameModeController] Published OnRunFailed event.");
                }

                Destroy(_currentRun.gameObject);
                _currentRun = null;
            }

            // Reset all game systems
            ResetGameSystems();

            // Clear board
            if (_boardSpawner != null)
            {
                _boardSpawner.ClearBoard();
            }

            // Reset mode
            _currentMode = GameMode.EndlessArcade;
        }

        /// <summary>
        /// Stops all pattern pulse audio (PatternAudioController and TileAudio) to prevent loud sounds before countdown.
        /// </summary>
        private void StopAllPatternAudio()
        {
            // Stop PatternAudioController
            var patternAudio = FindObjectOfType<NeonRecall.Game.Audio.PatternAudioController>();
            if (patternAudio != null)
            {
                // Stop any active coroutines
                patternAudio.StopAllCoroutines();
                
                // Stop AudioSource if playing
                var audioSource = patternAudio.GetComponent<AudioSource>();
                if (audioSource != null && audioSource.isPlaying)
                {
                    audioSource.Stop();
                    Debug.Log("[GameModeController] Stopped PatternAudioController audio before starting new run.");
                }
            }
            
            // Stop all TileAudio sources (prevent pulse audio from playing prematurely)
            var allTileAudios = FindObjectsOfType<NeonRecall.Game.Tiles.TileAudio>();
            foreach (var tileAudio in allTileAudios)
            {
                if (tileAudio != null)
                {
                    tileAudio.StopNote();
                    var tileAudioSource = tileAudio.GetComponent<AudioSource>();
                    if (tileAudioSource != null && tileAudioSource.isPlaying)
                    {
                        tileAudioSource.Stop();
                    }
                }
            }
            if (allTileAudios.Length > 0)
            {
                Debug.Log($"[GameModeController] Stopped {allTileAudios.Length} TileAudio sources before starting new run.");
            }
        }

        /// <summary>
        /// Resets all game systems to a clean state for a new run.
        /// </summary>
        private void ResetGameSystems()
        {
            // Reset PatternManager
            if (_patternManager != null)
            {
                // Stop any active coroutines/playback
                _patternManager.StopAllCoroutines();
                
                // Reset PatternManager state (clears pattern, resets round, disables input)
                // This also stops SequencePlayer playback and hides the highlight
                _patternManager.ResetPattern();
                
                Debug.Log("[GameModeController] PatternManager reset.");
            }
            
            // Ensure highlight is hidden (safety check)
            var sequencePlayer = FindObjectOfType<Pattern.SequencePlayer>();
            if (sequencePlayer != null)
            {
                sequencePlayer.StopPlayback(); // This hides the highlight
            }

            // Reset InputManager
            if (_inputManager != null)
            {
                _inputManager.SetInputEnabled(false); // Disable input when returning to menu
                Debug.Log("[GameModeController] InputManager disabled.");
            }

            // Reset BoardVisualsController
            if (_visualsController != null)
            {
                _visualsController.RestoreAllTilesInstant();
                Debug.Log("[GameModeController] BoardVisualsController reset.");
            }

            // Reset ScoringSystem
            if (_scoringSystem != null)
            {
                _scoringSystem.ResetScore();
                Debug.Log("[GameModeController] ScoringSystem reset.");
            }
        }

        /// <summary>
        /// Hides all start buttons in the scene by searching for common button names.
        /// Also hides the game logo if present.
        /// </summary>
        private void HideStartButtons()
        {
            Button[] allButtons = FindObjectsOfType<Button>(true); // Include inactive buttons
            foreach (Button btn in allButtons)
            {
                string btnName = btn.name.ToLower();
                if (btnName.Contains("start") || 
                    btnName.Contains("easy") || 
                    btnName.Contains("normal") ||
                    btnName.Contains("hard") ||
                    btnName.Contains("play") ||
                    (btnName.Contains("button") && btn.gameObject.activeSelf))
                {
                    // Don't hide the quit button
                    if (btnName.Contains("quit") || btnName.Contains("exit"))
                    {
                        continue;
                    }
                    
                    btn.gameObject.SetActive(false);
                    Debug.Log($"[GameModeController] Hidden start button: {btn.name}");
                }
            }

            // Hide game logo if present
            HideGameLogo();
        }

        /// <summary>
        /// Hides the game logo by searching for common logo names.
        /// </summary>
        private void HideGameLogo()
        {
            UnityEngine.UI.Image[] allImages = FindObjectsOfType<UnityEngine.UI.Image>(true);
            foreach (UnityEngine.UI.Image img in allImages)
            {
                string imgName = img.name.ToLower();
                if (imgName.Contains("logo") || imgName.Contains("gametitle"))
                {
                    // Hide the logo GameObject (or its parent Canvas if it's in one)
                    Transform logoParent = img.transform.parent;
                    while (logoParent != null)
                    {
                        Canvas canvas = logoParent.GetComponent<Canvas>();
                        if (canvas != null)
                        {
                            canvas.gameObject.SetActive(false);
                            Debug.Log($"[GameModeController] Hidden logo canvas: {canvas.name}");
                            break;
                        }
                        logoParent = logoParent.parent;
                    }
                    
                    // Also hide the logo GameObject itself
                    img.gameObject.SetActive(false);
                    Debug.Log($"[GameModeController] Hidden logo: {img.name}");
                }
            }
        }

        /// <summary>
        /// Shows all difficulty selection buttons in the scene.
        /// Called when returning to the main menu (e.g., after quitting).
        /// Also shows the game logo if present and starts menu music.
        /// </summary>
        public void ShowDifficultyButtons()
        {
            Button[] allButtons = FindObjectsOfType<Button>(true); // Include inactive buttons
            foreach (Button btn in allButtons)
            {
                string btnName = btn.name.ToLower();
                if (btnName.Contains("start") || 
                    btnName.Contains("easy") || 
                    btnName.Contains("normal") ||
                    btnName.Contains("hard") ||
                    btnName.Contains("play"))
                {
                    // Show the button (and its parent Canvas if it's in one)
                    btn.gameObject.SetActive(true);
                    
                    // Also activate parent Canvas if button is in one
                    Transform parent = btn.transform.parent;
                    while (parent != null)
                    {
                        Canvas canvas = parent.GetComponent<Canvas>();
                        if (canvas != null)
                        {
                            canvas.gameObject.SetActive(true);
                            break;
                        }
                        parent = parent.parent;
                    }
                    
                    Debug.Log($"[GameModeController] Shown difficulty button: {btn.name}");
                }
            }

            // Show game logo if present
            ShowGameLogo();
            
            // Start menu music when returning to menu
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayMenuMusic();
                Debug.Log("[GameModeController] Started menu music.");
            }
        }

        /// <summary>
        /// Shows the game logo by searching for common logo names.
        /// </summary>
        private void ShowGameLogo()
        {
            UnityEngine.UI.Image[] allImages = FindObjectsOfType<UnityEngine.UI.Image>(true);
            foreach (UnityEngine.UI.Image img in allImages)
            {
                string imgName = img.name.ToLower();
                if (imgName.Contains("logo") || imgName.Contains("gametitle"))
                {
                    // Show the logo GameObject (and its parent Canvas if it's in one)
                    img.gameObject.SetActive(true);
                    
                    // Also activate parent Canvas if logo is in one
                    Transform logoParent = img.transform.parent;
                    while (logoParent != null)
                    {
                        Canvas canvas = logoParent.GetComponent<Canvas>();
                        if (canvas != null)
                        {
                            canvas.gameObject.SetActive(true);
                            Debug.Log($"[GameModeController] Shown logo canvas: {canvas.name}");
                            break;
                        }
                        logoParent = logoParent.parent;
                    }
                    
                    Debug.Log($"[GameModeController] Shown logo: {img.name}");
                }
            }
        }
    }
}

