namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Forge manifest storyboard (d43c1c66) shot names used as presentation cues.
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
    }
}
