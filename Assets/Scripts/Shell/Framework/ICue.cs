namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Adventure Lens cue contract. A cue presents media, then holds until the player continues.
    /// </summary>
    public interface ICue
    {
        string Id { get; }
        CuePhase Phase { get; }
    }

    public enum CuePhase
    {
        Idle = 0,
        /// <summary>Clip / image / audio playing. Tap skips to Hold, never past it.</summary>
        Playing = 1,
        /// <summary>Last frame held. Completes only on continue input after debounce.</summary>
        Holding = 2,
        Completed = 3
    }
}
