using System.Collections.Generic;
using NeonRecall.Game.Config;
using NeonRecall.Game.Run;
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

        private RunController _runController;
        private LevelConfig _currentLevel;
        private bool _isTimerActive = false;
        private float _timerElapsed = 0f;
        private int _roundsCompleted = 0;
        private int _currentStreak = 0;
        private int _currentDepth = 0;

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
            
            if (_levelConfigs != null && _levelConfigs.Length > 0)
            {
                _currentLevel = _levelConfigs[0];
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
                    return _roundsCompleted >= _currentLevel.goalValue;

                case LevelGoalType.ReachStreak:
                    return _currentStreak >= _currentLevel.goalValue;

                case LevelGoalType.ReachDepth:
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

            // Publish level completion event
            EventBus.PublishLevelConfigCompleted(_currentLevel);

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

