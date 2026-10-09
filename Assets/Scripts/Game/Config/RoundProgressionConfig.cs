using UnityEngine;

namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Centralized configuration for round-based progression system.
    /// Configures depths per round, power-up milestones, bonus intervals, and level progression defaults.
    /// All values editable in Unity Inspector for easy balancing.
    /// </summary>
    [CreateAssetMenu(fileName = "RoundProgressionConfig", menuName = "Neon Recall/Config/Round Progression Config")]
    public class RoundProgressionConfig : ScriptableObject
    {
        [Header("Depths Per Round (Per-Difficulty)")]
        [Tooltip("Depths required to complete a round on Easy difficulty. Round completes when depth reaches this value.")]
        public int easyDepthsPerRound = 4;
        
        [Tooltip("Depths required to complete a round on Normal difficulty. Round completes when depth reaches this value.")]
        public int normalDepthsPerRound = 5;
        
        [Tooltip("Depths required to complete a round on Hard difficulty. Round completes when depth reaches this value.")]
        public int hardDepthsPerRound = 6;

        [Header("Power-Up Milestones")]
        [Tooltip("Every X rounds = Power-up reward (e.g., 5 = power-ups at rounds 5, 10, 15, 20...)")]
        public int powerUpMilestoneInterval = 5;

        [Header("Bonus Milestones (Difficulty-Based)")]
        [Tooltip("Bonus frequency for Easy difficulty (rounds between bonuses).")]
        public int easyBonusInterval = 3;
        
        [Tooltip("Bonus frequency for Normal difficulty (rounds between bonuses).")]
        public int normalBonusInterval = 2;
        
        [Tooltip("Bonus frequency for Hard difficulty (rounds between bonuses).")]
        public int hardBonusInterval = 1;

        [Header("Level Progression Defaults")]
        [Tooltip("Default rounds required to complete a level (can be overridden by LevelConfig.goalValue when goalType = CompleteRounds).")]
        public int defaultRoundsPerLevel = 3;

        [Header("Streak Behavior")]
        [Tooltip("If true, streak resets when round completes. If false, streak persists across rounds (only resets on failure).")]
        public bool resetStreakPerRound = false;

        /// <summary>
        /// Returns depths per round based on difficulty profile.
        /// </summary>
        public int GetDepthsPerRound(DifficultyProfile profile)
        {
            if (profile == null)
            {
                Debug.LogWarning("[RoundProgressionConfig] Profile is null, defaulting to Normal depths per round.");
                return normalDepthsPerRound;
            }

            // Try to match by name first (most reliable)
            string profileName = profile.name.ToLower();
            if (profileName.Contains("easy"))
            {
                return easyDepthsPerRound;
            }
            else if (profileName.Contains("hard"))
            {
                return hardDepthsPerRound;
            }
            else if (profileName.Contains("normal"))
            {
                return normalDepthsPerRound;
            }

            // Fallback: Use grid size as indicator (Easy=4, Normal=5, Hard=6)
            if (profile.gridSize <= 4)
            {
                return easyDepthsPerRound;
            }
            else if (profile.gridSize >= 6)
            {
                return hardDepthsPerRound;
            }
            else
            {
                return normalDepthsPerRound;
            }
        }

        /// <summary>
        /// Returns bonus interval based on difficulty profile.
        /// </summary>
        public int GetBonusInterval(DifficultyProfile profile)
        {
            if (profile == null)
            {
                Debug.LogWarning("[RoundProgressionConfig] Profile is null, defaulting to Normal bonus interval.");
                return normalBonusInterval;
            }

            // Try to match by name first
            string profileName = profile.name.ToLower();
            if (profileName.Contains("easy"))
            {
                return easyBonusInterval;
            }
            else if (profileName.Contains("hard"))
            {
                return hardBonusInterval;
            }
            else if (profileName.Contains("normal"))
            {
                return normalBonusInterval;
            }

            // Fallback: Use grid size as indicator
            if (profile.gridSize <= 4)
            {
                return easyBonusInterval;
            }
            else if (profile.gridSize >= 6)
            {
                return hardBonusInterval;
            }
            else
            {
                return normalBonusInterval;
            }
        }

        private void OnValidate()
        {
            // Ensure positive values
            easyDepthsPerRound = Mathf.Max(1, easyDepthsPerRound);
            normalDepthsPerRound = Mathf.Max(1, normalDepthsPerRound);
            hardDepthsPerRound = Mathf.Max(1, hardDepthsPerRound);
            
            powerUpMilestoneInterval = Mathf.Max(1, powerUpMilestoneInterval);
            
            easyBonusInterval = Mathf.Max(1, easyBonusInterval);
            normalBonusInterval = Mathf.Max(1, normalBonusInterval);
            hardBonusInterval = Mathf.Max(1, hardBonusInterval);
            
            defaultRoundsPerLevel = Mathf.Max(1, defaultRoundsPerLevel);
        }
    }
}

