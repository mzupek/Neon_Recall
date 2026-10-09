using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Configuration for power-up rewards and collection mechanics.
    /// Defines milestone rewards, level completion rewards, and pickup spawn chances.
    /// </summary>
    [CreateAssetMenu(fileName = "PowerUpRewardConfig", menuName = "Neon Recall/PowerUps/Power Up Reward Config")]
    public class PowerUpRewardConfig : ScriptableObject
    {
        [System.Serializable]
        public class MilestoneReward
        {
            [Tooltip("Depth milestone (e.g., 5, 10, 15, 20).")]
            public int depth = 5;
            
            [Tooltip("Power-up type to unlock and reward at this milestone.")]
            public PowerUpType powerUpType = PowerUpType.Reveal;
        }

        [System.Serializable]
        public class LevelReward
        {
            [Tooltip("Level index (0-based) that triggers this reward.")]
            public int levelIndex = 0;
            
            [Tooltip("Power-up type to reward for completing this level.")]
            public PowerUpType powerUpType = PowerUpType.Reveal;
            
            [Tooltip("Chance (0-1) that this reward is given. 1.0 = always, 0.5 = 50% chance.")]
            [Range(0f, 1f)]
            public float rewardChance = 1.0f;
        }

        [Header("Milestone Rewards")]
        [Tooltip("Depth milestones that unlock and reward power-ups.")]
        [SerializeField] private List<MilestoneReward> _depthMilestones = new List<MilestoneReward>();

        [Header("Level Completion Rewards")]
        [Tooltip("Rewards for completing specific levels in Guided Level Progression mode.")]
        [SerializeField] private List<LevelReward> _levelRewards = new List<LevelReward>();
        
        [Tooltip("Chance (0-1) to reward a random power-up when completing any level (if no specific level reward).")]
        [Range(0f, 1f)]
        [SerializeField] private float _levelCompletionRewardChance = 0.1f; // 10% chance

        [Header("Round Completion Rewards")]
        [Tooltip("Chance (0-1) to reward a random power-up after completing a round.")]
        [Range(0f, 1f)]
        [SerializeField] private float _roundCompletionRewardChance = 0.05f; // 5% chance

        [Header("Visual Pickup Spawning")]
        [Tooltip("Chance (0-1) to spawn a visual pickup after completing a round.")]
        [Range(0f, 1f)]
        [SerializeField] private float _visualPickupSpawnChance = 0.03f; // 3% chance
        
        [Tooltip("Maximum number of visual pickups on screen at once.")]
        [SerializeField] private int _maxConcurrentPickups = 1;
        
        [Tooltip("Lifetime of visual pickups in seconds (despawns if not collected).")]
        [SerializeField] private float _pickupLifetime = 10f;

        [Header("Random Reward Pool")]
        [Tooltip("Pool of power-up types for random rewards (only unlocked power-ups are selected).")]
        [SerializeField] private List<PowerUpType> _randomRewardPool = new List<PowerUpType>();

        public List<MilestoneReward> DepthMilestones => _depthMilestones;
        public List<LevelReward> LevelRewards => _levelRewards;
        public float LevelCompletionRewardChance => _levelCompletionRewardChance;
        public float RoundCompletionRewardChance => _roundCompletionRewardChance;
        public float VisualPickupSpawnChance => _visualPickupSpawnChance;
        public int MaxConcurrentPickups => _maxConcurrentPickups;
        public float PickupLifetime => _pickupLifetime;
        public List<PowerUpType> RandomRewardPool => _randomRewardPool;

        private void OnValidate()
        {
            // Ensure positive values
            _levelCompletionRewardChance = Mathf.Clamp01(_levelCompletionRewardChance);
            _roundCompletionRewardChance = Mathf.Clamp01(_roundCompletionRewardChance);
            _visualPickupSpawnChance = Mathf.Clamp01(_visualPickupSpawnChance);
            _maxConcurrentPickups = Mathf.Max(1, _maxConcurrentPickups);
            _pickupLifetime = Mathf.Max(1f, _pickupLifetime);

            // Validate milestone depths are positive
            foreach (var milestone in _depthMilestones)
            {
                milestone.depth = Mathf.Max(1, milestone.depth);
            }

            // Validate level indices are non-negative
            foreach (var levelReward in _levelRewards)
            {
                levelReward.levelIndex = Mathf.Max(0, levelReward.levelIndex);
                levelReward.rewardChance = Mathf.Clamp01(levelReward.rewardChance);
            }
        }
    }
}

