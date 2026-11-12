namespace NeonRecall.Shell
{
    /// <summary>
    /// Scene name constants for the reusable Adventure Lens game shell.
    /// Classic Gameplay is intentionally excluded.
    /// </summary>
    public static class ShellScenes
    {
        public const string Title = "Title";
        public const string Backstory = "Backstory";
        public const string Battle = "Adventure_Puzzle";
        public const string Results = "Results";
        public const string Walk = "Adventure_Walk"; // kept for reference; shell never routes here
        public const string Transition = "Transition";
        public const string ClassicGameplay = "Gameplay";
    }
}
