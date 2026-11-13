namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Cross-scene flag: Retry reloads Battle but should skip Establish/VS/story
    /// and go straight to the pattern. Fresh Start clears the skip.
    /// </summary>
    public static class GateDroneBootFlags
    {
        /// <summary>When true, next Gate Drone Begin skips boot presentation (story included).</summary>
        public static bool SkipPresentationOnNextBegin { get; set; }

        public static void MarkFreshStart() => SkipPresentationOnNextBegin = false;

        public static void MarkRetry() => SkipPresentationOnNextBegin = true;

        public static bool ConsumeSkipPresentation()
        {
            if (!SkipPresentationOnNextBegin) return false;
            SkipPresentationOnNextBegin = false;
            return true;
        }
    }
}
