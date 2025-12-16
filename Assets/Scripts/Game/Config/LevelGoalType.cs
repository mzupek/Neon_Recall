namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Level goal type enumeration for Guided Level Progression mode.
    /// </summary>
    public enum LevelGoalType
    {
        CompleteRounds,    // Complete X rounds successfully
        ReachStreak,       // Reach streak of N
        SurviveTime,       // Survive X seconds (timers ONLY allowed here, never cause failure mid-recall)
        ReachDepth         // Reach pattern depth of N
    }
}

