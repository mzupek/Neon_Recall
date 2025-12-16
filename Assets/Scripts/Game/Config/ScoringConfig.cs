using UnityEngine;

namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Optional configuration for fine-tuning scoring formula parameters.
    /// Allows designers to adjust scoring without code changes.
    /// </summary>
    [CreateAssetMenu(fileName = "ScoringConfig", menuName = "Neon Recall/Config/Scoring Config")]
    public class ScoringConfig : ScriptableObject
    {
        [Header("Base Scoring")]
        [Tooltip("Base score per pattern completion.")]
        public int baseScorePerPattern = 100;
        
        [Tooltip("Score multiplier per depth level.")]
        public int depthScoreMultiplier = 10;

        [Header("Streak Configuration")]
        [Tooltip("Streak milestone thresholds for tier multipliers.")]
        public int[] streakTiers = { 5, 10, 20, 50 };
        
        [Tooltip("Multipliers at each streak tier (must match streakTiers length).")]
        public float[] streakMultipliers = { 1.2f, 1.5f, 2.0f, 3.0f };
        
        [Tooltip("Maximum cap on streak multiplier.")]
        public float maxStreakMultiplier = 3.0f;

        [Header("Difficulty Multiplier")]
        [Tooltip("Score multiplier for Easy difficulty.")]
        public float difficultyMultiplierEasy = 0.8f;
        
        [Tooltip("Score multiplier for Normal difficulty.")]
        public float difficultyMultiplierNormal = 1.0f;
        
        [Tooltip("Score multiplier for Hard difficulty.")]
        public float difficultyMultiplierHard = 1.5f;

        private void OnValidate()
        {
            // Ensure arrays match length
            if (streakTiers != null && streakMultipliers != null)
            {
                if (streakTiers.Length != streakMultipliers.Length)
                {
                    Debug.LogWarning($"[ScoringConfig] streakTiers length ({streakTiers.Length}) does not match streakMultipliers length ({streakMultipliers.Length}).");
                }
            }
            
            // Ensure positive values
            baseScorePerPattern = Mathf.Max(1, baseScorePerPattern);
            depthScoreMultiplier = Mathf.Max(0, depthScoreMultiplier);
            maxStreakMultiplier = Mathf.Max(1f, maxStreakMultiplier);
            
            // Ensure multipliers are positive
            if (streakMultipliers != null)
            {
                for (int i = 0; i < streakMultipliers.Length; i++)
                {
                    streakMultipliers[i] = Mathf.Max(1f, streakMultipliers[i]);
                }
            }
        }
    }
}

