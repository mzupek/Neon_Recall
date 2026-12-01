using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;

namespace AdventureLens.Core.Comm
{
    /// <summary>What one set lock-in did (SW8).</summary>
    public sealed class LockInReport
    {
        public string SetId;
        /// <summary>The set was already locked (idempotent replay): nothing ran.</summary>
        public bool AlreadyLocked;
        public readonly List<string> ShardsLocked = new List<string>();
        public readonly List<int> PadsUnlocked = new List<int>();
        public EffectRunReport OnLockIn = new EffectRunReport();
        public readonly List<string> TriggersFired = new List<string>();
        /// <summary>once triggers that already fired (persisted): not refired.</summary>
        public readonly List<string> TriggersSkippedOnce = new List<string>();
        /// <summary>Triggers with a condition: conditions are evaluated by Step 6; reported, not fired.</summary>
        public readonly List<string> TriggersAwaitingConditions = new List<string>();
        public readonly List<EffectRecord> Deferred = new List<EffectRecord>();
    }

    /// <summary>
    /// SW8: shards and sets. grantShard (and the implicit hover-run grant) marks shards collected; a
    /// successful set lock-in locks its shards (locked flags, shards_locked +1 per shard), unlocks pads
    /// keyed to the set (M4), runs the set's onLockIn, then its onShardLockIn triggers (a fired once
    /// trigger persists and never refires). Replays are idempotent: a locked set does nothing.
    /// </summary>
    public sealed partial class CommState
    {
        public const string ShardsLockedFlagKey = "shards_locked";

        private readonly HashSet<string> _collected = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _lockedShards = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _lockedSets = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _firedOnce = new HashSet<string>(StringComparer.Ordinal);

        public event Action<string> ShardCollected;
        public event Action<LockInReport> SetLocked;

        public bool IsShardCollected(string idOrKey) => Resolve(_db?.FindShard(idOrKey), idOrKey, s => s.id, _collected);
        public bool IsShardLocked(string idOrKey) => Resolve(_db?.FindShard(idOrKey), idOrKey, s => s.id, _lockedShards);
        public bool IsSetLocked(string idOrKey) => Resolve(_db?.FindShardSet(idOrKey), idOrKey, s => s.id, _lockedSets);

        public IEnumerable<string> CollectedShards => _collected;
        public IEnumerable<string> LockedShards => _lockedShards;
        public IEnumerable<string> LockedSets => _lockedSets;
        public IEnumerable<string> FiredOnceTriggers => _firedOnce;

        private static bool Resolve<T>(T rec, string raw, Func<T, string> id, HashSet<string> set) where T : class =>
            set.Contains(rec != null ? id(rec) : raw ?? "");

        /// <summary>grantShard: collected (flag mirror). Holding it already is a no-op. Returns true if newly collected.</summary>
        public bool GrantShard(string idOrKey)
        {
            var shard = _db?.FindShard(idOrKey);
            var id = shard?.id ?? idOrKey;
            if (string.IsNullOrEmpty(id) || !_collected.Add(id)) return false;
            SetBoolFlag(shard?.collectedFlagId);
            ShardCollected?.Invoke(id);
            return true;
        }

        /// <summary>A won hover run implicitly grants every shard of its set (held ones are no-ops).</summary>
        public List<string> GrantSet(string setIdOrKey)
        {
            var granted = new List<string>();
            var set = _db?.FindShardSet(setIdOrKey);
            if (set == null) return granted;
            foreach (var s in set.shardIds)
            {
                if (GrantShard(s)) granted.Add(s);
            }

            return granted;
        }

        /// <summary>
        /// A successful comm lock-in of a set. Order: lock (flags, shards_locked), M4 pads, set onLockIn,
        /// then onShardLockIn triggers for this set. An already-locked set reports AlreadyLocked and runs nothing.
        /// </summary>
        public LockInReport LockInSet(string setIdOrKey)
        {
            var set = _db?.FindShardSet(setIdOrKey);
            var report = new LockInReport { SetId = set?.id ?? setIdOrKey };
            if (set == null)
            {
                throw new InvalidOperationException($"Shard set \"{setIdOrKey}\" is not in the baked content");
            }

            if (!_lockedSets.Add(set.id))
            {
                report.AlreadyLocked = true;
                return report;
            }

            foreach (var sid in set.shardIds)
            {
                GrantShard(sid);
                if (!_lockedShards.Add(sid)) continue;
                report.ShardsLocked.Add(sid);
                SetBoolFlag(_db.FindShard(sid)?.lockedFlagId);
                if (_flags != null && _flags.IsDeclared(ShardsLockedFlagKey) && _flags.Declaration(ShardsLockedFlagKey).type == FlagType.Int)
                {
                    _flags.Inc(ShardsLockedFlagKey, 1);
                }
            }

            report.PadsUnlocked.AddRange(OnSetLocked(set.id));

            var runner = new EffectRunner(_flags, this);
            report.OnLockIn = runner.Run(set.onLockIn);
            report.Deferred.AddRange(report.OnLockIn.Deferred);

            foreach (var t in _db.triggers)
            {
                if (t == null || t.kind != TriggerKind.OnShardLockIn) continue;
                if (t.sourceRef != set.id && t.sourceRef != set.key) continue;
                var tid = t.id ?? t.key;
                if (t.once && _firedOnce.Contains(tid))
                {
                    report.TriggersSkippedOnce.Add(tid);
                    continue;
                }

                if (!string.IsNullOrEmpty(t.conditionJson))
                {
                    report.TriggersAwaitingConditions.Add(tid);
                    continue;
                }

                var r = runner.Run(t.effects);
                report.Deferred.AddRange(r.Deferred);
                report.TriggersFired.Add(tid);
                if (t.once) _firedOnce.Add(tid);
            }

            SetLocked?.Invoke(report);
            return report;
        }

