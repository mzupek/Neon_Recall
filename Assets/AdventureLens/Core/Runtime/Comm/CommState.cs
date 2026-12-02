using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;

namespace AdventureLens.Core.Comm
{
    /// <summary>
    /// The wrist comm's earned state for one session (kept by a continue, saved in Step 6):
    /// unlocked pads (SW6). Pure C#; driven by effects and lock-ins, read by the comm board and HUD.
    ///
    /// Pads start at settings.commBoard.startingPadCount (the pads marked unlockedByDefault, or 1..start).
    /// addPad {count} unlocks the lowest locked index first, never past maxPadCount; addPad {padIndex}
    /// unlocks that pad. pads[].unlocksOn {setId | tokenId} unlock automatically (M4). The comm_pads
    /// mirror flag, when declared, follows the unlocked count.
    /// </summary>
    public sealed partial class CommState : IEffectHandler
    {
        public const string PadsMirrorFlagKey = "comm_pads";
        private const int DefaultBoardPads = 4;

        private readonly ContentDatabase _db;
        private readonly FlagStore _flags;
        private readonly SortedSet<int> _unlocked = new SortedSet<int>();

        /// <summary>Raised once per newly unlocked pad (1-based).</summary>
        public event Action<int> PadUnlocked;

        public CommState(ContentDatabase db, FlagStore flags)
        {
            _db = db;
            _flags = flags;
            ResetPads();
            InitPowers();
        }

        public CommBoardRecord Board => _db != null ? _db.commBoard : null;

        public ContentDatabase Database => _db;

        public bool HasBoardData => Board != null && Board.present;

        public int MaxPadCount => HasBoardData ? Math.Max(Board.maxPadCount, Board.startingPadCount) : DefaultBoardPads;

        public int PadCount => _unlocked.Count;

        public IReadOnlyCollection<int> UnlockedPads => _unlocked;

        public bool IsPadUnlocked(int index) => _unlocked.Contains(index);

        public List<int> UnlockedPadList() => new List<int>(_unlocked);

        private void ResetPads()
        {
            _unlocked.Clear();
            if (!HasBoardData)
            {
                for (int i = 1; i <= DefaultBoardPads; i++) _unlocked.Add(i);
                return;
            }

            foreach (var p in Board.pads)
            {
                if (p != null && p.unlockedByDefault && p.index >= 1 && p.index <= MaxPadCount) _unlocked.Add(p.index);
            }

            // Pads without unlockedByDefault marks: the first startingPadCount indexes.
            for (int i = 1; _unlocked.Count < Math.Min(Board.startingPadCount, MaxPadCount) && i <= MaxPadCount; i++) _unlocked.Add(i);
            MirrorPads();
        }

        /// <summary>
        /// A failed hover encounter that is not yet cleared: board back to starting pads, hover sets
        /// unlocked so the chain restarts at run 1. Callers who already cleared the hover should not
        /// call this (a later Gate loss keeps the unlocked pads).
        /// </summary>
        public void ResetHoverAttempt(System.Collections.Generic.IEnumerable<string> setIds)
        {
            if (setIds == null) return;
            foreach (var raw in setIds)
            {
                var set = _db != null ? _db.FindShardSet(raw) : null;
                if (set == null) continue;
                _lockedSets.Remove(set.id);
                if (set.shardIds == null) continue;
                foreach (var sid in set.shardIds)
                {
                    if (_lockedShards.Remove(sid))
                    {
                        if (_flags != null && _flags.IsDeclared(ShardsLockedFlagKey)
                            && _flags.Declaration(ShardsLockedFlagKey).type == FlagType.Int)
                        {
                            _flags.Inc(ShardsLockedFlagKey, -1);
                        }

                        ClearShardFlag(_db.FindShard(sid)?.lockedFlagId);
                    }

                    if (_collected.Remove(sid))
                    {
                        ClearShardFlag(_db.FindShard(sid)?.collectedFlagId);
                    }
                }
            }

            ResetPads();
        }

