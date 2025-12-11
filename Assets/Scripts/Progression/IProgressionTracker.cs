namespace NeonRecall.Progression
{
    /// <summary>
    /// Interface for tracking player progression.
    /// </summary>
    public interface IProgressionTracker
    {
        void OnLevelCompleted();
        void OnWorldUnlocked(WorldData world);
        bool IsWorldUnlocked(WorldData world);
    }
}

