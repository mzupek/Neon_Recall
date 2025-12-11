namespace NeonRecall.Progression
{
    /// <summary>
    /// Interface for objects that can be saved and loaded.
    /// </summary>
    public interface ISaveable
    {
        void Save();
        void Load();
        string GetSaveKey();
    }
}

