namespace NeonRecall.Game.Run
{
    /// <summary>
    /// Macro lifecycle state of a single run.
    /// Tracks the overall state of a run from initialization to completion/failure.
    /// </summary>
    public enum RunStatus
    {
        NotStarted,      // Run not yet initialized
        Initializing,    // Board spawning, systems initializing
        Active,          // Run is active (can be in any RunPhase)
        Paused,          // Run paused (can resume)
        Completed,       // Run completed successfully (level goal met)
        Failed           // Run failed (mistake made, no retries)
    }
}

