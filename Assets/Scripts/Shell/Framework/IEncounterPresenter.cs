using System.Collections;
using System.Collections.Generic;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Presentation seam. Game logic owns flow; presenter reacts to cues.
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

        void PlayStoryboard(string refId);
        void PlayCutscene(string clipRef);
        void SetCamera(string presetRef);

        /// <summary>Establish + VS Intro once at battle start (tap-to-continue). Null = no-op.</summary>
        IEnumerator CoPlayBootIntro();

        /// <summary>Wait while a Hit/Miss/Win/Lose cue is active (playing or holding).</summary>
        IEnumerator CoAwaitPendingCue();

        bool IsCuePlaying { get; }

        /// <summary>Active cue id while playing/holding; null when idle.</summary>
        string ActiveCueId { get; }
    }

    public sealed class NullEncounterPresenter : IEncounterPresenter
    {
        public bool IsCuePlaying => false;
        public string ActiveCueId => null;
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
        public IEnumerator CoPlayBootIntro() { yield break; }
        public IEnumerator CoAwaitPendingCue() { yield break; }
    }
}
