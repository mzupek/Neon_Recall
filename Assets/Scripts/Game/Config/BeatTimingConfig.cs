using UnityEngine;

namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Configuration for beat-timing windows and scoring.
    /// Defines Perfect/Great/Off windows and per-difficulty adjustments.
    /// </summary>
    [CreateAssetMenu(fileName = "BeatTimingConfig", menuName = "Neon Recall/Config/Beat Timing Config")]
    public class BeatTimingConfig : ScriptableObject
    {
        [Header("Base Timing Windows")]
        [Tooltip("Perfect window in seconds (e.g., ±0.06 = ±60ms)")]
        [Range(0.02f, 0.15f)]
        public float perfectWindow = 0.06f;
        
        [Tooltip("Great window in seconds (e.g., ±0.12 = ±120ms)")]
        [Range(0.05f, 0.25f)]
        public float greatWindow = 0.12f;

        [Header("Scoring Bonuses")]
        [Tooltip("Score multiplier for Perfect timing")]
        [Range(1f, 3f)]
        public float perfectMultiplier = 1.5f;
        
        [Tooltip("Score multiplier for Great timing")]
        [Range(1f, 2f)]
        public float greatMultiplier = 1.2f;
        
        [Tooltip("Score multiplier for Off timing (no bonus)")]
        [Range(0.5f, 1f)]
        public float offMultiplier = 1f;

        [Header("Streak & Combo")]
        [Tooltip("Number of consecutive Perfects to build 'locked in' combo")]
        [Range(3, 10)]
        public int perfectStreakThreshold = 5;
        
        [Tooltip("Score bonus multiplier when locked in (consecutive Perfects)")]
        [Range(1f, 3f)]
        public float lockedInMultiplier = 2f;

        [Header("Difficulty Adjustments")]
        [Tooltip("Easy mode timing relaxation (multiplies windows by this amount, e.g., 1.5 = 50% more lenient)")]
        [Range(1f, 2f)]
        public float easyRelaxation = 1.5f;
        
        [Tooltip("Hard mode timing strictness (multiplies windows by this amount, e.g., 0.75 = 25% stricter)")]
        [Range(0.5f, 1f)]
        public float hardStrictness = 0.75f;

        [Header("Calibration")]
        [Tooltip("Global audio latency compensation in seconds (positive = delay, negative = advance). Saved in PlayerPrefs.")]
        [Range(-0.2f, 0.2f)]
        public float globalLatencyOffset = 0f;

        /// <summary>
        /// Gets the perfect window adjusted for difficulty.
        /// </summary>
        public float GetPerfectWindow(DifficultyProfile difficulty)
        {
            return perfectWindow * GetDifficultyMultiplier(difficulty);
        }

        /// <summary>
        /// Gets the great window adjusted for difficulty.
        /// </summary>
        public float GetGreatWindow(DifficultyProfile difficulty)
        {
            return greatWindow * GetDifficultyMultiplier(difficulty);
        }

        private float GetDifficultyMultiplier(DifficultyProfile difficulty)
        {
            if (difficulty == null) return 1f;

            // Use scoreMultiplier as proxy for difficulty level
            if (difficulty.scoreMultiplier <= 0.9f) // Easy
                return easyRelaxation;
            else if (difficulty.scoreMultiplier >= 1.5f) // Hard
                return hardStrictness;
            else // Normal
                return 1f;
        }

        private void OnValidate()
        {
            // Ensure great window is larger than perfect window
            if (greatWindow < perfectWindow)
            {
                greatWindow = perfectWindow + 0.02f;
            }
        }
    }
}
