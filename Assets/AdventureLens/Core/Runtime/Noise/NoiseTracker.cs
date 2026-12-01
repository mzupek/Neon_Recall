using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Flow;
using AdventureLens.Core.Puzzles.CommBoard;

namespace AdventureLens.Core.Noise
{
    /// <summary>What happened in play; a profile steps only on the event its progressesOn names.</summary>
    public enum NoiseEvent
    {
        /// <summary>A pattern round finished (success, or a resolved miss that ends the round).</summary>
        Round,
        /// <summary>One missed input.</summary>
        Miss,
        /// <summary>One successful shard-set lock-in.</summary>
        Lock
    }

    /// <summary>Which noise profile plays where: the encounter's (the hack target) wins over its world's.</summary>
    public static class NoiseProfiles
    {
        public const string Round = "round";
        public const string Miss = "miss";
        public const string Lock = "lock";
        public const string Encounter = "encounter";

        public static NoiseProfileRecord Resolve(ContentDatabase db, EncounterRecord encounter, WorldRecord world)
        {
            if (db == null) return null;
            if (encounter != null && !string.IsNullOrEmpty(encounter.noiseProfileId))
            {
                var p = db.FindNoiseProfile(encounter.noiseProfileId);
                if (p != null) return p;
            }

            if (world != null && !string.IsNullOrEmpty(world.noiseProfileId))
            {
                return db.FindNoiseProfile(world.noiseProfileId);
            }

            return null;
        }

        /// <summary>Resolve for an encounter key, finding its world through the map / stage chain.</summary>
        public static NoiseProfileRecord ResolveForEncounter(ContentDatabase db, string encounterKey)
        {
            if (db == null) return null;
            var encounter = db.FindEncounter(encounterKey);
            var worldId = WorldStart.WorldOfEncounter(db, encounter);
            var world = worldId != null ? db.FindWorld(worldId) : null;
            return Resolve(db, encounter, world);
        }

        public static NoiseEvent? EventFor(string progressesOn)
        {
            switch (progressesOn)
            {
                case Round: return NoiseEvent.Round;
                case Miss: return NoiseEvent.Miss;
                case Lock: return NoiseEvent.Lock;
                default: return null; // "encounter" and game-authored modes do not step mid-encounter
            }
        }
    }

    /// <summary>
    /// Plays a data-driven noise profile's stages (pure C#; the title binds <see cref="StageChanged"/> to a
    /// noise bus that is never the music track). One per session so stages that carry across encounters
    /// ("lock", "encounter") survive scene loads and continues. A New Game starts a fresh tracker.
    ///
    /// round / miss: start each encounter on stage 1 and step on that event (encounter progress resets on
    /// a continue). lock: steps on each set lock-in and carries over. encounter: picks the stage at
    /// encounter start (the Nth encounter using the profile starts on stage N) and holds it.
    /// Every mode clamps at the last stage; a looping last stage keeps looping.
    /// </summary>
    public sealed class NoiseTracker
    {
        private readonly Dictionary<string, int> _carried = new Dictionary<string, int>(StringComparer.Ordinal);

        public NoiseProfileRecord Profile { get; private set; }

        /// <summary>0-based stage index into Profile.stages; -1 when idle.</summary>
        public int StageIndex { get; private set; } = -1;

        public NoiseStageRecord CurrentStage =>
            Profile != null && StageIndex >= 0 && StageIndex < Profile.stages.Count ? Profile.stages[StageIndex] : null;

        public bool IsActive => CurrentStage != null;

        /// <summary>Raised with the new stage, or null when the noise stops.</summary>
        public event Action<NoiseStageRecord> StageChanged;

        /// <summary>Start an encounter's noise. A null profile (none authored) keeps the tracker silent.</summary>
        public void BeginEncounter(NoiseProfileRecord profile)
        {
            EndEncounter();
            if (profile == null || profile.stages == null || profile.stages.Count == 0) return;

            Profile = profile;
            int start = 0;
            var key = KeyOf(profile);
            if (profile.progressesOn == NoiseProfiles.Encounter)
            {
                _carried.TryGetValue(key, out start);
                _carried[key] = start + 1; // the next encounter using this profile starts one stage on
            }
            else if (profile.progressesOn == NoiseProfiles.Lock)
            {
                _carried.TryGetValue(key, out start);
            }

            StageIndex = Clamp(start);
            StageChanged?.Invoke(CurrentStage);
        }

        /// <summary>Step the active profile if it progresses on this event. Returns true if the stage changed.</summary>
        public bool Notify(NoiseEvent evt)
        {
            if (Profile == null) return false;
            if (NoiseProfiles.EventFor(Profile.progressesOn) != evt) return false;

            if (evt == NoiseEvent.Lock)
            {
                var key = KeyOf(Profile);
                _carried.TryGetValue(key, out var n);
                _carried[key] = n + 1;
            }

            int next = Clamp(StageIndex + 1);
            if (next == StageIndex) return false;
            StageIndex = next;
            StageChanged?.Invoke(CurrentStage);
            return true;
        }

        /// <summary>Stop the noise (encounter end, abort, quit). Carried stages are kept.</summary>
        public void EndEncounter()
        {
            bool was = Profile != null;
            Profile = null;
            StageIndex = -1;
            if (was) StageChanged?.Invoke(null);
        }

        /// <summary>Carried stage counters by profile, for the save (Step 6).</summary>
        public IReadOnlyDictionary<string, int> Carried => _carried;

        public void RestoreCarried(IEnumerable<KeyValuePair<string, int>> values)
        {
            _carried.Clear();
            if (values == null) return;
            foreach (var kv in values) _carried[kv.Key] = Math.Max(0, kv.Value);
        }

        /// <summary>
        /// Feed a comm_board module's rounds and misses into this tracker. Dispose to unhook.
        /// </summary>
        public IDisposable Attach(CommBoardModule module)
        {
            if (module == null) return Hook.Empty;
            Action<int, int> round = (done, total) => Notify(NoiseEvent.Round);
            Action<int, int, int> miss = (expected, actual, points) => Notify(NoiseEvent.Miss);
            module.RoundCompleted += round;
            module.Missed += miss;
            return new Hook(() =>
            {
                module.RoundCompleted -= round;
                module.Missed -= miss;
            });
        }

        private int Clamp(int i) => Profile == null ? -1 : Math.Max(0, Math.Min(i, Profile.stages.Count - 1));

        private static string KeyOf(NoiseProfileRecord p) => p.id ?? p.key ?? p.name ?? "";

        private sealed class Hook : IDisposable
        {
            public static readonly Hook Empty = new Hook(null);
            private Action _undo;
            public Hook(Action undo) { _undo = undo; }
            public void Dispose() { _undo?.Invoke(); _undo = null; }
        }
    }
}
