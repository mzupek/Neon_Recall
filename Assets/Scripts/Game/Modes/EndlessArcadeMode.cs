using System.Collections;
using NeonRecall.Game.Audio;
using NeonRecall.Game.Board;
using NeonRecall.Game.Config;
using NeonRecall.Game.Run;
using NeonRecall.Game.Theme;
using NeonRecall.Progression;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Arcade mode: a finite campaign (world bands from ArcadeProgressionConfig, e.g.
    /// 5 worlds x 10 levels) with Tetris-style baked difficulty ramping. Completed
    /// sequences fill the level meter; a full meter levels up (board/pack/speed/length
    /// range lerped within the world band) and each band switches the world theme.
    /// Reaching the campaign cap plays a WIN celebration mid-run and the same run
    /// flows straight into the endless ramp - one continuous score.
    /// </summary>
    public class EndlessArcadeMode : MonoBehaviour
    {
        [Header("Difficulty Profiles (baked - buttons removed)")]
        [SerializeField] private DifficultyProfile _easyProfile;
        [SerializeField] private DifficultyProfile _normalProfile;
        [SerializeField] private DifficultyProfile _hardProfile;

        [Header("Round Progression Configuration")]
        [SerializeField] private RoundProgressionConfig _roundProgressionConfig;

        [Header("Arcade Level Progression")]
        [Tooltip("Drives per-level board/pack/speed/length-range and world bands. Optional: without it, the mode behaves as flat endless rounds.")]
        [SerializeField] private ArcadeProgressionConfig _arcadeProgression;

        [Header("Level-Up Transition")]
        [Tooltip("Pause after the success flash before the LEVEL UP banner appears (seconds).")]
        [SerializeField] private float _delayBeforeBanner = 0.7f;
        [Tooltip("How long the LEVEL UP banner holds before the next pattern starts (seconds).")]
        [SerializeField] private float _bannerHoldDuration = 1.4f;
        [SerializeField] private Color _levelUpBannerColor = new Color(1f, 0.4f, 0.9f);
        [Tooltip("Played on every level-up.")]
        [SerializeField] private AudioClip _levelUpSfx;
        [Tooltip("Played when the world changes (each new band). Falls back to the level-up SFX when empty. Also used for the campaign WIN celebration.")]
        [SerializeField] private AudioClip _worldTransitionSfx;

        private RunController _runController;
        private DifficultyProfile _selectedProfile;
        private RoundSystem _roundSystem;

        private Pattern.PatternManager _patternManager;
        private BoardSpawner _boardSpawner;
        private ThemeManager _themeManager;
        private UI.PhaseBannerController _phaseBanner;
        private Scoring.ScoringSystem _scoringSystem;
        private ProgressionManager _progressionManager;
        private BoardTransitionController _transitionController;

        private float _basePlaybackSpeed = 1f;
        private BoardDefinition _currentBoard;
        private Coroutine _transitionCoroutine;

        private int _startLevel = 1;
        private int _currentLevel = 1;
        
        public int CurrentLevel => _currentLevel;
        private bool _campaignCelebrated;

        public DifficultyProfile SelectedProfile => _selectedProfile;

        /// <summary>The single baked profile used now that difficulty buttons are gone.</summary>
        public DifficultyProfile BakedProfile =>
            _normalProfile != null ? _normalProfile : (_easyProfile != null ? _easyProfile : _hardProfile);

        /// <summary>Total campaign length from the progression config (0 when unconfigured).</summary>
        public int CampaignLevels => _arcadeProgression != null ? _arcadeProgression.TotalCampaignLevels : 0;

        /// <summary>
        /// First level of the world containing the given level - the checkpoint a
        /// CONTINUE run restarts from (1 when unconfigured).
        /// </summary>
        public int GetWorldStartLevel(int level) =>
            _arcadeProgression != null ? _arcadeProgression.GetWorldStartLevel(level) : 1;

        /// <summary>
        /// Initializes the mode with difficulty profiles.
        /// </summary>
        public void Initialize(DifficultyProfile easy, DifficultyProfile normal, DifficultyProfile hard)
        {
            _easyProfile = easy;
            _normalProfile = normal;
            _hardProfile = hard;
        }

        /// <summary>
        /// Calculates the level within its world band (1-based) using progression config.
        /// </summary>
        private int GetLevelInWorld(int globalLevel)
        {
            if (_arcadeProgression == null)
                return 1;

            int worldStartLevel = _arcadeProgression.GetWorldStartLevel(globalLevel);
            return globalLevel - worldStartLevel + 1;
        }

        /// <summary>
        /// Derives grid size from a board definition.
        /// </summary>
        private int GetGridSize(BoardDefinition board)
        {
            if (board == null)
                return 3;
            return Mathf.Max(board.rows, board.columns);
        }

        /// <summary>
        /// Returns the board the progression assigns to the given level (or null).
        /// Used by GameModeController to spawn the right board for endless-start runs.
        /// Generates procedural layout if world settings are enabled.
        /// </summary>
        public BoardDefinition GetBoardForLevel(int level)
        {
            if (_arcadeProgression != null && _arcadeProgression.TryGetSettingsForLevel(level, out ArcadeLevelSettings settings))
            {
                WorldData world = _arcadeProgression.GetWorldForLevel(level);
                
                // Check if we should generate a layout
                if (world != null && world.LayoutSettings != null && world.LayoutSettings.enabled)
                {
                    int levelInWorld = GetLevelInWorld(level);
                    
                    // Preserve hand-authored gentle ramp
                    if (levelInWorld > world.LayoutSettings.skipFirstLevels)
                    {
                        int gridSize = world.LayoutSettings.gridSizeOverride > 0 
                            ? world.LayoutSettings.gridSizeOverride 
                            : GetGridSize(settings.board);
                        
                        BoardDefinition generated = LayoutVariantGenerator.GenerateLayout(
                            world.LayoutSettings,
                            levelInWorld,
                            gridSize,
                            null // No previous layout at run start
                        );
                        
                        if (generated != null)
                        {
                            Debug.Log($"[EndlessArcadeMode] Generated layout for run start level {level} (world level {levelInWorld}/{gridSize}x{gridSize}): {generated.name}");
                            return generated;
                        }
                    }
                    else
                    {
                        Debug.Log($"[EndlessArcadeMode] Run start level {level} (world level {levelInWorld}): using hand-authored board (skipFirstLevels={world.LayoutSettings.skipFirstLevels})");
                    }
                }
                
                return settings.board;
            }
            return null;
        }

        /// <summary>
        /// Returns the world the progression assigns to the given level (or null).
        /// </summary>
        public WorldData GetWorldForLevel(int level)
        {
            return _arcadeProgression != null ? _arcadeProgression.GetWorldForLevel(level) : null;
        }

        /// <summary>
        /// Starts a run. startLevel > 1 starts past the campaign cap (unlocked ENDLESS).
        /// </summary>
        public void StartRun(RunController runController, DifficultyProfile profile, int startLevel = 1)
        {
            _runController = runController;
            _selectedProfile = profile;
            _startLevel = Mathf.Max(1, startLevel);
            _currentLevel = _startLevel;
            _campaignCelebrated = _startLevel > CampaignLevels; // Endless-start runs skip the WIN moment

            FindSystemReferences();
            
            // Reset transition controller for new run
            if (_transitionController != null)
            {
                if (_boardSpawner != null)
                {
                    _transitionController.SetBoardTransform(_boardSpawner.transform);
                }
            }

            // Clean up any leftover transition state from a previous run
            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }
            if (_patternManager != null)
            {
                _patternManager.SetTransitionHold(false);
            }

            _basePlaybackSpeed = profile != null ? profile.playbackSpeedBase : 1f;
            _currentBoard = profile != null ? profile.boardDefinition : null;

            // Every run begins in the world its start level belongs to (level 1 = World 1)
            WorldData startingWorld = GetWorldForLevel(_startLevel);
            if (startingWorld != null && _themeManager != null)
            {
                _themeManager.SelectTheme(startingWorld);
            }
            if (startingWorld != null)
            {
                EventBus.PublishWorldEntered(startingWorld, _startLevel);
            }

            // Initialize RoundSystem if config is available
            if (_roundProgressionConfig != null)
            {
                _roundSystem = GetComponent<RoundSystem>();
                if (_roundSystem == null)
                {
                    _roundSystem = gameObject.AddComponent<RoundSystem>();
                }

                _roundSystem.Initialize(_runController, _roundProgressionConfig, profile);
                if (_startLevel > 1)
                {
                    _roundSystem.SetRoundOffset(_startLevel - 1);
                }
                Debug.Log($"[EndlessArcadeMode] RoundSystem initialized with config: {_roundProgressionConfig.name}, start level {_startLevel}");
            }
            else
            {
                Debug.LogWarning("[EndlessArcadeMode] RoundProgressionConfig not assigned - rounds system will not work!");
            }

            // Energy bar: the run's life resource (mistakes drain it, empty = game over)
            var energySystem = GetComponent<EnergySystem>();
            if (energySystem == null)
            {
                energySystem = gameObject.AddComponent<EnergySystem>();
            }
            energySystem.BeginRun();

            // Apply the start level's settings (pack, length range, speed, meter target).
            // The board for the start level is already spawning (GameModeController asks
            // GetBoardForLevel), so only the non-board settings are applied here.
            ApplyLevelSettingsWithoutBoard(_startLevel);

            // Subscribe to PatternManager events (unsubscribe first: StartRun is called
            // once per run and duplicate handlers would start duplicate transitions)
            if (_patternManager != null)
            {
                _patternManager.OnRoundComplete -= OnPatternCompletedFromPatternManager;
                _patternManager.OnPatternFailed -= OnPatternFailed;
                _patternManager.OnReverseHintShown -= OnReverseHintShown;
                _patternManager.OnRoundComplete += OnPatternCompletedFromPatternManager;
                _patternManager.OnPatternFailed += OnPatternFailed;
                _patternManager.OnReverseHintShown += OnReverseHintShown;
            }

            // Subscribe to round changed events (round = level in Arcade)
            EventBus.OnRoundChanged -= OnRoundChanged;
            EventBus.OnRoundChanged += OnRoundChanged;

            Debug.Log($"[EndlessArcadeMode] Run started at level {_startLevel} (campaign cap: {CampaignLevels}). Baked profile: {(profile != null ? profile.name : "none")}.");
        }

        private void FindSystemReferences()
        {
            if (_patternManager == null)
                _patternManager = FindObjectOfType<Pattern.PatternManager>();

            if (_boardSpawner == null)
                _boardSpawner = FindObjectOfType<BoardSpawner>();

            if (_themeManager == null)
                _themeManager = FindObjectOfType<ThemeManager>();

            if (_phaseBanner == null)
                _phaseBanner = FindObjectOfType<UI.PhaseBannerController>();

            if (_scoringSystem == null)
                _scoringSystem = FindObjectOfType<Scoring.ScoringSystem>();

            if (_progressionManager == null)
                _progressionManager = FindObjectOfType<ProgressionManager>();
            
            if (_transitionController == null)
            {
                _transitionController = FindObjectOfType<BoardTransitionController>();
                if (_transitionController == null)
                {
                    GameObject transitionObj = new GameObject("BoardTransitionController");
                    _transitionController = transitionObj.AddComponent<BoardTransitionController>();
                }
            }
        }

        /// <summary>
        /// Applies a level's pack/length-range/speed/meter settings (no board swap).
        /// </summary>
        private void ApplyLevelSettingsWithoutBoard(int level)
        {
            if (_arcadeProgression == null)
            {
                return;
            }

            if (!_arcadeProgression.TryGetSettingsForLevel(level, out ArcadeLevelSettings settings))
            {
                Debug.LogWarning("[EndlessArcadeMode] ArcadeProgressionConfig assigned but has no bands - progression disabled for this run.");
                return;
            }

            ApplyNonBoardSettings(settings, level);
        }

        private void ApplyNonBoardSettings(ArcadeLevelSettings settings, int level)
        {
            // Speed Round twist: one-level boost on top of the band lerp
            float effectiveSpeedMultiplier = settings.playbackSpeedMultiplier
                * (settings.modifier == LevelModifierType.SpeedRound ? LevelModifierInfo.SpeedRoundMultiplier : 1f);

            if (_patternManager != null)
            {
                if (settings.sequenceSet != null)
                {
                    _patternManager.SetSequenceSet(settings.sequenceSet);
                }
                _patternManager.SetSequenceLengthRange(settings.minSequenceLength, settings.maxSequenceLength);

                // Gameplay twist (Reverse/Blackout/Decoy handled inside; also forwards
                // the decoy flag to the SequencePlayer). Decoys flash in the
                // complementary hue of the world palette so they always stand out.
                Color decoyColor = LevelModifierInfo.DecoyFlashColor(
                    settings.world != null ? settings.world.PrimaryColor : Color.white);
                _patternManager.SetActiveModifier(settings.modifier, decoyColor);
            }

            if (_patternManager != null && _patternManager.SequencePlayer != null)
            {
                _patternManager.SequencePlayer.SetPlaybackSpeed(_basePlaybackSpeed * effectiveSpeedMultiplier);
            }

            if (_roundSystem != null)
            {
                _roundSystem.SetDepthsPerRound(settings.sequencesToComplete);
            }

            // Leaderboard-fair scoring: deeper/faster levels are worth more per sequence
            if (_scoringSystem != null)
            {
                _scoringSystem.SetArcadeScoreScale(level, effectiveSpeedMultiplier);
            }

            // Phase banner: keep the active twist visible every round of this level
            if (_phaseBanner != null)
            {
                if (settings.modifier != LevelModifierType.None)
                {
                    _phaseBanner.SetModifierBanner(
                        LevelModifierInfo.WatchBannerText(settings.modifier),
                        LevelModifierInfo.RecallBannerText(settings.modifier),
                        LevelModifierInfo.AccentColor(settings.modifier));
                }
                else
                {
                    _phaseBanner.ClearModifierBanner();
                }
            }

            // Persistent chip: the twist's action stays on screen the whole level
            var chip = UI.ModifierChipController.GetOrCreate();
            if (chip != null)
            {
                if (settings.modifier != LevelModifierType.None)
                {
                    chip.Show(LevelModifierInfo.ChipText(settings.modifier),
                        LevelModifierInfo.AccentColor(settings.modifier));
                }
                else
                {
                    chip.Hide();
                }
            }

            // First-ever Reverse level: queue the one-time "start with the last tile"
            // teaching hint (shown when input opens, persisted after)
            if (settings.modifier == LevelModifierType.Reverse
                && _patternManager != null
                && (_progressionManager == null || !_progressionManager.ReverseHintShown))
            {
                _patternManager.SetReverseHintPending(true);
            }

            // Tile palette evolution: hue shifts subtly as levels advance within the
            // world band (the palette itself snaps on world change via ThemeManager)
            if (_boardSpawner != null)
            {
                _boardSpawner.SetLevelProgress(settings.bandProgress);
                _boardSpawner.RefreshTileColors();
            }

            Debug.Log($"[EndlessArcadeMode] Level {level} settings: pack={(settings.sequenceSet != null ? settings.sequenceSet.name : "unchanged")}, " +
                      $"lengths {settings.minSequenceLength}-{settings.maxSequenceLength}, meterTarget={settings.sequencesToComplete}, " +
                      $"speed x{effectiveSpeedMultiplier:F2}, modifier={settings.modifier}{(settings.isEndless ? $", endless loop {settings.endlessLoop}" : "")}");
        }

        /// <summary>
        /// Round = level in Arcade. Fired by RoundSystem when the meter fills.
        /// Runs synchronously from inside the depth increment, so the transition hold is
        /// in place before PatternManager schedules the next round.
        /// </summary>
        private void OnRoundChanged(int roundNumber)
        {
            Debug.Log($"[EndlessArcadeMode] Level changed to {roundNumber}");

            if (_arcadeProgression == null || roundNumber <= _startLevel)
            {
                return; // Initial publish at run start, or progression disabled
            }

            if (_runController == null || _runController.Status != RunStatus.Active)
            {
                return;
            }

            _currentLevel = roundNumber;

            // Platform hook: level milestone (achievements attach here later)
            EventBus.PublishArcadeLevelReached(roundNumber);

            // Hold the pattern flow NOW - the upcoming AdvanceToNextRound must not start
            // a pattern while we swap the board/theme.
            if (_patternManager != null)
            {
                _patternManager.SetTransitionHold(true);
            }

            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
            }
            _transitionCoroutine = StartCoroutine(LevelUpTransition(roundNumber));
        }

        /// <summary>
        /// The level-up moment: banner + SFX, optional world change, board/pack/speed swap,
        /// then release the hold so the next pattern starts on the new setup.
        /// Crossing the campaign cap swaps the intro for the WIN celebration - the run
        /// itself never stops.
        /// </summary>
        private IEnumerator LevelUpTransition(int level)
        {
            if (!_arcadeProgression.TryGetSettingsForLevel(level, out ArcadeLevelSettings settings))
            {
                Debug.LogWarning($"[EndlessArcadeMode] No progression settings for level {level} - continuing with current settings.");
                ReleaseTransitionHold();
                yield break;
            }

            // Campaign finale: the first level past the cap (only for runs that played it)
            bool campaignJustCompleted = !_campaignCelebrated && CampaignLevels > 0 && level > CampaignLevels;
            if (campaignJustCompleted)
            {
                _campaignCelebrated = true;
                EventBus.PublishCampaignCompleted();
            }

            // Let the success flash finish before celebrating
            yield return new WaitForSeconds(_delayBeforeBanner);

            // World change when the new level's band uses a different world
            WorldData nextWorld = settings.world;
            bool worldChanged = nextWorld != null && _themeManager != null && nextWorld != _themeManager.CurrentTheme;

            // Apply the theme FIRST so the new music and background lead the intro -
            // the card then "vibes" with the world it announces.
            if (worldChanged)
            {
                _themeManager.SelectTheme(nextWorld);
                EventBus.PublishWorldEntered(nextWorld, level);
            }

            AudioClip sting = (worldChanged || campaignJustCompleted) && _worldTransitionSfx != null
                ? _worldTransitionSfx
                : _levelUpSfx;
            if (sting != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayFX(sting);
            }

            // Check if we should use compact banner
            bool useCompactBanner = _transitionController != null && 
                                   _transitionController.Config != null && 
                                   _transitionController.Config.useCompactBanner;

            // SEQUENCE: Show dialog → Wait for fade → Transition tiles → Show banner after
            
            // 1. Show and wait for level dialog (if full-screen intro card)
            if (!useCompactBanner)
            {
                // Legacy full-screen intro card: world icon + "LEVEL X" + world name, tap to skip.
                var levelIntro = UI.LevelIntroController.GetOrCreate();
                WorldData introWorld = _themeManager != null && _themeManager.CurrentTheme != null
                    ? _themeManager.CurrentTheme
                    : nextWorld;
                    
                if (levelIntro != null)
                {
                    bool introDone = false;
                    
                    if (campaignJustCompleted)
                    {
                        levelIntro.ShowIntro(
                            "CAMPAIGN COMPLETE!",
                            "ENDLESS MODE - THE HIGH SCORE CHASE NEVER STOPS",
                            new Color(1f, 0.85f, 0.2f),
                            introWorld,
                            () => introDone = true);
                    }
                    else if (settings.modifier != LevelModifierType.None)
                    {
                        levelIntro.ShowIntro(
                            $"LEVEL {level}",
                            $"{LevelModifierInfo.DisplayName(settings.modifier)} - {LevelModifierInfo.Tagline(settings.modifier)}",
                            LevelModifierInfo.AccentColor(settings.modifier),
                            introWorld,
                            () => introDone = true);
                    }
                    else
                    {
                        levelIntro.ShowIntro(level, introWorld, () => introDone = true);
                    }
                    
                    // Wait for intro card to fade out before transitioning tiles
                    float timeout = 10f;
                    while (!introDone && timeout > 0f)
                    {
                        timeout -= Time.deltaTime;
                        yield return null;
                    }
                }
            }

            // 2. Transition tiles: scatter out → spawn new board → show world title → fly in
            bool boardChanged = settings.board != null && settings.board != _currentBoard;
            bool isWorldChange = worldChanged;
            
            // Generate procedural layout if world has layout settings enabled
            BoardDefinition layoutToSpawn = settings.board;
            bool useGeneratedLayout = false;
            
            if (nextWorld != null && nextWorld.LayoutSettings != null && nextWorld.LayoutSettings.enabled)
            {
                int levelInWorld = GetLevelInWorld(level);
                
                // Preserve hand-authored gentle ramp (skip first N levels)
                if (levelInWorld > nextWorld.LayoutSettings.skipFirstLevels)
                {
                    // Derive grid size from authored board or override
                    int gridSize = nextWorld.LayoutSettings.gridSizeOverride > 0 
                        ? nextWorld.LayoutSettings.gridSizeOverride 
                        : GetGridSize(settings.board);
                    
                    layoutToSpawn = LayoutVariantGenerator.GenerateLayout(
                        nextWorld.LayoutSettings,
                        levelInWorld,
                        gridSize,
                        _currentBoard
                    );
                    
                    if (layoutToSpawn != null)
                    {
                        useGeneratedLayout = true;
                        boardChanged = true; // Always swap when using generated layouts
                        Debug.Log($"[EndlessArcadeMode] Generated layout for level {level} (world level {levelInWorld}/{gridSize}x{gridSize}): {layoutToSpawn.name}");
                    }
                    else
                    {
                        layoutToSpawn = settings.board;
                        Debug.LogWarning($"[EndlessArcadeMode] Layout generation failed for level {level}, using authored board");
                    }
                }
                else
                {
                    Debug.Log($"[EndlessArcadeMode] Level {level} (world level {levelInWorld}): using hand-authored board (skipFirstLevels={nextWorld.LayoutSettings.skipFirstLevels})");
                }
            }
            
            if (_boardSpawner != null && _patternManager != null && _transitionController != null)
            {
                if (boardChanged)
                {
                    // Board swap with shuffle transition (waits for spawn to complete internally)
                    yield return _transitionController.PerformLevelTransition(() =>
                    {
                        _patternManager.ResetPattern();
                        _boardSpawner.ClearBoard();
                        _boardSpawner.SetBoardDefinition(layoutToSpawn);
                        _boardSpawner.SpawnBoard();
                        _transitionController.SetBoardTransform(_boardSpawner.transform);
                    }, isWorldChange, false);

                    _currentBoard = layoutToSpawn;
                    string layoutType = useGeneratedLayout ? "generated" : "authored";
                    Debug.Log($"[EndlessArcadeMode] Board swapped to {layoutType} layout: {layoutToSpawn.name}");
                }
                else
                {
                    // Same board - quick reshuffle without swap
                    yield return _transitionController.PerformLevelTransition(() =>
                    {
                        _patternManager.ResetPattern();
                        // ResetPattern clears the tile list; re-register the existing tiles
                        foreach (var t in _boardSpawner.SpawnedTiles)
                        {
                            if (t != null) _patternManager.RegisterTile(t);
                        }
                    }, isWorldChange, true);
                    
                    Debug.Log($"[EndlessArcadeMode] Board reshuffled (same layout)");
                }
                
                // 3. Show compact banner AFTER tiles land (if enabled)
                if (useCompactBanner)
                {
                    var compactBanner = UI.CompactLevelBanner.GetOrCreate();
                    if (compactBanner != null)
                    {
                        string title;
                        string subtitle = "";
                        Color color = Color.white;
                        
                        if (campaignJustCompleted)
                        {
                            title = "CAMPAIGN COMPLETE!";
                            subtitle = "ENDLESS MODE UNLOCKED";
                            color = new Color(1f, 0.85f, 0.2f);
                        }
                        else if (settings.modifier != LevelModifierType.None)
                        {
                            title = $"LEVEL {level}";
                            subtitle = $"{LevelModifierInfo.DisplayName(settings.modifier)}";
                            color = LevelModifierInfo.AccentColor(settings.modifier);
                        }
                        else
                        {
                            title = $"LEVEL {level}";
                            if (worldChanged && nextWorld != null)
                            {
                                subtitle = nextWorld.WorldName.ToUpperInvariant();
                            }
                            color = worldChanged ? new Color(1f, 0.4f, 0.9f) : Color.white;
                        }
                        
                        compactBanner.ShowBanner(title, subtitle, color);
                    }
                }
            }
            
            // Show world title for world transitions
            // (Removed - now handled in BoardTransitionController.PerformLevelTransition before tiles fly in)

            // New sequence pack + length range + speed + meter target for this level
            ApplyNonBoardSettings(settings, level);

            // Transition complete, gameplay can resume
            Debug.Log($"[EndlessArcadeMode] Level {level} ready: board={(settings.board != null ? settings.board.name : "unchanged")}, " +
                      $"world={(worldChanged ? nextWorld.WorldName : "unchanged")}{(campaignJustCompleted ? ", CAMPAIGN COMPLETE" : "")}");

            ReleaseTransitionHold();
            _transitionCoroutine = null;
        }

        /// <summary>
        /// The one-time Reverse hint just displayed: persist it and reinforce the
        /// highlighted tile with an explicit "START HERE" banner.
        /// </summary>
        private void OnReverseHintShown()
        {
            if (_progressionManager != null)
            {
                _progressionManager.MarkReverseHintShown();
            }

            if (_phaseBanner != null)
            {
                _phaseBanner.ShowAnnouncement(
                    "START WITH THE LAST TILE",
                    LevelModifierInfo.AccentColor(LevelModifierType.Reverse),
                    2.2f);
            }
        }

        private void ReleaseTransitionHold()
        {
            if (_patternManager != null)
            {
                _patternManager.SetTransitionHold(false);
            }
        }

        private void OnDestroy()
        {
            // Unsubscribe from events
            if (_patternManager != null)
            {
                _patternManager.OnRoundComplete -= OnPatternCompletedFromPatternManager;
                _patternManager.OnPatternFailed -= OnPatternFailed;
                _patternManager.OnReverseHintShown -= OnReverseHintShown;
            }

            EventBus.OnRoundChanged -= OnRoundChanged;
        }

        /// <summary>
        /// Called when a pattern is completed successfully (from PatternManager event).
        /// </summary>
        private void OnPatternCompletedFromPatternManager(int roundNumber)
        {
            OnPatternCompleted();
        }

        /// <summary>
        /// Called when a pattern is completed successfully.
        /// </summary>
        public void OnPatternCompleted()
        {
            // Arcade mode: just continue to next round
            // No goal checking - run continues until failure
            Debug.Log("[EndlessArcadeMode] Pattern completed. Continuing...");
        }

        /// <summary>
        /// Called when a pattern fails.
        /// Missing always causes game over (no mistake tolerance).
        /// Power-ups can forgive mistakes before this is called.
        /// </summary>
        public void OnPatternFailed()
        {
            // A transition must never leave the pattern flow held after the run ends
            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }
            ReleaseTransitionHold();

            // Missing always causes game over - PatternManager already set status to Failed
            // Streak is preserved so it can be shown in Game Over panel
            Debug.Log("[EndlessArcadeMode] Pattern failed - run ended. Streak preserved for Game Over display.");
        }

        /// <summary>
        /// Gets the difficulty profile for the specified difficulty level.
        /// Kept for compatibility; the menu now always uses BakedProfile.
        /// </summary>
        public DifficultyProfile GetProfileForDifficulty(string difficultyName)
        {
            switch (difficultyName.ToLower())
            {
                case "easy":
                    return _easyProfile;
                case "normal":
                    return _normalProfile;
                case "hard":
                    return _hardProfile;
                default:
                    Debug.LogWarning($"[EndlessArcadeMode] Unknown difficulty: {difficultyName}. Returning Normal.");
                    return _normalProfile;
            }
        }
    }
}
