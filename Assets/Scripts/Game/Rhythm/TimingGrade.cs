namespace NeonRecall.Game.Rhythm
{
    /// <summary>
    /// Timing grade for on-beat tap scoring.
    /// </summary>
    public enum TimingGrade
    {
        Perfect,  // Within perfect window (e.g., ±60ms)
        Great,    // Within great window (e.g., ±120ms)
        Off       // Outside great window but correct tile
    }
}
