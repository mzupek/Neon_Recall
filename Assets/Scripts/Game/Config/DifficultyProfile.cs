using UnityEngine;

namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Data-driven configuration for endless arcade mode difficulty.
    /// All values tunable via asset editor. Locked at run start.
    /// </summary>
    [CreateAssetMenu(fileName = "DifficultyProfile", menuName = "Neon Recall/Config/Difficulty Profile")]
    public class DifficultyProfile : ScriptableObject
    {
        [Header("Grid Configuration")]
        [Tooltip("Grid size (3-9). Tiles will resize to fill fixed board container.")]
        public int gridSize = 9;

        [Header("Pattern Configuration")]
        [Tooltip("Initial pattern length when run starts.")]
        public int initialPatternLength = 3;
        
        [Tooltip("How many tiles to add per round.")]
        public int patternLengthIncrement = 1;
        
        [Tooltip("Base playback speed multiplier. Consider renaming to playbackDelayBase or playbackSpeedMultiplier for clarity.")]
        public float playbackSpeedBase = 1.0f;
        
        [Tooltip("Speed scaling curve by depth. X-axis = depth, Y-axis = speed multiplier.")]
        public AnimationCurve playbackSpeedCurve;

        [Header("Visual Assistance - Path Visualizer")]
        [Tooltip("Minimum pattern length before path visualizer activates (shows connection lines between tiles). Easy=4, Normal=5, Hard=6 recommended.")]
        public int recallTraceMinPatternLength = 5;

        [Header("HUD Configuration")]
        [Tooltip("HUD feedback intensity (0-1). Scales HUD alpha.")]
        [Range(0f, 1f)]
        public float hudIntensity = 1.0f;

        [Header("Mistake Tolerance")]
        [Tooltip("NOT CURRENTLY USED - Missing always causes game over. Power-ups can forgive mistakes. Reserved for future use.")]
        public int mistakeTolerance = 0;

        [Header("Scoring")]
        [Tooltip("Difficulty-based score multiplier applied to final score.")]
        public float scoreMultiplier = 1.0f;

        [Header("Audio")]
        [Tooltip("Background music pitch multiplier. Easy=0.9 (slower), Normal=1.0, Hard=1.15 (faster).")]
        [Range(0.5f, 2.0f)]
        public float musicPitchMultiplier = 1.0f;

        private void OnValidate()
        {
            // Clamp grid size to valid range
            gridSize = Mathf.Clamp(gridSize, 3, 9);
            
            // Ensure positive values
            initialPatternLength = Mathf.Max(1, initialPatternLength);
            patternLengthIncrement = Mathf.Max(1, patternLengthIncrement);
            playbackSpeedBase = Mathf.Max(0.1f, playbackSpeedBase);
            recallTraceMinPatternLength = Mathf.Max(1, recallTraceMinPatternLength);
            hudIntensity = Mathf.Clamp01(hudIntensity);
            mistakeTolerance = Mathf.Max(0, mistakeTolerance);
            scoreMultiplier = Mathf.Max(0.1f, scoreMultiplier);
            musicPitchMultiplier = Mathf.Clamp(musicPitchMultiplier, 0.5f, 2.0f);
        }
    }
}

