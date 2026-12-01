using System;
using AdventureLens.Core.Content;
using AdventureLens.Core.Noise;
using NeonRecall.Title;
using UnityEngine;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// SW3: plays the session NoiseTracker's current stage on ShellMusicService's noise bus (its own
    /// AudioSource, never the music track). Stage clips are Forge audioAssets loaded like every other
    /// Forge clip. Inert when no noise profile is authored (today's export has none).
    /// </summary>
    public sealed class NoiseBedBinding : IDisposable
    {
        private readonly NoiseTracker _tracker;
        private readonly ContentDatabase _content;
        private bool _disposed;
        private NoiseProfileRecord _profile;

        public NoiseTracker Tracker => _tracker;

        /// <summary>Forward a play event (round finished, miss, lock-in) to the tracker.</summary>
        public void Notify(NoiseEvent evt)
        {
            if (!_disposed) _tracker?.Notify(evt);
        }

        public NoiseBedBinding(NoiseTracker tracker, ContentDatabase content)
        {
            _tracker = tracker;
            _content = content;
            if (_tracker != null) _tracker.StageChanged += OnStageChanged;
        }

        /// <summary>Start an encounter's noise: the encounter's profile wins over its world's.</summary>
        public static NoiseBedBinding BeginForEncounter(string encounterKey)
        {
            var session = AdventureSessionService.Current;
            var content = session.Content ?? NeonRecallContent.Database;
            var binding = new NoiseBedBinding(session.Noise, content);
            var profile = NoiseProfiles.ResolveForEncounter(content, encounterKey);
            session.Noise.BeginEncounter(profile);
            binding._profile = profile;
            if (profile != null)
            {
                Debug.Log($"[NoiseBed] {encounterKey}: profile {profile.key ?? profile.id} ({profile.progressesOn}) stage {session.Noise.StageIndex + 1}/{profile.stages.Count}");
            }

            return binding;
        }

        private void OnStageChanged(NoiseStageRecord stage)
        {
            var music = ShellMusicService.Instance;
            if (stage == null)
            {
                music.StopNoise();
                return;
            }

            var clip = NeonRecallContent.LoadAudio(_content != null ? _content.FindAudio(stage.audioId) : null);
            music.PlayNoise(clip, stage.loop, stage.intensity);
        }

        /// <summary>End the encounter's noise and unhook (carried stages stay in the session).</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_tracker == null) return;
            // Only stop the noise this binding started (a newer encounter may own the tracker already).
            if (_profile != null && ReferenceEquals(_tracker.Profile, _profile)) _tracker.EndEncounter();
            _tracker.StageChanged -= OnStageChanged;
        }
    }
}
