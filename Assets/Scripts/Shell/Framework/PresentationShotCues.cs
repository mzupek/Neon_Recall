namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Forge storyboard sidecar (d43c1c66) shot names used as presentation cues.
    /// Game logic stays in charge — these are look-ups only.
    /// </summary>
    public static class PresentationShotCues
    {
        public const string StoryboardId = "d43c1c66-d399-4617-ac08-b786a3076c04";

        public const string Establish = "Establish";
        public const string VsIntro = "VS Intro";
        public const string StoryIntro = BattleStoryIntroPlayer.StoryCueId;
        public const string HowToIntro = BattleStoryIntroPlayer.HowToCueId;
        public const string HackCountdown = BattleStoryIntroPlayer.CountdownCueId;
        public const string WatchPattern = "Watch Pattern";
        public const string PlayerInput = "Player Input";
        public const string Hit = "Hit";
        public const string Miss = "Miss";
        public const string FinisherKo = "Finisher KO";
        public const string Defeat = "Defeat";

        // Known Forge clip ids today (re-export picks up replacements with no code change).
        public const string HitClipId = "ef59207f-d87d-463b-abcb-7276bb7f9599";
        public const string MissUsesIntroClipId = "e98b0a86-1ff5-49d9-af0a-3e7fae8bce7f";
    }
}
