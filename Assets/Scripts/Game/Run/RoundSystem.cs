using NeonRecall.Game.Bonuses;
using NeonRecall.Game.Config;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Game.Run
{
    /// <summary>
    /// Universal rounds system used by both Endless Arcade and Level Progression modes.
    /// Manages round tracking, depth resets, and frequent bonus triggers.
    /// </summary>
    public class RoundSystem : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private RoundProgressionConfig _config;
        [SerializeField] private DifficultyProfile _difficultyProfile;
        [SerializeField] private FrequentBonusConfig _bonusConfig;
        [SerializeField] private GameplayFeatureFlags _featureFlags;

        private RunController _runController;
        private FrequentBonusSystem _bonusSystem;
        private int _currentRound = 0;
        private int _roundOffset = 0; // Endless-start runs begin past the campaign cap
        private int _depthsPerRound = 5;
        private int _bonusInterval = 2;
        private int _roundsSinceLastBonus = 0;
        private int _lastProcessedDepth = 0; // Track last depth to prevent multiple round completions

        // Properties
        public int CurrentRound => _currentRound + _roundOffset;
        public RoundProgressionConfig Config => _config;
        public DifficultyProfile DifficultyProfile => _difficultyProfile;

        /// <summary>
        /// Initializes the round system with config and difficulty profile.
        /// </summary>
        public void Initialize(RunController runController, RoundProgressionConfig config, DifficultyProfile difficultyProfile)
        {
            _runController = runController;
            _config = config;
            _difficultyProfile = difficultyProfile;

            if (_runController != null)
            {
                _runController.SetRoundSystem(this);
            }

            // Look up per-difficulty values from config
            if (_config != null && _difficultyProfile != null)
            {
                _depthsPerRound = _config.GetDepthsPerRound(_difficultyProfile);
                _bonusInterval = _config.GetBonusInterval(_difficultyProfile);
                Debug.Log($"[RoundSystem] Initialized - DepthsPerRound: {_depthsPerRound}, BonusInterval: {_bonusInterval}, Difficulty: {_difficultyProfile.name}");
            }
            else
            {
                Debug.LogWarning("[RoundSystem] Config or DifficultyProfile is null - using defaults");
                _depthsPerRound = 5;
                _bonusInterval = 2;
            }

            // Reset round counter (start at round 1, not 0)
            _currentRound = 1;
            _roundOffset = 0;
            _roundsSinceLastBonus = 0;
            _lastProcessedDepth = 0;

            // Find or create FrequentBonusSystem
            _bonusSystem = FindObjectOfType<FrequentBonusSystem>();
            if (_bonusSystem == null && _bonusConfig != null)
            {
                GameObject bonusSystemObj = new GameObject("FrequentBonusSystem");
                _bonusSystem = bonusSystemObj.AddComponent<FrequentBonusSystem>();
                Debug.Log("[RoundSystem] Created FrequentBonusSystem");
            }

            // Set bonus config if available
            if (_bonusSystem != null && _bonusConfig != null)
            {
                _bonusSystem.SetBonusConfig(_bonusConfig);
            }

            // Subscribe to depth changes
            EventBus.OnDepthChanged += OnDepthChanged;

            // Publish initial round event so UI displays correctly from the start
            EventBus.PublishRoundChanged(CurrentRound);

            Debug.Log($"[RoundSystem] Initialized for mode: {(_runController != null ? _runController.Mode.ToString() : "Unknown")}, starting at round {_currentRound}");
        }

        public void SetFeatureFlags(GameplayFeatureFlags featureFlags)
        {
            _featureFlags = featureFlags;
        }

        /// <summary>
        /// Offsets every published round number (round 1 becomes 1 + offset).
        /// Used by unlocked-ENDLESS runs that start past the campaign cap, so the
        /// HUD, progression, and rewards all agree on the effective level number.
        /// Re-publishes the round so already-initialized UI picks up the offset.
        /// </summary>
        public void SetRoundOffset(int offset)
        {
            _roundOffset = Mathf.Max(0, offset);
            EventBus.PublishRoundChanged(CurrentRound);
            Debug.Log($"[RoundSystem] Round offset set to {_roundOffset} (current round now {CurrentRound}).");
        }

        private void OnDestroy()
        {
            EventBus.OnDepthChanged -= OnDepthChanged;
        }

        /// <summary>
        /// Called when depth changes. Checks if round should complete.
        /// Handles cases where patternLengthIncrement > 1 might cause depth to jump past threshold.
        /// </summary>
        private void OnDepthChanged(int depth)
        {
            if (_runController == null || _config == null || _difficultyProfile == null)
                return;

            // Skip if this is the same depth we already processed (prevents duplicate processing)
            if (depth == _lastProcessedDepth)
            {
                return;
            }

            // Check if round should complete (when depth reaches or exceeds the threshold)
            // Handle case where depth might jump from below threshold to above threshold in one increment
            if (depth >= _depthsPerRound)
            {
                // Only complete round if we haven't already processed this threshold crossing
                // This prevents multiple round completions when depth jumps past threshold
                if (_lastProcessedDepth < _depthsPerRound)
                {
                    Debug.Log($"[RoundSystem] Depth crossed threshold: {_lastProcessedDepth} → {depth} (threshold: {_depthsPerRound})");
                    CompleteRound();
                    _lastProcessedDepth = depth;
                }
                else
                {
                    // Depth is already above threshold (shouldn't happen after reset, but handle gracefully)
                    Debug.LogWarning($"[RoundSystem] Depth {depth} is above threshold {_depthsPerRound} but round already completed. This may indicate a bug.");
                }
            }
            else
            {
                // Depth is below threshold, just track it
                _lastProcessedDepth = depth;
            }
        }

        /// <summary>
        /// Completes the current round: resets depth, increments round, triggers bonuses.
        /// </summary>
        private void CompleteRound()
        {
            if (_runController == null)
            {
                Debug.LogWarning("[RoundSystem] Cannot complete round - RunController is null");
                return;
            }

            int completedRound = CurrentRound;
            Debug.Log($"[RoundSystem] Round {completedRound} complete (depth reached {_depthsPerRound})");

            // Increment round FIRST (before resetting depth, so events fire in correct order)
            _currentRound++;
            _roundsSinceLastBonus++;

            Debug.Log($"[RoundSystem] Round incremented to {CurrentRound}");

            // Publish round changed event (before depth reset so subscribers see correct round)
            EventBus.PublishRoundChanged(CurrentRound);

            // Reset depth to 1 AFTER round increment
            _runController.ResetDepth();
            
            // Reset tracking so we can detect the next threshold crossing
            _lastProcessedDepth = 0;

            // Check for bonus milestone
            bool bonusesEnabled = _featureFlags == null || _featureFlags.frequentBonusesEnabled;
            if (bonusesEnabled && _roundsSinceLastBonus >= _bonusInterval)
            {
                _roundsSinceLastBonus = 0;
                
                // Award bonus if bonus system is available
                if (_bonusSystem != null)
                {
                    _bonusSystem.AwardRandomBonus(CurrentRound);
                    Debug.Log($"[RoundSystem] Bonus milestone reached at round {CurrentRound} - bonus awarded");
                }
                else
                {
                    Debug.LogWarning($"[RoundSystem] Bonus milestone reached at round {CurrentRound} but FrequentBonusSystem is null!");
                }
            }

            // Power-up milestones are handled by PowerUpRewardSystem (subscribed to OnRoundChanged)
        }

        /// <summary>
        /// Returns depths per round for current difficulty.
        /// </summary>
        public int GetDepthsPerRound()
        {
            return _depthsPerRound;
        }

        /// <summary>
        /// Overrides the meter target for the current level (Endless Arcade progression
        /// sets a per-level target that replaces the config's per-difficulty value).
        /// </summary>
        public void SetDepthsPerRound(int depthsPerRound)
        {
            _depthsPerRound = Mathf.Max(1, depthsPerRound);
            Debug.Log($"[RoundSystem] DepthsPerRound overridden to {_depthsPerRound}.");
        }

        /// <summary>
        /// Returns bonus interval for current difficulty.
        /// </summary>
        public int GetBonusInterval()
        {
            return _bonusInterval;
        }

        /// <summary>
        /// Resets the round counter to 1 (start of first round).
        /// </summary>
        public void Reset()
        {
            _currentRound = 1;
            _roundsSinceLastBonus = 0;
            _lastProcessedDepth = 0;
            // Publish reset event so UI updates
            EventBus.PublishRoundChanged(CurrentRound);
            Debug.Log("[RoundSystem] Round counter reset to 1");
        }
    }
}

