using NeonRecall.Game.Config;
using NeonRecall.Game.Run;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Scoring
{
    /// <summary>
    /// Manages score calculation with tiered streak multipliers and difficulty scaling.
    /// Uses ScoringConfig and StreakConfig for data-driven tuning.
    /// NOTE: "Streak" refers to correctness-based consecutive successful patterns only.
    /// There is no timing-based combo logic in the scoring system.
    /// </summary>
    public class ScoringSystem : MonoBehaviour, IScoreCalculator
    {
        [Header("Configuration")]
        [SerializeField] private ScoringConfig _scoringConfig;
        [SerializeField] private StreakConfig _streakConfig;
        [SerializeField] private ScoreData _scoreData = new ScoreData();

        [Header("System References")]
        [SerializeField] private RunController _runController;

        private long _currentScore = 0; // Use long to prevent overflow

        // Leaderboard-fair arcade scaling: per-sequence score grows with the current
        // level and playback speed, so deep runs always outscore early-level grinding.
        private float _arcadeScoreScale = 1f;

        // Public property for internal use (long)
        public long CurrentScore => _currentScore;
        
        // Interface implementation (int) - clamped to int.MaxValue
        int IScoreCalculator.CurrentScore => CurrentScoreInt;
        
        // Helper property for compatibility
        public int CurrentScoreInt => (int)Mathf.Clamp(_currentScore, 0, int.MaxValue);
        
        public ScoreData ScoreData => _scoreData;

        public event System.Action<long> OnScoreUpdated;
        public event System.Action OnHighScoreBeaten;

        private void Awake()
        {
            if (_runController == null)
                _runController = FindObjectOfType<RunController>();

            // Create default configs if not assigned
            if (_scoringConfig == null)
            {
                _scoringConfig = ScriptableObject.CreateInstance<ScoringConfig>();
            }

            if (_streakConfig == null)
            {
                _streakConfig = ScriptableObject.CreateInstance<StreakConfig>();
            }

            _scoreData = new ScoreData();
        }

        /// <summary>
        /// Calculates and adds score for a completed pattern using tiered streak multipliers.
        /// Formula: (baseScore + depthBonus) * streakMultiplier * difficultyMultiplier
        /// </summary>
        public void OnSequenceCompleted()
        {
            if (_runController == null || _runController.ActiveProfile == null)
            {
                Debug.LogWarning("[ScoringSystem] Cannot calculate score - RunController or profile missing.");
                return;
            }

            _scoreData.sequencesCompleted++;

            // Get base score from config
            int baseScore = _scoringConfig != null 
                ? _scoringConfig.baseScorePerPattern 
                : 100;

            // Calculate depth bonus (linear scaling)
            int depthBonus = _scoringConfig != null
                ? _scoringConfig.depthScoreMultiplier * _runController.CurrentDepth
                : 10 * _runController.CurrentDepth;

            // Calculate tiered streak multiplier (capped)
            float streakMultiplier = CalculateStreakMultiplier(_runController.CurrentStreak);

            // Get difficulty multiplier from profile
            float difficultyMultiplier = _runController.ActiveProfile.scoreMultiplier;

            // Final score calculation (avoid unbounded multiplication)
            long patternScore = (long)((baseScore + depthBonus) * streakMultiplier * difficultyMultiplier * _arcadeScoreScale);
            
            AddScore(patternScore);

            Debug.Log($"[ScoringSystem] Pattern completed - Score: {patternScore} (base: {baseScore}, depth: {depthBonus}, streak: {streakMultiplier}x, difficulty: {difficultyMultiplier}x, arcade: {_arcadeScoreScale:F2}x)");
        }

        /// <summary>
        /// Calculates tiered streak multiplier based on current streak.
        /// Returns capped multiplier based on streak tiers.
        /// </summary>
        private float CalculateStreakMultiplier(int streak)
        {
            if (streak <= 0 || _streakConfig == null) return 1.0f;

            // Cap streak at max
            int cappedStreak = Mathf.Min(streak, _streakConfig.maxStreakCap);

            // Find current tier
            int tierIndex = -1;
            if (_streakConfig.tierThresholds != null && _streakConfig.tierMultipliers != null)
            {
                for (int i = 0; i < _streakConfig.tierThresholds.Length; i++)
                {
                    if (cappedStreak >= _streakConfig.tierThresholds[i])
                    {
                        tierIndex = i;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            // Get multiplier for tier
            if (tierIndex >= 0 && tierIndex < _streakConfig.tierMultipliers.Length)
            {
                float multiplier = _streakConfig.tierMultipliers[tierIndex];
                
                // Cap at max multiplier from scoring config
                if (_scoringConfig != null)
                {
                    multiplier = Mathf.Min(multiplier, _scoringConfig.maxStreakMultiplier);
                }
                
                return multiplier;
            }

            return 1.0f;
        }

        /// <summary>
        /// Adds score and fires events.
        /// </summary>
        private void AddScore(long score)
        {
            _currentScore += score;

            // Update ScoreData (uses int, so clamp)
            _scoreData.currentScore = CurrentScoreInt;
            _scoreData.UpdateHighScore();

            if (_currentScore > _scoreData.highScore)
            {
                OnHighScoreBeaten?.Invoke();
                EventBus.PublishHighScoreBeaten();
            }

            // Update RunController score
            if (_runController != null)
            {
                _runController.AddScore(score);
            }

            OnScoreUpdated?.Invoke(_currentScore);
            EventBus.PublishScoreUpdated(CurrentScoreInt); // EventBus uses int
        }

        /// <summary>
        /// Legacy method for compatibility (deprecated - use OnSequenceCompleted instead).
        /// </summary>
        [System.Obsolete("Use OnSequenceCompleted() instead. Timing-based scoring removed per design.")]
        public void AddPoints(int points)
        {
            AddScore(points);
        }

        /// <summary>
        /// Legacy method for compatibility (deprecated).
        /// </summary>
        [System.Obsolete("Use OnSequenceCompleted() instead. Combo-based scoring replaced with tiered streaks.")]
        public void AddComboPoints(int basePoints, int combo)
        {
            AddScore(basePoints);
        }

        /// <summary>
        /// Legacy method - timing-based scoring removed per design.
        /// </summary>
        [System.Obsolete("Timing-based scoring removed per design. No penalties for slow input.")]
        public void AddTimingScore()
        {
            // No-op - timing scoring removed
        }

        /// <summary>
        /// Resets score to zero.
        /// </summary>
        public void ResetScore()
        {
            _currentScore = 0;
            _scoreData.Reset();
            OnScoreUpdated?.Invoke(_currentScore);
            
            if (_runController != null)
            {
                _runController.AddScore(-_runController.TotalScore); // Reset run controller score
            }
        }

        /// <summary>
        /// Sets the scoring configuration.
        /// </summary>
        public void SetScoringConfig(ScoringConfig config)
        {
            _scoringConfig = config;
        }

        /// <summary>
        /// Sets the streak configuration.
        /// </summary>
        public void SetStreakConfig(StreakConfig config)
        {
            _streakConfig = config;
        }

        /// <summary>
        /// Sets the RunController reference (called when a new run starts).
        /// </summary>
        public void SetRunController(RunController runController)
        {
            _runController = runController;
            _arcadeScoreScale = 1f; // Re-applied per level by the arcade progression
            Debug.Log($"[ScoringSystem] RunController reference updated: {(runController != null ? runController.name : "null")}");
        }

        /// <summary>
        /// Sets the arcade scale from the current level and playback speed multiplier.
        /// Called by EndlessArcadeMode on every level apply, so scores stay
        /// leaderboard-fair: deeper/faster levels are always worth more per sequence.
        /// </summary>
        public void SetArcadeScoreScale(int level, float speedMultiplier)
        {
            _arcadeScoreScale = (1f + 0.15f * Mathf.Max(0, level - 1)) * Mathf.Max(1f, speedMultiplier);
            Debug.Log($"[ScoringSystem] Arcade score scale set to {_arcadeScoreScale:F2}x (level {level}, speed x{speedMultiplier:F2}).");
        }
    }
}

