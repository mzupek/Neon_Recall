using NeonRecall.Game.Config;
using NeonRecall.Game.Run;
using NeonRecall.PowerUps;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Game.Bonuses
{
    /// <summary>
    /// Manages frequent bonuses (point multipliers, extra lives, score boosts) awarded every 1-3 rounds.
    /// Uses FrequentBonusConfig for bonus type selection and weights.
    /// </summary>
    public class FrequentBonusSystem : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private FrequentBonusConfig _bonusConfig;
        [SerializeField] private GameplayFeatureFlags _featureFlags;

        [Header("System References")]
        private PowerUpManager _powerUpManager;
        private RunController _runController;

        /// <summary>
        /// Sets the bonus config (called by RoundSystem during initialization).
        /// </summary>
        public void SetBonusConfig(FrequentBonusConfig config)
        {
            _bonusConfig = config;
            Debug.Log($"[FrequentBonusSystem] Bonus config set: {(_bonusConfig != null ? _bonusConfig.name : "NULL")}");
        }

        public void SetFeatureFlags(GameplayFeatureFlags featureFlags)
        {
            _featureFlags = featureFlags;
        }

        private void Awake()
        {
            _powerUpManager = FindObjectOfType<PowerUpManager>();
            _runController = FindObjectOfType<RunController>();

            // Subscribe to round changed events (for tracking, but bonuses are triggered explicitly by RoundSystem)
            EventBus.OnRoundChanged += OnRoundChanged;

            Debug.Log("[FrequentBonusSystem] Initialized");
        }

        private void OnDestroy()
        {
            EventBus.OnRoundChanged -= OnRoundChanged;
        }

        /// <summary>
        /// Called when round changes. Checks if bonus should be awarded.
        /// </summary>
        private void OnRoundChanged(int roundNumber)
        {
            // Bonus awarding is handled by RoundSystem based on difficulty interval
            // This system will be called explicitly by RoundSystem when bonus milestone is reached
        }

        /// <summary>
        /// Awards a random bonus based on config weights.
        /// </summary>
        public void AwardRandomBonus(int roundNumber)
        {
            if (_featureFlags != null && !_featureFlags.frequentBonusesEnabled)
            {
                return;
            }

            if (_bonusConfig == null)
            {
                Debug.LogWarning("[FrequentBonusSystem] Cannot award bonus - FrequentBonusConfig is null!");
                return;
            }

            // Calculate random value for bonus selection
            float randomValue = Random.value;
            float cumulativeChance = 0f;

            // Check point multiplier chance
            cumulativeChance += _bonusConfig.pointMultiplierChance;
            if (randomValue <= cumulativeChance)
            {
                AwardPointMultiplier();
                return;
            }

            // Check extra life chance
            cumulativeChance += _bonusConfig.extraLifeChance;
            if (randomValue <= cumulativeChance)
            {
                AwardExtraLife();
                return;
            }

            // Check score boost chance (fallback)
            cumulativeChance += _bonusConfig.scoreBoostChance;
            if (randomValue <= cumulativeChance)
            {
                AwardScoreBoost();
                return;
            }

            // Fallback to score boost if no other bonus selected
            AwardScoreBoost();
        }

        /// <summary>
        /// Awards a point multiplier bonus for the next round(s).
        /// </summary>
        public void AwardPointMultiplier(float multiplier = 0f, int rounds = 1)
        {
            if (_bonusConfig == null)
            {
                Debug.LogWarning("[FrequentBonusSystem] Cannot award point multiplier - FrequentBonusConfig is null!");
                return;
            }

            // Use config multiplier if not specified
            if (multiplier <= 0f && _bonusConfig.pointMultipliers != null && _bonusConfig.pointMultipliers.Length > 0)
            {
                multiplier = _bonusConfig.pointMultipliers[Random.Range(0, _bonusConfig.pointMultipliers.Length)];
            }
            else if (multiplier <= 0f)
            {
                multiplier = 2.0f; // Default fallback
            }

            Debug.Log($"[FrequentBonusSystem] Awarded {multiplier}x Point Multiplier for {rounds} round(s)");

            // TODO: Implement point multiplier system (may need ScoringSystem integration)
            // For now, just publish the event for UI feedback
            string message = $"{multiplier}x Multiplier!";
            EventBus.PublishBonusAwarded(EventBus.BonusType.PointMultiplier, message);
        }

        /// <summary>
        /// Awards an extra life (adds to ExtraLifePowerUp inventory).
        /// </summary>
        public void AwardExtraLife()
        {
            if (_powerUpManager == null)
            {
                Debug.LogWarning("[FrequentBonusSystem] Cannot award extra life - PowerUpManager is null!");
                return;
            }

            Debug.Log("[FrequentBonusSystem] Awarded Extra Life");

            // Add extra life to inventory
            _powerUpManager.AddPowerUpToInventory(PowerUpType.ExtraLife, 1);

            string message = "+1 Life!";
            EventBus.PublishBonusAwarded(EventBus.BonusType.ExtraLife, message);
        }

        /// <summary>
        /// Awards an instant score boost.
        /// </summary>
        public void AwardScoreBoost(int points = 0)
        {
            if (_bonusConfig == null)
            {
                Debug.LogWarning("[FrequentBonusSystem] Cannot award score boost - FrequentBonusConfig is null!");
                return;
            }

            if (_runController == null)
            {
                Debug.LogWarning("[FrequentBonusSystem] Cannot award score boost - RunController is null!");
                return;
            }

            // Use config score boost amounts if not specified
            if (points <= 0 && _bonusConfig.scoreBoostAmounts != null && _bonusConfig.scoreBoostAmounts.Length > 0)
            {
                points = _bonusConfig.scoreBoostAmounts[Random.Range(0, _bonusConfig.scoreBoostAmounts.Length)];
            }
            else if (points <= 0)
            {
                points = 100; // Default fallback
            }

            Debug.Log($"[FrequentBonusSystem] Awarded {points} score boost");

            // Add score directly
            _runController.AddScore(points);

            string message = $"+{points} Points!";
            EventBus.PublishBonusAwarded(EventBus.BonusType.ScoreBoost, message);
        }
    }
}

