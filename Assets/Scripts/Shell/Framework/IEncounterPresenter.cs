using System.Collections.Generic;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Presentation seam. Framework uses NullEncounterPresenter.
    /// Storyboard / cameras / cutscenes plug in later without changing MemoryGameCore.
    /// </summary>
    public interface IEncounterPresenter
    {
        void OnEncounterBoot(EncounterConfig config);
        void OnWatchStart(IReadOnlyList<int> pattern, int lockIndex);
        void OnTilePlayed(int tile, int index);
        void OnInputExpected();
        void OnCorrect(int tile, int index);
        void OnMiss(int expected, int actual, int heroHpAfter);
        void OnLockOpened(int opened, int total);
        void OnWin();
        void OnLose();
        void OnPausedChanged(bool paused);

        // M2+ cinema hooks (no-op in null presenter)
        void PlayStoryboard(string refId);
        void PlayCutscene(string clipRef);
        void SetCamera(string presetRef);
    }

    public sealed class NullEncounterPresenter : IEncounterPresenter
    {
        public void OnEncounterBoot(EncounterConfig config) { }
        public void OnWatchStart(IReadOnlyList<int> pattern, int lockIndex) { }
        public void OnTilePlayed(int tile, int index) { }
        public void OnInputExpected() { }
        public void OnCorrect(int tile, int index) { }
        public void OnMiss(int expected, int actual, int heroHpAfter) { }
        public void OnLockOpened(int opened, int total) { }
        public void OnWin() { }
        public void OnLose() { }
        public void OnPausedChanged(bool paused) { }
        public void PlayStoryboard(string refId) { }
        public void PlayCutscene(string clipRef) { }
        public void SetCamera(string presetRef) { }
    }
}
