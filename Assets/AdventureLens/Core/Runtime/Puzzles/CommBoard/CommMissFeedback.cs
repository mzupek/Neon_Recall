using System;
using AdventureLens.Core.Content;

namespace AdventureLens.Core.Puzzles.CommBoard
{
    /// <summary>
    /// SW4: the comm miss cue. missFeedback "static" plays settings.commBoard.missFeedbackAudio.static on
    /// the SFX bus (never a buzzer, never the music track, separate from noise profiles). The enum is
    /// extensible as data; a mode this runtime does not know plays nothing.
    /// </summary>
    public static class CommMissFeedback
    {
        public const string Static = "static";

        /// <summary>The audioAssets id to play for a miss, or null (no cue authored / unknown mode).</summary>
        public static string AudioIdFor(ContentDatabase db, string mode)
        {
            if (db == null || db.commBoard == null) return null;
            var m = string.IsNullOrEmpty(mode) ? Static : mode;
            if (m != Static) return null;
            return string.IsNullOrEmpty(db.commBoard.staticMissAudioId) ? null : db.commBoard.staticMissAudioId;
        }

        /// <summary>Call <paramref name="play"/> with the cue's audio id on every miss. Dispose to unhook.</summary>
        public static IDisposable Attach(CommBoardModule module, ContentDatabase db, Action<string> play)
        {
            if (module == null || play == null) return new Unhook(null);
            Action<int, int, int> onMiss = (expected, actual, points) =>
            {
                var id = AudioIdFor(db, module.Settings?.missFeedback);
                if (id != null) play(id);
            };
            module.Missed += onMiss;
            return new Unhook(() => module.Missed -= onMiss);
        }

        private sealed class Unhook : IDisposable
        {
            private Action _undo;
            public Unhook(Action undo) { _undo = undo; }
            public void Dispose() { _undo?.Invoke(); _undo = null; }
        }
    }
}
