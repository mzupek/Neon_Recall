namespace NeonRecall.Shell
{
    /// <summary>
    /// Scene name constants for the reusable Adventure Lens game shell.
    /// Adventure is the only mode (Classic was removed).
    /// </summary>
    public static class ShellScenes
    {
        public const string Title = "Title";
        public const string Backstory = "Backstory";
        public const string Battle = "Adventure_Puzzle";
        public const string Results = "Results";
        public const string Walk = "Adventure_Walk"; // kept for reference; shell never routes here
        public const string Transition = "Transition";
        /// <summary>World 1 runner: intro, hover runs and lock-ins, mentor; the Gate then loads Battle.</summary>
        public const string World1 = "Adventure_World1";
    }
}
