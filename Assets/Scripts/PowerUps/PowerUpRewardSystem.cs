using NeonRecall.Game.Audio;
using NeonRecall.Game.Config;
using NeonRecall.Progression;
using NeonRecall.Utilities;
using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Centralized system for handling all power-up rewards.
    /// Integrates with PowerUpManager and ProgressionManager to unlock and reward power-ups.
    /// </summary>
    public class PowerUpRewardSystem : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private PowerUpRewardConfig _rewardConfig;
        [SerializeField] private RoundProgressionConfig _roundProgressionConfig;

        [Header("System References")]
        [SerializeField]         private PowerUpManager _powerUpManager;
        [SerializeField] private ProgressionManager _progressionManager;
        private Game.Pattern.PatternManager _patternManager;

        // Track which milestones have been rewarded (to avoid duplicate rewards)
        private HashSet<int> _rewardedMilestones = new HashSet<int>(); // Depth milestones (deprecated, kept for backward compatibility)
        private HashSet<int> _rewardedRoundMilestones = new HashSet<int>(); // Level grants (fixed levels per world)
        private HashSet<int> _rewardedLevels = new HashSet<int>();

        // Fixed level grants: levels 2, 4 and 6 of every 6-level world award the next
        // power-up from the trimmed loadout (Undo/Predict are retired).
        private const int LevelsPerWorld = 6;
        private static readonly int[] GrantLevelsInWorld = { 2, 4, 6 };
        private static readonly PowerUpType[] LoadoutCycle =
        {
            PowerUpType.Reveal,
            PowerUpType.SlowMo,
            PowerUpType.Skip,
            PowerUpType.ExtraLife // Energy refill (+50 energy)
        };

        public event System.Action<PowerUpType> OnPowerUpRewarded;
        public event System.Action<PowerUpType> OnPowerUpUnlockedAndRewarded;

        private void Awake()
        {
            Debug.Log("[PowerUpRewardSystem] ===== AWAKE START =====");
            
            if (_powerUpManager == null)
                _powerUpManager = FindObjectOfType<PowerUpManager>();

            if (_progressionManager == null)
                _progressionManager = FindObjectOfType<ProgressionManager>();

            if (_patternManager == null)
                _patternManager = FindObjectOfType<Game.Pattern.PatternManager>();

            // Debug initialization
            Debug.Log($"[PowerUpRewardSystem] Awake - PowerUpManager: {(_powerUpManager != null ? "Found" : "NULL")}, " +
                     $"ProgressionManager: {(_progressionManager != null ? "Found" : "NULL")}, " +
                     $"RewardConfig: {(_rewardConfig != null ? _rewardConfig.name : "NULL")}");
            
            // Subscribe to events. Depth milestones and random round-completion rewards
            // are retired: power-ups are granted at fixed levels of each world only.
            EventBus.OnLevelConfigCompleted += OnLevelConfigCompleted;
            EventBus.OnRoundChanged += OnRoundChanged; // Fixed level grants (primary system)
            
            // Subscribe to run started to reset milestone tracking
            EventBus.OnRunStarted += OnRunStarted;
            
            Debug.Log("[PowerUpRewardSystem] ===== AWAKE COMPLETE - Subscribed to events =====");
        }

        private void OnDestroy()
        {
            EventBus.OnLevelConfigCompleted -= OnLevelConfigCompleted;
            EventBus.OnRoundChanged -= OnRoundChanged;
            EventBus.OnRunStarted -= OnRunStarted;
        }
        
        /// <summary>
        /// Called when a run starts - reset milestone tracking for new run.
        /// </summary>
        private void OnRunStarted(Game.Run.RunController runController)
        {
            Debug.Log("[PowerUpRewardSystem] Run started - resetting milestone tracking");
            ResetRewardTracking();
        }

        /// <summary>
        /// Called when the level changes - check fixed level grants.
        /// </summary>
        private void OnRoundChanged(int roundNumber)
        {
            Debug.Log($"[PowerUpRewardSystem] Level changed to {roundNumber} - checking fixed level grants");
            CheckRoundMilestoneReward(roundNumber);
        }

        /// <summary>
        /// Called when a level is completed - reward level completion.
        /// </summary>
        private void OnLevelConfigCompleted(LevelConfig level)
        {
            if (level == null || _rewardConfig == null) return;

            RewardLevelCompletion(level);
        }

        /// <summary>
        /// Rewards power-up for level completion.
        /// </summary>
        public void RewardLevelCompletion(LevelConfig level)
        {
            if (level == null || _powerUpManager == null) return;

            int levelIndex = level.levelIndex;
            float rewardChance = _rewardConfig != null ? _rewardConfig.LevelCompletionRewardChance : 0.1f; // Default 10%

            // Check for specific level reward (if config exists)
            if (_rewardConfig != null && _rewardConfig.LevelRewards != null)
            {
                foreach (var levelReward in _rewardConfig.LevelRewards)
                {
                    if (levelReward.levelIndex == levelIndex && !_rewardedLevels.Contains(levelIndex))
                    {
                        // Check reward chance
                        if (Random.value <= levelReward.rewardChance)
                        {
                            RewardPowerUp(levelReward.powerUpType, unlockIfNeeded: true);
                            _rewardedLevels.Add(levelIndex);
                            Debug.Log($"[PowerUpRewardSystem] Level reward: Level {levelIndex} → {levelReward.powerUpType}");
                            return;
                        }
                    }
                }
            }

            // Generic level completion reward (random chance)
            if (Random.value <= rewardChance)
            {
                PowerUpType randomPowerUp = GetRandomUnlockedPowerUp();
                if (randomPowerUp != PowerUpType.Shield) // Shield is default fallback
                {
                    RewardPowerUp(randomPowerUp, unlockIfNeeded: false);
                    Debug.Log($"[PowerUpRewardSystem] Random level completion reward: {randomPowerUp}");
                }
            }
        }

        /// <summary>
        /// Tries to reward a power-up after round completion (random chance).
        /// </summary>
        public void TryRoundCompletionReward()
        {
            if (_powerUpManager == null) return;

            float rewardChance = _rewardConfig != null ? _rewardConfig.RoundCompletionRewardChance : 0.05f; // Default 5%

            if (Random.value <= rewardChance)
            {
                PowerUpType randomPowerUp = GetRandomUnlockedPowerUp();
                if (randomPowerUp != PowerUpType.Shield) // Shield is default fallback
                {
                    RewardPowerUp(randomPowerUp, unlockIfNeeded: false);
                    Debug.Log($"[PowerUpRewardSystem] Random round completion reward: {randomPowerUp}");
                }
            }
        }

        /// <summary>
        /// Core reward logic - unlocks (if needed) and adds power-up to inventory.
        /// </summary>
        public void RewardPowerUp(PowerUpType powerUpType, bool unlockIfNeeded = true)
        {
            Debug.Log($"[PowerUpRewardSystem] ===== RewardPowerUp CALLED: {powerUpType}, unlockIfNeeded={unlockIfNeeded} =====");
            
            if (_powerUpManager == null)
            {
                Debug.LogError("[PowerUpRewardSystem] ✗ Cannot reward - PowerUpManager is NULL!");
                return;
            }

            // Unlock power-up if needed
            bool wasUnlocked = false;
            if (unlockIfNeeded && _progressionManager != null)
            {
                bool isAlreadyUnlocked = _progressionManager.IsPowerUpUnlocked(powerUpType);
                Debug.Log($"[PowerUpRewardSystem] Unlock check - Already unlocked: {isAlreadyUnlocked}");
                
                if (!isAlreadyUnlocked)
                {
                    _progressionManager.UnlockPowerUp(powerUpType);
                    wasUnlocked = true;
                    
                    // Play sound effect for power-up unlock
                    if (AudioManager.Instance != null)
                    {
                        AudioManager.Instance.PlayFX(); // Uses default FX clip
                        Debug.Log($"[PowerUpRewardSystem] Played unlock sound FX for {powerUpType}");
                    }
                    
                    OnPowerUpUnlockedAndRewarded?.Invoke(powerUpType);
                    Debug.Log($"[PowerUpRewardSystem] Published OnPowerUpUnlockedAndRewarded event for {powerUpType}. Subscribers: {OnPowerUpUnlockedAndRewarded?.GetInvocationList().Length ?? 0}");
                    // Also publish to EventBus for decoupled access
                    Utilities.EventBus.PublishPowerUpUnlockedAndRewarded(powerUpType);
                    Debug.Log($"[PowerUpRewardSystem] ✓ Unlocked and rewarded: {powerUpType}");
                }
                else
                {
                    Debug.Log($"[PowerUpRewardSystem] Power-up already unlocked: {powerUpType}");
                }
            }

            // Add to inventory (only if unlocked, or if unlockIfNeeded is false)
            bool isUnlocked = _progressionManager == null || _progressionManager.IsPowerUpUnlocked(powerUpType);
            Debug.Log($"[PowerUpRewardSystem] Inventory check - isUnlocked: {isUnlocked}, unlockIfNeeded: {unlockIfNeeded}");
            
            if (isUnlocked || !unlockIfNeeded)
            {
                Debug.Log($"[PowerUpRewardSystem] Calling AddPowerUpToInventory({powerUpType}, 1)");
                _powerUpManager.AddPowerUpToInventory(powerUpType, 1);
                
                // Play sound effect for power-up reward
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayFX(); // Uses default FX clip
                    Debug.Log($"[PowerUpRewardSystem] Played reward sound FX for {powerUpType}");
                }
                else
                {
                    Debug.LogWarning("[PowerUpRewardSystem] AudioManager.Instance is NULL - cannot play reward sound FX");
                }
                
                OnPowerUpRewarded?.Invoke(powerUpType);
                Debug.Log($"[PowerUpRewardSystem] Published OnPowerUpRewarded event for {powerUpType}. Subscribers: {OnPowerUpRewarded?.GetInvocationList().Length ?? 0}");
                // Also publish to EventBus for decoupled access
                Utilities.EventBus.PublishPowerUpRewarded(powerUpType);
                
                if (!wasUnlocked)
                {
                    Debug.Log($"[PowerUpRewardSystem] ✓ Rewarded (already unlocked): {powerUpType}");
                }
            }
            else
            {
                Debug.LogWarning($"[PowerUpRewardSystem] ✗ Cannot reward {powerUpType} - not unlocked and unlockIfNeeded is true.");
                
            }
        }

        /// <summary>
        /// Gets a random power-up from the unlocked pool.
        /// </summary>
        private PowerUpType GetRandomUnlockedPowerUp()
        {
            // Default pool if no config (the trimmed 4-power-up loadout)
            List<PowerUpType> defaultPool = new List<PowerUpType>(LoadoutCycle);

            List<PowerUpType> rewardPool = defaultPool;
            if (_rewardConfig != null && _rewardConfig.RandomRewardPool != null && _rewardConfig.RandomRewardPool.Count > 0)
            {
                rewardPool = _rewardConfig.RandomRewardPool;
            }

            // Filter to only unlocked power-ups
            List<PowerUpType> unlockedPool = new List<PowerUpType>();
            foreach (var powerUpType in rewardPool)
            {
                if (_progressionManager == null || _progressionManager.IsPowerUpUnlocked(powerUpType))
                {
                    unlockedPool.Add(powerUpType);
                }
            }

            if (unlockedPool.Count == 0)
            {
                // No unlocked power-ups - return first one from pool (will unlock when rewarded)
                return rewardPool[0];
            }

            // Return random unlocked power-up
            return unlockedPool[Random.Range(0, unlockedPool.Count)];
        }

        /// <summary>
        /// Fixed level grants: levels 2, 4 and 6 of every 6-level world award the next
        /// power-up from the trimmed loadout (Reveal, SlowMo, Skip, Energy Refill).
        /// Deterministic per level, so a given level always grants the same power-up.
        /// </summary>
        public void CheckRoundMilestoneReward(int roundNumber)
        {
            if (_powerUpManager == null)
            {
                Debug.LogWarning("[PowerUpRewardSystem] Cannot check level grants - PowerUpManager is null!");
                return;
            }

            if (roundNumber < 1)
            {
                return;
            }

            int levelInWorld = ((roundNumber - 1) % LevelsPerWorld) + 1;
            int grantPosition = System.Array.IndexOf(GrantLevelsInWorld, levelInWorld);
            if (grantPosition < 0)
            {
                return; // Not a grant level
            }

            if (_rewardedRoundMilestones.Contains(roundNumber))
            {
                Debug.Log($"[PowerUpRewardSystem] Level {roundNumber} grant already rewarded, skipping.");
                return;
            }

            // Cycle deterministically through the loadout across all grant levels
            int worldIndex = (roundNumber - 1) / LevelsPerWorld;
            int grantIndex = worldIndex * GrantLevelsInWorld.Length + grantPosition;
            PowerUpType powerUpType = LoadoutCycle[grantIndex % LoadoutCycle.Length];

            RewardPowerUp(powerUpType, unlockIfNeeded: true);
            _rewardedRoundMilestones.Add(roundNumber);

            Debug.Log($"[PowerUpRewardSystem] ✓ Fixed level grant: Level {roundNumber} → {powerUpType}");
        }

        /// <summary>
        /// Resets reward tracking (for testing or new runs).
        /// </summary>
        public void ResetRewardTracking()
        {
            _rewardedMilestones.Clear();
            _rewardedRoundMilestones.Clear();
            _rewardedLevels.Clear();
            Debug.Log("[PowerUpRewardSystem] Reward tracking reset.");
        }
    }
}

