namespace NeonRecall.Game.Run
{
    /// <summary>
    /// Moment-to-moment gameplay phase within an Active run.
    /// Only valid when RunStatus == Active.
    /// </summary>
    public enum RunPhase
    {
        Playback,        // Pattern is being played back
        WaitingForInput, // Waiting for player input
        Interstitial,    // Brief pause between rounds (optional)
        Results          // Showing round results (optional)
    }
}