        /// <summary>For the save (Step 6). Once-fired triggers persist (M10).</summary>
        public void RestoreShards(IEnumerable<string> collected, IEnumerable<string> lockedShards, IEnumerable<string> lockedSets, IEnumerable<string> firedOnce)
        {
            _collected.Clear();
            _lockedShards.Clear();
            _lockedSets.Clear();
            _firedOnce.Clear();
            if (collected != null) foreach (var x in collected) _collected.Add(x);
            if (lockedShards != null) foreach (var x in lockedShards) _lockedShards.Add(x);
            if (lockedSets != null) foreach (var x in lockedSets) _lockedSets.Add(x);
            if (firedOnce != null) foreach (var x in firedOnce) _firedOnce.Add(x);
        }

        private void SetBoolFlag(string flagId)
        {
            if (_flags == null || string.IsNullOrEmpty(flagId) || !_flags.IsDeclared(flagId)) return;
            if (_flags.Declaration(flagId).type != FlagType.Bool || _flags.GetBool(flagId)) return;
            _flags.Set(flagId, new FlagValue { type = FlagType.Bool, boolValue = true });
        }

        partial void TryApplyShardsImpl(EffectRecord e, ref bool handled)
        {
            if (e.kind != EffectKind.GrantShard) return;
            GrantShard(e.targetId); // held already: a no-op (idempotent replay)
            handled = true;
        }
    }

    /// <summary>
    /// SW8: the hover lockInSetIds chain. For each set not yet locked: hover run i (its sequenceLength),
    /// a win grants the set's shards, then the lock-in comm encounter with that set's sequence; a
    /// lock-in success locks the set and moves on. The hover's onWin fires once, after the last set
    /// (the caller ends the hover encounter when <see cref="IsComplete"/>). A replay plays only sets
    /// not already locked; all locked = complete at once.
    /// </summary>
    public sealed class HoverLockInChain
    {
        private readonly CommState _comm;
        private readonly List<string> _remaining = new List<string>();

        public EncounterRecord Hover { get; }
        public string LockInEncounterId => Hover?.lockInEncounterId;

        /// <summary>The set being played (run, then lock-in), or null when complete.</summary>
        public string CurrentSetId => _remaining.Count > 0 ? _remaining[0] : null;

        public bool AwaitingLockIn { get; private set; }

        public bool IsComplete => _remaining.Count == 0;

        public IReadOnlyList<string> RemainingSets => _remaining;

        public HoverLockInChain(CommState comm, EncounterRecord hover)
        {
            _comm = comm ?? throw new ArgumentNullException(nameof(comm));
            Hover = hover;
            if (hover?.lockInSetIds == null) return;
            foreach (var s in hover.lockInSetIds)
            {
                if (!comm.IsSetLocked(s)) _remaining.Add(s);
            }
        }

        /// <summary>The current set's lock-in sequence (pad indexes), or null.</summary>
        public ShardSetRecord CurrentSet => CurrentSetId == null ? null : FindSet(CurrentSetId);

        private ShardSetRecord FindSet(string id)
        {
            var db = _comm.Database;
            return db != null ? db.FindShardSet(id) : null;
        }

        /// <summary>Hover run won: grant the set's shards; the lock-in comes next.</summary>
        public void RunWon()
        {
            if (IsComplete || AwaitingLockIn) throw new InvalidOperationException("no hover run is pending");
            _comm.GrantSet(CurrentSetId);
            AwaitingLockIn = true;
        }

        /// <summary>Lock-in won: lock the set (onLockIn, then onShardLockIn) and advance.</summary>
        public LockInReport LockInWon()
        {
            if (!AwaitingLockIn) throw new InvalidOperationException("no lock-in is pending");
            var report = _comm.LockInSet(CurrentSetId);
            _remaining.RemoveAt(0);
            AwaitingLockIn = false;
            return report;
        }
    }
}