        private void ClearShardFlag(string flagId)
        {
            if (_flags == null || string.IsNullOrEmpty(flagId) || !_flags.IsDeclared(flagId)) return;
            _flags.Clear(flagId);
        }

        /// <summary>addPad {count}: the lowest locked indexes first, up to maxPadCount. Returns the pads unlocked.</summary>
        public List<int> AddPads(int count)
        {
            var added = new List<int>();
            for (int i = 1; i <= MaxPadCount && added.Count < count; i++)
            {
                if (_unlocked.Add(i)) added.Add(i);
            }

            Announce(added);
            return added;
        }

        /// <summary>addPad {padIndex} or an automatic unlocksOn. False if out of range or already unlocked.</summary>
        public bool UnlockPad(int index)
        {
            if (index < 1 || index > MaxPadCount || !_unlocked.Add(index)) return false;
            Announce(new List<int> { index });
            return true;
        }

        /// <summary>M4: pads whose unlocksOn names this set unlock when it locks.</summary>
        public List<int> OnSetLocked(string setId) => UnlockWhere(p => p.unlocksOnSetId != null && p.unlocksOnSetId == setId);

        /// <summary>M4: pads whose unlocksOn names this reveal token unlock when it is granted.</summary>
        public List<int> OnTokenGranted(string tokenId) => UnlockWhere(p => p.unlocksOnTokenId != null && p.unlocksOnTokenId == tokenId);

        private List<int> UnlockWhere(Func<CommPadRecord, bool> match)
        {
            var added = new List<int>();
            if (!HasBoardData) return added;
            foreach (var p in Board.pads)
            {
                if (p != null && match(p) && p.index >= 1 && p.index <= MaxPadCount && _unlocked.Add(p.index)) added.Add(p.index);
            }

            Announce(added);
            return added;
        }

        private void Announce(List<int> added)
        {
            if (added.Count == 0) return;
            MirrorPads();
            foreach (var i in added) PadUnlocked?.Invoke(i);
        }

        private void MirrorPads()
        {
            if (_flags == null || !_flags.IsDeclared(PadsMirrorFlagKey)) return;
            var decl = _flags.Declaration(PadsMirrorFlagKey);
            if (decl.type != FlagType.Int || _flags.GetInt(PadsMirrorFlagKey) == PadCount) return;
            _flags.Set(PadsMirrorFlagKey, new FlagValue { type = FlagType.Int, intValue = PadCount });
        }

        /// <summary>For the save (Step 6).</summary>
        public void RestorePads(IEnumerable<int> unlocked)
        {
            ResetPads();
            if (unlocked == null) return;
            foreach (var i in unlocked)
            {
                if (i >= 1 && i <= MaxPadCount) _unlocked.Add(i);
            }

            MirrorPads();
        }

        /// <summary>Effect handler: the comm's own effect kinds. Others pass through untouched.</summary>
        public bool TryApply(EffectRecord e)
        {
            switch (e.kind)
            {
                case EffectKind.AddPad:
                    if (e.padIndex > 0) UnlockPad(e.padIndex); // already unlocked: a no-op (idempotent replay)
                    else AddPads(Math.Max(1, e.amount));
                    return true;
                case EffectKind.GrantRevealToken:
                    // Observe only: the token itself is granted by Step 6's handler; pads keyed to it unlock now.
                    OnTokenGranted(e.targetId);
                    return false;
                default:
                    return TryApplyPowers(e) || TryApplyShards(e);
            }
        }

        partial void InitPowersImpl();
        private void InitPowers() => InitPowersImpl();

        private bool TryApplyPowers(EffectRecord e)
        {
            bool handled = false;
            TryApplyPowersImpl(e, ref handled);
            return handled;
        }

        private bool TryApplyShards(EffectRecord e)
        {
            bool handled = false;
            TryApplyShardsImpl(e, ref handled);
            return handled;
        }

        partial void TryApplyPowersImpl(EffectRecord e, ref bool handled);
        partial void TryApplyShardsImpl(EffectRecord e, ref bool handled);
    }
}
