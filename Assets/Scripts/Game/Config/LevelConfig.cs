using UnityEngine;

namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Defines individual levels in Guided Level Progression mode.
    /// All values tunable via asset editor.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelConfig", menuName = "Neon Recall/Config/Level Config")]
    public class LevelConfig : ScriptableObject
    {
        [Header("Level Info")]
        public string levelName = "Level 1";
        public int levelIndex = 0;
        public Sprite levelIcon;

        [Header("Grid Configuration")]
        [Tooltip("Grid size (3-9). Small grids for onboarding.")]
        public int gridSize = 3;
        [Tooltip("Optional layout preset. If assigned, this overrides gridSize with rows/columns from the definition.")]
        public BoardDefinition boardDefinition;

        [Header("Goal Configuration")]
        [Tooltip("Type of goal for this level.")]
        public LevelGoalType goalType = LevelGoalType.CompleteRounds;
        
        [Tooltip("Goal value (X rounds, streak N, depth N, or seconds).")]
        public int goalValue = 3;

        [Header("Pattern Configuration")]
        [Tooltip("Initial pattern length for this level.")]
        public int initialPatternLength = 2;
        [Tooltip("Optional deterministic sequence source. If assigned, random sequence generation is bypassed.")]
        public PatternSequenceSet sequenceSet;
        
        [Tooltip("Pattern length increment per round. NOTE: Overrides DifficultyProfile.patternLengthIncrement in Guided mode.")]
        public int patternLengthIncrement = 1;
        
        [Tooltip("Playback speed multiplier for this level.")]
        public float playbackSpeed = 1.0f;

        [Header("Visual Assistance")]
        [Tooltip("Force Recall Trace on for tutorial levels.")]
        public bool forceRecallTrace = false;
        
        [Tooltip("Show visual hints during playback.")]
        public bool showHints = false;

        [Header("Timer Configuration (Guided Mode Only)")]
        [Tooltip("Enable timer for this level. Timers ONLY allowed in Guided mode.")]
        public bool useTimer = false;
        
        [Tooltip("Timer duration in seconds.")]
        public float timerDuration = 60f;
        
        [Tooltip("MUST be false - timer never causes failure mid-recall.")]
        public bool timerCausesFailure = false;

        [Header("Completion Rewards")]
        [Tooltip("Base score reward for completing this level.")]
        public int baseScoreReward = 100;
        
        [Tooltip("Whether completing this level unlocks the next level.")]
        public bool unlocksNextLevel = true;

        private void OnValidate()
        {
            if (boardDefinition != null)
            {
                gridSize = Mathf.Max(boardDefinition.rows, boardDefinition.columns);
            }

            // Clamp grid size to valid range
            gridSize = Mathf.Clamp(gridSize, 3, 9);
            
            // Ensure positive values
            initialPatternLength = Mathf.Max(1, initialPatternLength);
            patternLengthIncrement = Mathf.Max(1, patternLengthIncrement);
            playbackSpeed = Mathf.Max(0.1f, playbackSpeed);
            goalValue = Mathf.Max(1, goalValue);
            timerDuration = Mathf.Max(1f, timerDuration);
            baseScoreReward = Mathf.Max(0, baseScoreReward);
            
            // Enforce timer fairness rule
            if (useTimer)
            {
                timerCausesFailure = false;
            }
        }
    }
}

