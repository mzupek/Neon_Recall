using System.Collections;
using NeonRecall.Core;
using NeonRecall.Game.Audio;
using NeonRecall.Game.Board;
using NeonRecall.Game.Config;
using NeonRecall.Game.Run;
using NeonRecall.Game.Pattern;
using NeonRecall.Game.Visuals;
using NeonRecall.Game.Input;
using NeonRecall.Progression;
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
        [SerializeField] private GameplayFeatureFlags _featureFlags;

        [Header("Default Configs")]
        [SerializeField] private DifficultyProfile[] _difficultyProfiles; // Easy, Normal, Hard
        [SerializeField] private LevelConfig[] _levelConfigs; // For Guided mode

        private RunController _currentRun = null;
        private GameMode _currentMode = GameMode.EndlessArcade;
        private int _lastStartRunFrame = -1;

        // Exact objects hidden when a run starts, so returning to the menu restores
        // precisely what was visible (name-based matching alone misses mode/menu buttons).
        private readonly System.Collections.Generic.List<GameObject> _hiddenMenuButtons = new System.Collections.Generic.List<GameObject>();
        private readonly System.Collections.Generic.List<GameObject> _hiddenLogoObjects = new System.Collections.Generic.List<GameObject>();

        public GameMode CurrentMode => _currentMode;
        public RunController CurrentRun => _currentRun;
        
        /// <summary>
        /// Gets the current difficulty profile from the active run.
        /// </summary>
        public DifficultyProfile GetCurrentDifficultyProfile()
        {
            if (_currentRun != null && _currentRun.ActiveProfile != null)
            {
                return _currentRun.ActiveProfile;
            }
            return null;
        }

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
        /// Starts the Arcade campaign with the single baked difficulty profile
        /// (difficulty buttons are gone - ramping is baked into the progression).
        /// </summary>
        public void StartArcadeRun()
        {
            StartEndlessArcadeRun(GetBakedProfile());
        }

        /// <summary>
        /// Starts an unlocked-ENDLESS run: same continuous ramp, but beginning just
        /// past the campaign cap (for players who already beat the campaign).
        /// </summary>
        public void StartArcadeEndlessRun()
        {
            int startLevel = 1;
            if (_endlessArcadeMode != null && _endlessArcadeMode.CampaignLevels > 0)
            {
                startLevel = _endlessArcadeMode.CampaignLevels + 1;
            }
            StartEndlessArcadeRun(GetBakedProfile(), startLevel);
        }

        /// <summary>
        /// The level a CONTINUE run starts at: past the cap once the campaign is
        /// beaten, otherwise the start of the furthest world reached. Returns 1
        /// (same as a new game) when there is no meaningful progress to resume.
        /// </summary>
        public int GetContinueStartLevel()
        {
            var progression = FindObjectOfType<NeonRecall.Progression.ProgressionManager>();
            if (progression == null || _endlessArcadeMode == null)
            {
                return 1;
            }

            if (progression.CampaignBeaten && _endlessArcadeMode.CampaignLevels > 0)
            {
                return _endlessArcadeMode.CampaignLevels + 1;
            }

            return _endlessArcadeMode.GetWorldStartLevel(progression.HighestLevelReached);
        }

        /// <summary>
        /// CONTINUE: resumes the campaign at the furthest world reached (or into
        /// endless once the campaign is beaten).
        /// </summary>
        public void StartArcadeContinueRun()
        {
            StartEndlessArcadeRun(GetBakedProfile(), GetContinueStartLevel());
        }

        /// <summary>
        /// The single baked profile: prefer EndlessArcadeMode's pick, then Normal
        /// (index 1), then the first assigned profile.
        /// </summary>
        private DifficultyProfile GetBakedProfile()
        {
            if (_endlessArcadeMode != null && _endlessArcadeMode.BakedProfile != null)
            {
                return _endlessArcadeMode.BakedProfile;
            }

            if (_difficultyProfiles != null)
            {
                if (_difficultyProfiles.Length > 1 && _difficultyProfiles[1] != null)
                {
                    return _difficultyProfiles[1];
                }
                foreach (DifficultyProfile profile in _difficultyProfiles)
                {
                    if (profile != null)
                    {
                        return profile;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Starts a new run in Arcade mode. startLevel > 1 starts past the campaign cap.
        /// </summary>
        public void StartEndlessArcadeRun(DifficultyProfile difficultyProfile, int startLevel = 1)
        {
            if (difficultyProfile == null)
            {
                Debug.LogError("[GameModeController] Cannot start Arcade run - difficulty profile is null!");
                return;
            }

            if (IsDuplicateStartThisFrame())
            {
                return;
            }

            Debug.Log($"[GameModeController] Starting Arcade run with baked profile: {difficultyProfile.name}, start level {startLevel}");

            // Hide start button(s) immediately
            HideStartButtons();

            _currentMode = GameMode.EndlessArcade;

            // The progression decides the board for the start level (falls back to the
            // profile's board when unconfigured / level 1 matches the profile anyway)
            BoardDefinition boardOverride = _endlessArcadeMode != null
                ? _endlessArcadeMode.GetBoardForLevel(startLevel)
                : null;

            StartRun(difficultyProfile, null, boardOverride);

            // Initialize EndlessArcadeMode
            if (_endlessArcadeMode != null && _currentRun != null)
            {
                _endlessArcadeMode.StartRun(_currentRun, difficultyProfile, startLevel);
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

            if (IsDuplicateStartThisFrame())
            {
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
            profile.boardDefinition = levelConfig.boardDefinition;
            profile.initialPatternLength = levelConfig.initialPatternLength;
            profile.sequenceSet = levelConfig.sequenceSet;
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
        /// <summary>
        /// Guard against double-invocation in the same frame (e.g. a button wired to the
        /// same handler twice). A duplicate call re-hides the menu after the first call
        /// already recorded it as hidden, wiping the restore list - which left the menu
        /// empty when returning from a run. Checked at the public entry points so the
        /// duplicate is rejected before it can touch any UI state.
        /// </summary>
        private bool IsDuplicateStartThisFrame()
        {
            if (Time.frameCount == _lastStartRunFrame)
            {
                Debug.LogWarning("[GameModeController] Duplicate start request in the same frame - ignored.");
                return true;
            }
            _lastStartRunFrame = Time.frameCount;
            return false;
        }

        private void StartRun(DifficultyProfile profile, LevelConfig levelConfig, BoardDefinition boardOverride = null)
        {
            // Phase 2: Prefer explicit BoardDefinition layout presets; otherwise keep 3x3 fallback.
            BoardDefinition boardDefinition = boardOverride != null
                ? boardOverride
                : (levelConfig != null && levelConfig.boardDefinition != null
                    ? levelConfig.boardDefinition
                    : profile.boardDefinition);
            if (boardDefinition == null)
            {
                profile.gridSize = 3;
            }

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
                // Apply the active world palette to tiles (fallback handled by BoardSpawner)
                var themeManager = FindObjectOfType<Theme.ThemeManager>();
                if (themeManager != null && themeManager.CurrentTheme != null)
                {
                    _boardSpawner.SetTilePalette(
                        themeManager.CurrentTheme.PrimaryColor,
                        themeManager.CurrentTheme.SecondaryColor);
                    Debug.Log($"[GameModeController] Tile palette set from theme '{themeManager.CurrentTheme.WorldName}'.");
                }

                // Subscribe to board spawn event to start first round
                _boardSpawner.OnBoardSpawned += OnBoardSpawned;
                _boardSpawner.SetBoardDefinition(boardDefinition);
                _boardSpawner.SpawnBoard(profile.gridSize);
            }

            // Initialize systems with profile configuration
            InitializeSystems(profile, levelConfig);

            // Initialize PatternManager with RunController and reset state
            if (_patternManager != null)
            {
                // Reset PatternManager state first
                _patternManager.ResetPattern();
                _patternManager.SetFeatureFlags(_featureFlags);
                
                // Then initialize with new run controller
                _patternManager.Initialize(_currentRun);
            }

            var powerUpManager = FindObjectOfType<PowerUps.PowerUpManager>();
            if (powerUpManager != null)
            {
                powerUpManager.SetFeatureFlags(_featureFlags);
            }

            var roundSystem = FindObjectOfType<RoundSystem>();
            if (roundSystem != null)
            {
                roundSystem.SetFeatureFlags(_featureFlags);
            }

            var frequentBonusSystem = FindObjectOfType<Game.Bonuses.FrequentBonusSystem>();
            if (frequentBonusSystem != null)
            {
                frequentBonusSystem.SetFeatureFlags(_featureFlags);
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

            // CRITICAL: Change game state to Playing so power-up notifications can pause the game
            GameStateManager gameStateManager = GameStateManager.Instance;
            if (gameStateManager != null)
            {
                gameStateManager.ChangeState(GameState.Playing);
                Debug.Log("[GameModeController] Game state changed to Playing.");
            }
            else
            {
                Debug.LogWarning("[GameModeController] GameStateManager.Instance is NULL - cannot change state to Playing!");
            }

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
        /// In Endless Arcade, a level intro card (world icon + name, music vibing) plays first.
        /// </summary>
        private void StartCountdownThenRound()
        {
            // Keep the board hidden until its level actually starts (fly-in reveals it)
            var hideHost = FindObjectOfType<BoardTransitionController>();
            var hideSpawner = FindObjectOfType<BoardSpawner>();
            if (hideHost != null && hideHost.isActiveAndEnabled && hideSpawner != null)
            {
                hideHost.SetBoardTransform(hideSpawner.transform);
                hideHost.StartCoroutine(hideHost.HideBoardTiles());
            }

            if (_currentMode == GameMode.EndlessArcade)
            {
                var themeManager = FindObjectOfType<Theme.ThemeManager>();
                var world = themeManager != null ? themeManager.CurrentTheme : null;
                var levelIntro = UI.LevelIntroController.GetOrCreate();

                if (levelIntro != null && world != null)
                {
                    // Make sure the world's music is playing under the intro. SelectTheme
                    // early-returns when the theme is unchanged (e.g. back-to-back runs),
                    // which leaves the music stopped after run-start audio cleanup.
                    if (world.BackgroundMusic != null && AudioManager.Instance != null)
                    {
                        AudioManager.Instance.PlayBackgroundMusicLegacy(world.BackgroundMusic);
                    }

                    // Endless-start runs begin past the campaign cap, not at level 1
                    int startLevel = _endlessArcadeMode != null ? Mathf.Max(1, _endlessArcadeMode.CurrentLevel) : 1;
                    levelIntro.ShowIntro(startLevel, world, BeginCountdownThenRound);
                    Debug.Log($"[GameModeController] Level {startLevel} intro shown for world '{world.WorldName}'.");
                    return;
                }
            }

            BeginCountdownThenRound();
        }

        private void BeginCountdownThenRound()
        {
            // Try to find CountdownController
            var countdownController = FindObjectOfType<UI.CountdownController>();
            
            if (countdownController != null)
            {
                // Countdown → Dialog → Tiles fly in → Round starts
                // IMPORTANT: Call RunInitialFlyInThenRound BEFORE GameModeController becomes inactive
                RunInitialFlyInThenRoundAfterCountdown(countdownController);
            }
            else
            {
                // No countdown controller found - show dialog and fly in immediately
                Debug.LogWarning("[GameModeController] CountdownController not found. Showing dialog and flying in tiles immediately.");
                RunInitialFlyInThenRound();
            }
        }

        /// <summary>
        /// Starts countdown, then runs the full initial sequence (dialog, fly-in) on an active host.
        /// Called BEFORE GameModeController becomes inactive.
        /// </summary>
        private void RunInitialFlyInThenRoundAfterCountdown(UI.CountdownController countdownController)
        {
            var transitionController = FindObjectOfType<BoardTransitionController>();
            var boardSpawner = FindObjectOfType<BoardSpawner>();
            
            if (transitionController != null && boardSpawner != null)
            {
                transitionController.SetBoardTransform(boardSpawner.transform);
                
                // Gather parameters for initial sequence
                bool isWorldStart = _currentMode == GameMode.EndlessArcade;
                int level = 1;
                WorldData world = null;
                bool campaignComplete = false;
                LevelModifierType modifier = LevelModifierType.None;
                
                if (_currentMode == GameMode.EndlessArcade)
                {
                    var endlessMode = _endlessArcadeMode;
                    if (endlessMode != null)
                    {
                        level = endlessMode.CurrentLevel;
                        var themeManager = FindObjectOfType<Theme.ThemeManager>();
                        world = themeManager != null ? themeManager.CurrentTheme : null;
                    }
                }
                
                // Start the full sequence coroutine on the active BoardTransitionController
                // The coroutine will handle: Countdown → Dialog → World title → Fly in → Start round
                transitionController.StartCoroutine(
                    transitionController.RunCountdownThenInitialFlyIn(
                        countdownController,
                        () =>
                        {
                            if (_patternManager != null)
                            {
                                _patternManager.StartNewRound();
                                Debug.Log("[GameModeController] First round started after initial fly-in sequence.");
                            }
                        },
                        isWorldStart,
                        level,
                        world,
                        campaignComplete,
                        modifier
                    )
                );
                Debug.Log("[GameModeController] Countdown and fly-in sequence started on BoardTransitionController.");
            }
            else
            {
                // Fallback: start countdown with simple callback
                Debug.LogWarning("[GameModeController] Missing BoardTransitionController or BoardSpawner");
                countdownController.StartCountdown(() =>
                {
                    if (_patternManager != null)
                    {
                        _patternManager.StartNewRound();
                    }
                });
            }
        }

        /// <summary>
        /// Starts the initial fly-in on an active host. GameModeController's own
        /// GameObject can be inactive during gameplay, so run it on the transition
        /// controller instead, or start the round directly if none is available.
        /// </summary>
        private void RunInitialFlyInThenRound()
        {
            var transitionController = FindObjectOfType<BoardTransitionController>();
            var boardSpawner = FindObjectOfType<BoardSpawner>();
            
            if (transitionController != null && boardSpawner != null)
            {
                transitionController.SetBoardTransform(boardSpawner.transform);
                
                // Gather parameters for initial sequence
                bool isWorldStart = _currentMode == GameMode.EndlessArcade;
                int level = 1;
                WorldData world = null;
                bool campaignComplete = false;
                LevelModifierType modifier = LevelModifierType.None;
                
                if (_currentMode == GameMode.EndlessArcade)
                {
                    var endlessMode = _endlessArcadeMode;
                    if (endlessMode != null)
                    {
                        level = endlessMode.CurrentLevel;
                        var themeManager = FindObjectOfType<Theme.ThemeManager>();
                        world = themeManager != null ? themeManager.CurrentTheme : null;
                    }
                }
                
                // Run full sequence on active host: Dialog → World title → Fly in → Start round
                transitionController.StartCoroutine(
                    transitionController.RunInitialFlyInThenRound(
                        () =>
                        {
                            if (_patternManager != null)
                            {
                                _patternManager.StartNewRound();
                                Debug.Log("[GameModeController] First round started after initial fly-in sequence.");
                            }
                        },
                        isWorldStart,
                        level,
                        world,
                        campaignComplete,
                        modifier
                    )
                );
            }
            else if (_patternManager != null)
            {
                // Fallback: start immediately
                Debug.LogWarning("[GameModeController] Missing BoardTransitionController or BoardSpawner");
                _patternManager.StartNewRound();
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
                bool pathVisualizerEnabled = _featureFlags == null || _featureFlags.pathVisualizerEnabled;
                _visualsController.SetPathVisualizerEnabled(pathVisualizerEnabled);
                
                // Update PathTimingConfig threshold based on difficulty
                // Easy = 4, Normal = 5, Hard = 6
                var timingConfig = _visualsController.GetPathTimingConfig();
                if (timingConfig != null)
                {
                    timingConfig.minPatternLengthForPath = profile.recallTraceMinPatternLength;
                }

                Debug.Log($"[GameModeController] Path Visualizer {(pathVisualizerEnabled ? "enabled" : "disabled")} with threshold: pattern length >= {profile.recallTraceMinPatternLength} (Easy=4, Normal=5, Hard=6)");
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

                // Platform hook: run-ended stats (leaderboard submission attaches here)
                if (finalStatus == RunStatus.Completed || finalStatus == RunStatus.Failed)
                {
                    int highestLevel = _endlessArcadeMode != null && _currentMode == GameMode.EndlessArcade
                        ? _endlessArcadeMode.CurrentLevel
                        : _currentRun.CurrentRound;
                    EventBus.PublishRunEnded(_currentRun.TotalScore, highestLevel, _currentRun.DurationSeconds);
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
        /// Retired menu UI that must never be restored when returning to the menu:
        /// difficulty buttons (ramping is baked into the campaign), the back button
        /// (single mode), and the theme picker (worlds progress automatically).
        /// </summary>
        private static bool IsRetiredMenuButton(string lowerName)
        {
            return lowerName.Contains("easy") ||
                   lowerName.Contains("normal") ||
                   lowerName.Contains("hard") ||
                   lowerName.Contains("theme") ||
                   (lowerName.Contains("back") && !lowerName.Contains("background"));
        }

        /// <summary>
        /// Hides all start buttons in the scene by searching for common button names.
        /// Also hides the game logo if present.
        /// </summary>
        private void HideStartButtons()
        {
            _hiddenMenuButtons.Clear();

            Button[] allButtons = FindObjectsOfType<Button>(true); // Include inactive buttons
            foreach (Button btn in allButtons)
            {
                // Never touch the pause overlay's runtime UI (pause button, Resume,
                // Quit) - hiding those made the pause menu impossible to dismiss.
                if (btn.transform.root.GetComponent<UI.PauseController>() != null)
                {
                    continue;
                }

                string btnName = btn.name.ToLower();
                if (btnName.Contains("start") || 
                    btnName.Contains("easy") || 
                    btnName.Contains("normal") ||
                    btnName.Contains("hard") ||
                    btnName.Contains("play") ||
                    (btnName.Contains("button") && btn.gameObject.activeSelf))
                {
                    // Don't hide quit/pause-menu buttons
                    if (btnName.Contains("quit") || btnName.Contains("exit") ||
                        btnName.Contains("resume") || btnName.Contains("pause"))
                    {
                        continue;
                    }

                    // Only record buttons that were actually visible on screen
                    // (activeInHierarchy, not activeSelf: a button inside an inactive
                    // panel has activeSelf=true but is invisible - restoring it later
                    // would resurrect retired UI). Retired buttons are never recorded.
                    if (btn.gameObject.activeInHierarchy && !IsRetiredMenuButton(btnName))
                    {
                        _hiddenMenuButtons.Add(btn.gameObject);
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
            _hiddenLogoObjects.Clear();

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
                            if (canvas.gameObject.activeSelf)
                            {
                                _hiddenLogoObjects.Add(canvas.gameObject);
                            }
                            canvas.gameObject.SetActive(false);
                            Debug.Log($"[GameModeController] Hidden logo canvas: {canvas.name}");
                            break;
                        }
                        logoParent = logoParent.parent;
                    }
                    
                    // Also hide the logo GameObject itself
                    if (img.gameObject.activeSelf)
                    {
                        _hiddenLogoObjects.Add(img.gameObject);
                    }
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
            if (_hiddenMenuButtons.Count > 0)
            {
                // Preferred path: restore exactly the buttons we hid at run start
                foreach (GameObject buttonObj in _hiddenMenuButtons)
                {
                    if (buttonObj == null) continue;

                    // Defense in depth: never resurrect retired menu UI even if it
                    // somehow ended up in the restore list.
                    if (IsRetiredMenuButton(buttonObj.name.ToLower()))
                    {
                        continue;
                    }

                    buttonObj.SetActive(true);
                    ActivateParentCanvas(buttonObj.transform);
                    Debug.Log($"[GameModeController] Restored menu button: {buttonObj.name}");
                }
                _hiddenMenuButtons.Clear();
            }
            else
            {
                // Fallback: name-based matching (e.g., if no run hid anything this session).
                // Difficulty buttons stay retired - only PLAY/start entries come back.
                Button[] allButtons = FindObjectsOfType<Button>(true); // Include inactive buttons
                foreach (Button btn in allButtons)
                {
                    string btnName = btn.name.ToLower();
                    if (btnName.Contains("start") || 
                        btnName.Contains("play"))
                    {
                        btn.gameObject.SetActive(true);
                        ActivateParentCanvas(btn.transform);
                        Debug.Log($"[GameModeController] Shown menu button: {btn.name}");
                    }
                }
            }

            // Reset the panel-based menu flow back to mode selection.
            // Starting a run deactivates the menu panels (e.g. EndlessArcadePanel),
            // so restoring individual buttons is not enough - the panels must be reset too.
            var modeSelectionController = FindObjectOfType<UI.ModeSelectionController>(true);
            if (modeSelectionController != null)
            {
                if (!modeSelectionController.gameObject.activeSelf)
                {
                    modeSelectionController.gameObject.SetActive(true);
                }
                modeSelectionController.ShowModeSelection();
                Debug.Log("[GameModeController] Menu panels reset to mode selection.");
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
            if (_hiddenLogoObjects.Count > 0)
            {
                // Preferred path: restore exactly what HideGameLogo deactivated
                foreach (GameObject logoObj in _hiddenLogoObjects)
                {
                    if (logoObj == null) continue;

                    logoObj.SetActive(true);
                    ActivateParentCanvas(logoObj.transform);
                    Debug.Log($"[GameModeController] Restored logo object: {logoObj.name}");
                }
                _hiddenLogoObjects.Clear();
                return;
            }

            // Fallback: name-based matching
            UnityEngine.UI.Image[] allImages = FindObjectsOfType<UnityEngine.UI.Image>(true);
            foreach (UnityEngine.UI.Image img in allImages)
            {
                string imgName = img.name.ToLower();
                if (imgName.Contains("logo") || imgName.Contains("gametitle"))
                {
                    img.gameObject.SetActive(true);
                    ActivateParentCanvas(img.transform);
                    Debug.Log($"[GameModeController] Shown logo: {img.name}");
                }
            }
        }

        /// <summary>
        /// Walks up the hierarchy and activates the first parent Canvas found
        /// (a re-activated button/logo is invisible if its canvas is still off).
        /// </summary>
        private void ActivateParentCanvas(Transform child)
        {
            Transform parent = child.parent;
            while (parent != null)
            {
                Canvas canvas = parent.GetComponent<Canvas>();
                if (canvas != null)
                {
                    if (!canvas.gameObject.activeSelf)
                    {
                        canvas.gameObject.SetActive(true);
                    }
                    return;
                }
                parent = parent.parent;
            }
        }
    }
}

