using UnityEngine;

namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Configuration asset for frequent bonus system.
    /// Defines bonus type chances and values for point multipliers, extra lives, and score boosts.
    /// </summary>
    [CreateAssetMenu(fileName = "FrequentBonusConfig", menuName = "Neon Recall/Config/Frequent Bonus Config")]
    public class FrequentBonusConfig : ScriptableObject
    {
        [Header("Bonus Type Chances")]
        [Tooltip("Chance of awarding a point multiplier (0-1). Should sum to ~1.0 with other chances.")]
        [Range(0f, 1f)]
        public float pointMultiplierChance = 0.4f;

        [Tooltip("Chance of awarding an extra life (0-1).")]
        [Range(0f, 1f)]
        public float extraLifeChance = 0.3f;

        [Tooltip("Chance of awarding a score boost (0-1).")]
        [Range(0f, 1f)]
        public float scoreBoostChance = 0.3f;

        [Header("Point Multiplier Values")]
        [Tooltip("Available point multiplier values (e.g., 2.0 = 2x multiplier).")]
        public float[] pointMultipliers = { 2.0f, 3.0f };

        [Header("Score Boost Values")]
        [Tooltip("Available score boost amounts (instant points added).")]
        public int[] scoreBoostAmounts = { 100, 250, 500 };

        private void OnValidate()
        {
            // Ensure positive values
            pointMultiplierChance = Mathf.Clamp01(pointMultiplierChance);
            extraLifeChance = Mathf.Clamp01(extraLifeChance);
            scoreBoostChance = Mathf.Clamp01(scoreBoostChance);

            // Ensure arrays have valid values
            if (pointMultipliers != null)
            {
                for (int i = 0; i < pointMultipliers.Length; i++)
                {
                    pointMultipliers[i] = Mathf.Max(1f, pointMultipliers[i]);
                }
            }

            if (scoreBoostAmounts != null)
            {
                for (int i = 0; i < scoreBoostAmounts.Length; i++)
                {
                    scoreBoostAmounts[i] = Mathf.Max(1, scoreBoostAmounts[i]);
                }
            }
        }
    }
}

