using NeonRecall.Game.Config;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Game.Run
{
    /// <summary>
    /// Manages single run lifecycle (RunStatus) and moment-to-moment gameplay phases (RunPhase).
    /// Tracks run state, depth, streak, and score. Created at run start, destroyed at run end.
    /// </summary>
    public class RunController : MonoBehaviour
    {
        // Run lifecycle state
        private RunStatus _status = RunStatus.NotStarted;
        private RunPhase _phase = RunPhase.Playback;

        // Run metrics
        private int _currentDepth = 0;
        private int _currentStreak = 0;
        private long _totalScore = 0;

        // Configuration (locked at run start)
        private DifficultyProfile _activeProfile = null;
        private GameMode _mode = GameMode.EndlessArcade;
        private LevelConfig _currentLevel = null;

        // Properties
        public RunStatus Status => _status;
        public RunPhase Phase => _phase;
        public int CurrentDepth => _currentDepth;
        public int CurrentStreak => _currentStreak;
        public long TotalScore => _totalScore;
        public DifficultyProfile ActiveProfile => _activeProfile;
        public GameMode Mode => _mode;
        public LevelConfig CurrentLevel => _currentLevel;

        // Events
        public event System.Action<RunStatus> OnStatusChanged;
        public event System.Action<RunPhase> OnPhaseChanged;
        public event System.Action<int> OnDepthChanged;
        public event System.Action<int> OnStreakChanged;
        public event System.Action<long> OnScoreChanged;

        /// <summary>
        /// Initializes the run with locked configuration.
        /// </summary>
        public void Initialize(GameMode mode, DifficultyProfile profile, LevelConfig level = null)
        {
            if (_status != RunStatus.NotStarted)
            {
                Debug.LogWarning("[RunController] Cannot initialize - run already started.");
                return;
            }

            _mode = mode;
            _activeProfile = profile;
            _currentLevel = level;

            // Initialize metrics
            // Depth starts at 0 and increments as tiles are added to the pattern
            // It represents the actual pattern length, which starts empty and builds up
            _currentDepth = 0;
            _currentStreak = 0;
            _totalScore = 0;

            Debug.Log($"[RunController] Initialized - Mode: {mode}, GridSize: {profile.gridSize}, InitialDepth: {_currentDepth}");
        }

        /// <summary>
        /// Sets the run status and fires event.
        /// </summary>
        public void SetStatus(RunStatus newStatus)
        {
            if (_status == newStatus) return;

            RunStatus oldStatus = _status;
            _status = newStatus;

            Debug.Log($"[RunController] Status changed: {oldStatus} → {newStatus}");

            OnStatusChanged?.Invoke(newStatus);
            EventBus.PublishRunStatusChanged(newStatus);
        }

        /// <summary>
        /// Sets the run phase (only valid when Status == Active).
        /// </summary>
        public void SetPhase(RunPhase newPhase)
        {
            if (_status != RunStatus.Active)
            {
                Debug.LogWarning($"[RunController] Cannot set phase - run is not Active (current status: {_status})");
                return;
            }

            if (_phase == newPhase) return;

            RunPhase oldPhase = _phase;
            _phase = newPhase;

            Debug.Log($"[RunController] Phase changed: {oldPhase} → {newPhase}");

            OnPhaseChanged?.Invoke(newPhase);
        }

        /// <summary>
        /// Increments current depth and fires event.
        /// </summary>
        public void IncrementDepth()
        {
            int increment = _currentLevel != null 
                ? _currentLevel.patternLengthIncrement 
                : _activeProfile.patternLengthIncrement;

            _currentDepth += increment;
            Debug.Log($"[RunController] Depth incremented to {_currentDepth}");

            OnDepthChanged?.Invoke(_currentDepth);
            EventBus.PublishDepthChanged(_currentDepth);
        }

        /// <summary>
        /// Increments current streak and fires event.
        /// </summary>
        public void IncrementStreak()
        {
            _currentStreak++;
            Debug.Log($"[RunController] Streak incremented to {_currentStreak}");

            OnStreakChanged?.Invoke(_currentStreak);
            EventBus.PublishStreakChanged(_currentStreak);
        }

        /// <summary>
        /// Resets streak to zero and fires event.
        /// </summary>
        public void ResetStreak()
        {
            if (_currentStreak == 0) return;

            _currentStreak = 0;
            Debug.Log("[RunController] Streak reset to 0");

            OnStreakChanged?.Invoke(_currentStreak);
            EventBus.PublishStreakChanged(_currentStreak);
        }

        /// <summary>
        /// Adds score and fires event.
        /// </summary>
        public void AddScore(long score)
        {
            _totalScore += score;
            Debug.Log($"[RunController] Score updated to {_totalScore}");

            OnScoreChanged?.Invoke(_totalScore);
            EventBus.PublishScoreUpdated((int)_totalScore); // EventBus uses int, but we track as long
        }

        /// <summary>
        /// Resets all run metrics (for restart).
        /// </summary>
        public void Reset()
        {
            // Reset depth to 0 (pattern starts empty and builds up)
            _currentDepth = 0;
            _currentStreak = 0;
            _totalScore = 0;
            _status = RunStatus.NotStarted;
            _phase = RunPhase.Playback;

            Debug.Log("[RunController] Run reset");
        }
    }
}

