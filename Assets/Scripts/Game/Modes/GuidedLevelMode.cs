using System.Collections.Generic;
using NeonRecall.Game.Config;
using NeonRecall.Game.Run;
using NeonRecall.Progression;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Manages Guided Level Progression mode.
    /// Handles level loading, goal tracking, and progression.
    /// </summary>
    public class GuidedLevelMode : MonoBehaviour
    {
        [Header("Level Configuration")]
        [SerializeField] private LevelConfig[] _levelConfigs;
        [SerializeField] private int _currentLevelIndex = 0;
        [Tooltip("Number of levels per world. Used to determine world completion. (e.g., 5 levels = World 1, next 5 = World 2)")]
        [SerializeField] private int _levelsPerWorld = 5;

        [Header("World/Theme Configuration")]
        [Tooltip("WorldData assets in order (World 1, World 2, etc.). Used for theme unlocking.")]
        [SerializeField] private WorldData[] _worldDataAssets;

        [Header("Round Progression Configuration")]
        [Tooltip("Round progression config for unified rounds system.")]
        [SerializeField] private RoundProgressionConfig _roundProgressionConfig;

        private RunController _runController;
        private LevelConfig _currentLevel;
        private bool _isTimerActive = false;
        private float _timerElapsed = 0f;
        private int _roundsCompleted = 0; // Rounds completed within current level
        private int _currentStreak = 0;
        private int _currentDepth = 0;
        private HashSet<int> _completedLevelIndices = new HashSet<int>();
        private ProgressionManager _progressionManager;
        private RoundSystem _roundSystem;
        private int _roundsAtLevelStart = 0; // Track round count at level start for CompleteRounds goal

        public LevelConfig CurrentLevel => _currentLevel;
        public int CurrentLevelIndex => _currentLevelIndex;
        public bool IsTimerActive => _isTimerActive;
        public float TimerRemaining => _currentLevel != null && _currentLevel.useTimer 
            ? Mathf.Max(0f, _currentLevel.timerDuration - _timerElapsed) 
            : 0f;

        /// <summary>
        /// Initializes the mode with level configs.
        /// </summary>
        public void Initialize(LevelConfig[] levelConfigs)
        {
            _levelConfigs = levelConfigs;
            _currentLevelIndex = 0;
            _completedLevelIndices.Clear();
            
            if (_levelConfigs != null && _levelConfigs.Length > 0)
            {
                _currentLevel = _levelConfigs[0];
            }

            // Auto-find ProgressionManager
            if (_progressionManager == null)
            {
                _progressionManager = FindObjectOfType<ProgressionManager>();
            }
        }

        /// <summary>
        /// Starts the current level.
        /// </summary>
        public void StartLevel(RunController runController)
        {
            _runController = runController;
            _currentLevel = _levelConfigs[_currentLevelIndex];

            // Reset level metrics
            _roundsCompleted = 0;
            _currentStreak = 0;
            _currentDepth = _currentLevel.initialPatternLength;
            _timerElapsed = 0f;

            // Guided levels don't use the energy bar (that's the arcade life resource)
            var energySystem = FindObjectOfType<EnergySystem>();
            if (energySystem != null)
            {
                energySystem.DisableForRun();
            }

            // Initialize RoundSystem if config is available
            if (_roundProgressionConfig != null && _runController != null && _runController.ActiveProfile != null)
            {
                // Find or create RoundSystem
                _roundSystem = GetComponent<RoundSystem>();
                if (_roundSystem == null)
                {
                    _roundSystem = gameObject.AddComponent<RoundSystem>();
                }

                // Initialize RoundSystem with config and difficulty profile
                _roundSystem.Initialize(_runController, _roundProgressionConfig, _runController.ActiveProfile);
                
                // Track starting round for CompleteRounds goal
                _roundsAtLevelStart = _roundSystem.CurrentRound;
                
                Debug.Log($"[GuidedLevelMode] RoundSystem initialized. Starting round: {_roundsAtLevelStart}");
            }
            else
            {
                Debug.LogWarning("[GuidedLevelMode] RoundProgressionConfig or RunController/Profile not available - rounds system will not work!");
            }

            // Start timer if configured
            if (_currentLevel.useTimer)
            {
                _isTimerActive = true;
                Debug.Log($"[GuidedLevelMode] Timer started: {_currentLevel.timerDuration}s");
            }

            // Subscribe to PatternManager events
            var patternManager = FindObjectOfType<Pattern.PatternManager>();
            if (patternManager != null)
            {
                patternManager.OnRoundComplete += OnRoundCompletedFromPatternManager;
                patternManager.OnPatternFailed += OnPatternFailed;
            }

            // Subscribe to round changed events for tracking
            EventBus.OnRoundChanged += OnRoundChanged;

            Debug.Log($"[GuidedLevelMode] Started level: {_currentLevel.levelName}");
        }

        private void OnDestroy()
        {
            // Unsubscribe from events
            var patternManager = FindObjectOfType<Pattern.PatternManager>();
            if (patternManager != null)
            {
                patternManager.OnRoundComplete -= OnRoundCompletedFromPatternManager;
                patternManager.OnPatternFailed -= OnPatternFailed;
            }

            EventBus.OnRoundChanged -= OnRoundChanged;
        }

        /// <summary>
        /// Called when round changes (from RoundSystem).
        /// </summary>
        private void OnRoundChanged(int roundNumber)
        {
            if (_roundSystem == null) return;

            // Calculate rounds completed within this level
            int roundsInLevel = roundNumber - _roundsAtLevelStart;
            _roundsCompleted = roundsInLevel;

            // Update current streak and depth from RunController
            if (_runController != null)
            {
                _currentStreak = _runController.CurrentStreak;
                _currentDepth = _runController.CurrentDepth;
            }

            Debug.Log($"[GuidedLevelMode] Round changed to {roundNumber}. Rounds in level: {_roundsCompleted}, Streak: {_currentStreak}, Depth: {_currentDepth}");

            // Check goal completion
            if (CheckGoalCompleted())
            {
                CompleteLevel();
            }
        }

        /// <summary>
        /// Called when a round is completed successfully (from PatternManager event).
        /// </summary>
        private void OnRoundCompletedFromPatternManager(int roundNumber)
        {
            OnRoundCompleted();
        }

        /// <summary>
        /// Called when a round is completed successfully.
        /// </summary>
        public void OnRoundCompleted()
        {
            _roundsCompleted++;
            _currentStreak = _runController != null ? _runController.CurrentStreak : _currentStreak + 1;
            _currentDepth = _runController != null ? _runController.CurrentDepth : _currentDepth;

            Debug.Log($"[GuidedLevelMode] Round completed. Rounds: {_roundsCompleted}, Streak: {_currentStreak}, Depth: {_currentDepth}");

            // Check goal completion
            if (CheckGoalCompleted())
            {
                CompleteLevel();
            }
        }

        /// <summary>
        /// Called when a pattern fails.
        /// </summary>
        public void OnPatternFailed()
        {
            _currentStreak = 0;
            Debug.Log("[GuidedLevelMode] Pattern failed. Streak reset.");
        }

        /// <summary>
        /// Checks if the current level goal has been completed.
        /// </summary>
        private bool CheckGoalCompleted()
        {
            if (_currentLevel == null) return false;

            switch (_currentLevel.goalType)
            {
                case LevelGoalType.CompleteRounds:
                    // Use rounds completed within this level (from RoundSystem)
                    return _roundsCompleted >= _currentLevel.goalValue;

                case LevelGoalType.ReachStreak:
                    // Streak persists across rounds (only resets on failure)
                    return _currentStreak >= _currentLevel.goalValue;

                case LevelGoalType.ReachDepth:
                    // Check depth within current round (respects per-difficulty depths per round)
                    // This checks if player has reached the target depth in any round
                    return _currentDepth >= _currentLevel.goalValue;

                case LevelGoalType.SurviveTime:
                    // Timer is checked in Update() - never interrupts input
                    return false; // Handled separately

                default:
                    return false;
            }
        }

        /// <summary>
        /// Completes the current level and unlocks the next.
        /// </summary>
        private void CompleteLevel()
        {
            Debug.Log($"[GuidedLevelMode] Level completed: {_currentLevel.levelName}");

            _isTimerActive = false;

            // Track completed level
            _completedLevelIndices.Add(_currentLevelIndex);

            // Publish level completion event (PowerUpRewardSystem will handle rewards)
            EventBus.PublishLevelConfigCompleted(_currentLevel);

            // Check if all levels in current world are completed
            CheckWorldCompletion();

            // Unlock next level if configured
            if (_currentLevel.unlocksNextLevel && _currentLevelIndex < _levelConfigs.Length - 1)
            {
                _currentLevelIndex++;
                Debug.Log($"[GuidedLevelMode] Next level unlocked: {_levelConfigs[_currentLevelIndex].levelName}");
            }

            // Mark run as completed
            if (_runController != null)
            {
                _runController.SetStatus(RunStatus.Completed);
            }
        }

        /// <summary>
        /// Checks if all levels in the current world are completed and unlocks next world's theme.
        /// </summary>
        private void CheckWorldCompletion()
        {
            if (_levelConfigs == null || _levelConfigs.Length == 0 || _levelsPerWorld <= 0)
            {
                return;
            }

            // Determine which world the current level belongs to
            int currentWorldIndex = _currentLevelIndex / _levelsPerWorld;

            // Check if all levels in this world are completed
            int worldStartIndex = currentWorldIndex * _levelsPerWorld;
            int worldEndIndex = Mathf.Min(worldStartIndex + _levelsPerWorld, _levelConfigs.Length);
            
            bool allLevelsCompleted = true;
            for (int i = worldStartIndex; i < worldEndIndex; i++)
            {
                if (!_completedLevelIndices.Contains(i))
                {
                    allLevelsCompleted = false;
                    break;
                }
            }

            if (allLevelsCompleted && _worldDataAssets != null && currentWorldIndex < _worldDataAssets.Length)
            {
                WorldData completedWorld = _worldDataAssets[currentWorldIndex];
                if (completedWorld != null && _progressionManager != null)
                {
                    Debug.Log($"[GuidedLevelMode] All levels in {completedWorld.WorldName} completed!");
                    _progressionManager.OnWorldCompleted(completedWorld);
                }
            }
        }

        /// <summary>
        /// Updates timer (only checks between rounds, never interrupts input).
        /// </summary>
        private void Update()
        {
            if (!_isTimerActive || _currentLevel == null || !_currentLevel.useTimer)
                return;

            // Timer only runs when not in input phase (fairness rule)
            if (_runController != null && _runController.Phase == RunPhase.WaitingForInput)
            {
                // Don't update timer during input phase - player input is always respected
                return;
            }

            _timerElapsed += Time.deltaTime;

            // Check timer expiration ONLY when not in input phase
            if (_timerElapsed >= _currentLevel.timerDuration)
            {
                _isTimerActive = false;

                // Timer fairness: Only check goal completion, never interrupt input
                if (_currentLevel.goalType == LevelGoalType.SurviveTime)
                {
                    // Goal met - survived the time
                    CompleteLevel();
                }
                else
                {
                    // Timer expired but goal not met
                    if (_runController != null && _runController.Phase != RunPhase.WaitingForInput)
                    {
                        // Only fail if not currently in input phase
                        _runController.SetStatus(RunStatus.Failed);
                        Debug.Log("[GuidedLevelMode] Timer expired - level failed.");
                    }
                }
            }
        }

        /// <summary>
        /// Advances to the next level.
        /// </summary>
        public void AdvanceToNextLevel()
        {
            if (_currentLevelIndex < _levelConfigs.Length - 1)
            {
                _currentLevelIndex++;
                _currentLevel = _levelConfigs[_currentLevelIndex];
                Debug.Log($"[GuidedLevelMode] Advanced to level: {_currentLevel.levelName}");
            }
        }

        /// <summary>
        /// Gets all available levels.
        /// </summary>
        public LevelConfig[] GetAllLevels()
        {
            return _levelConfigs;
        }
    }
}

