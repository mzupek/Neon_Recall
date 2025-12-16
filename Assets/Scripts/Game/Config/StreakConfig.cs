using UnityEngine;

namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Optional configuration for fine-tuning streak tier thresholds and bonuses.
    /// Allows designers to adjust streak mechanics without code changes.
    /// </summary>
    [CreateAssetMenu(fileName = "StreakConfig", menuName = "Neon Recall/Config/Streak Config")]
    public class StreakConfig : ScriptableObject
    {
        [Header("Streak Tiers")]
        [Tooltip("Streak thresholds for each tier.")]
        public int[] tierThresholds = { 5, 10, 20, 50, 100 };
        
        [Tooltip("Multipliers at each tier (must match tierThresholds length).")]
        public float[] tierMultipliers = { 1.1f, 1.3f, 1.6f, 2.0f, 2.5f };
        
        [Tooltip("Maximum streak value (prevents overflow).")]
        public int maxStreakCap = 100;

        private void OnValidate()
        {
            // Ensure arrays match length
            if (tierThresholds != null && tierMultipliers != null)
            {
                if (tierThresholds.Length != tierMultipliers.Length)
                {
                    Debug.LogWarning($"[StreakConfig] tierThresholds length ({tierThresholds.Length}) does not match tierMultipliers length ({tierMultipliers.Length}).");
                }
            }
            
            // Ensure positive values
            maxStreakCap = Mathf.Max(1, maxStreakCap);
            
            // Ensure multipliers are positive
            if (tierMultipliers != null)
            {
                for (int i = 0; i < tierMultipliers.Length; i++)
                {
                    tierMultipliers[i] = Mathf.Max(1f, tierMultipliers[i]);
                }
            }
        }
    }
}

