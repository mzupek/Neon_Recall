using System;
using AdventureLens.Core.Content;
using AdventureLens.Core.Puzzles.CommBoard;
using NeonRecall.Title;
using UnityEngine;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// SW4: plays the static miss cue for a comm_board module on ShellMusicService's SFX bus. Not a
    /// buzzer, not the music track, not the noise bed. Silent (one warning) when Forge has no
    /// settings.commBoard.missFeedbackAudio.static yet.
    /// </summary>
    public static class CommMissFeedbackPlayer
    {
        private static bool _warned;

        /// <summary>Last cue played (for PlayMode checks and logs).</summary>
        public static string LastPlayedAudioId { get; private set; }

        public static IDisposable Attach(CommBoardModule module, ContentDatabase content = null)
        {
            var db = content ?? NeonRecallContent.Database;
            if (!_warned && CommMissFeedback.AudioIdFor(db, module?.Settings?.missFeedback) == null)
            {
                _warned = true;
                Debug.LogWarning("[CommMissFeedback] No static miss clip (settings.commBoard.missFeedbackAudio.static) in the Forge export; comm misses play no cue.");
            }

            return CommMissFeedback.Attach(module, db, Play);

            void Play(string audioId)
            {
                LastPlayedAudioId = audioId;
                var clip = NeonRecallContent.LoadAudio(db != null ? db.FindAudio(audioId) : null);
                if (clip != null) ShellMusicService.Instance.PlaySfx(clip, 1f, "CommMissStatic");
            }
        }
    }
}
