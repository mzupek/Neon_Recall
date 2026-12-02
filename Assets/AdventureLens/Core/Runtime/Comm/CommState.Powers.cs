using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Puzzles.CommBoard;
using AdventureLens.Core.Puzzles.MemoryPad;

namespace AdventureLens.Core.Comm
{
    /// <summary>
    /// SW7: comm powers (Pattern Echo). Each power has a cap of chargesPerEncounter (default 1) plus any
    /// addPowerCharges bonus. Charges refill to the cap at encounter start (and so after a continue), never
    /// per lock-in. A power is available after unlockPower, or once its unlocksOn flag is true; its
    /// power_&lt;key&gt; mirror flag follows. Separate from difficulty hintCharges.
    /// </summary>
    public sealed partial class CommState
    {
        public const string EchoBehavior = "echo_replay";

        private readonly HashSet<string> _unlockedPowers = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _bonus = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _charges = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>power id, charges left.</summary>
        public event Action<string, int> PowerChargesChanged;

        partial void InitPowersImpl()
        {
            if (_flags != null) _flags.Changed += _ => MirrorPowers();
        }

        public IEnumerable<PowerRecord> Powers => HasBoardData ? Board.powers : (IEnumerable<PowerRecord>)Array.Empty<PowerRecord>();

        public PowerRecord FindPower(string idOrKey) => HasBoardData ? Board.FindPower(idOrKey) : null;

        /// <summary>The first power with behavior echo_replay (Pattern Echo), or null.</summary>
        public PowerRecord EchoPower
        {
            get
            {
                foreach (var p in Powers)
                {
                    if (p != null && p.behavior == EchoBehavior) return p;
                }

                return null;
            }
        }

        public bool IsPowerAvailable(string idOrKey)
        {
            var p = FindPower(idOrKey);
            if (p == null) return false;
            if (_unlockedPowers.Contains(p.id)) return true;
            if (!string.IsNullOrEmpty(p.unlocksOnFlagId) && _flags != null && _flags.IsDeclared(p.unlocksOnFlagId) && _flags.GetBool(p.unlocksOnFlagId)) return true;
            return false;
        }

        public int PowerCap(string idOrKey)
        {
            var p = FindPower(idOrKey);
            if (p == null) return 0;
            _bonus.TryGetValue(p.id, out var b);
            return Math.Max(0, p.chargesPerEncounter) + b;
        }

        public int PowerCharges(string idOrKey)
        {
            var p = FindPower(idOrKey);
            if (p == null || !IsPowerAvailable(p.id)) return 0;
            return _charges.TryGetValue(p.id, out var c) ? c : 0;
        }

        /// <summary>Encounter start (and the encounter after a continue): every available power to its cap.</summary>
        public void RefillPowers()
        {
            MirrorPowers();
            foreach (var p in Powers)
            {
                if (p == null || !IsPowerAvailable(p.id)) continue;
                SetCharges(p, PowerCap(p.id));
            }
        }

        /// <summary>Spend one charge. False when unavailable or empty.</summary>
        public bool TryUsePower(string idOrKey)
        {
            var p = FindPower(idOrKey);
            if (p == null || !IsPowerAvailable(p.id)) return false;
            var left = PowerCharges(p.id);
            if (left <= 0) return false;
            SetCharges(p, left - 1);
            return true;
        }

        /// <summary>Pattern Echo: spend a charge and replay the current round's playback (no miss, no damage).</summary>
        public bool TryEcho(CommBoardModule module)
        {
            var echo = EchoPower;
            if (echo == null || module == null || module.Phase != CommBoardPhase.YourTurn) return false;
            if (!TryUsePower(echo.id)) return false;
            return module.ReplayWatch();
        }

        /// <summary>Pattern Echo during a memory_pad phase (Gate phase 1): replay the current lock once.</summary>
        public bool TryEcho(MemoryPadModule module)
        {
            var echo = EchoPower;
            if (echo == null || module == null || module.Phase != MemoryPadPhase.YourTurn) return false;
            if (!TryUsePower(echo.id)) return false;
            return module.ReplayWatch();
        }

        public void UnlockPower(string idOrKey)
        {
            var p = FindPower(idOrKey);
            if (p == null) return;
            if (_unlockedPowers.Add(p.id))
            {
                MirrorPowers();
                SetCharges(p, PowerCap(p.id)); // arrives full
            }
        }

        /// <summary>addPowerCharges: raises the cap; the new charges arrive full.</summary>
        public void AddPowerCharges(string idOrKey, int count)
        {
            var p = FindPower(idOrKey);
            if (p == null || count <= 0) return;
            _bonus.TryGetValue(p.id, out var b);
            _bonus[p.id] = b + count;
            _charges.TryGetValue(p.id, out var c);
            SetCharges(p, c + count);
        }

        private void SetCharges(PowerRecord p, int value)
        {
            _charges.TryGetValue(p.id, out var old);
            _charges[p.id] = Math.Max(0, value);
            if (old != _charges[p.id]) PowerChargesChanged?.Invoke(p.id, _charges[p.id]);
        }

        private bool _mirroring;

        private void MirrorPowers()
        {
            if (_mirroring || _flags == null) return;
            _mirroring = true;
            try
            {
                foreach (var p in Powers)
                {
                    if (p == null || string.IsNullOrEmpty(p.flagId) || !_flags.IsDeclared(p.flagId)) continue;
                    var decl = _flags.Declaration(p.flagId);
                    if (decl.type != FlagType.Bool) continue;
                    bool available = IsPowerAvailable(p.id);
                    if (_flags.GetBool(p.flagId) != available && available)
                    {
                        _flags.Set(p.flagId, new FlagValue { type = FlagType.Bool, boolValue = true });
                    }
                }
            }
            finally
            {
                _mirroring = false;
            }
        }

        /// <summary>For the save (Step 6): unlocked powers and bonus caps. Charges refill at the next encounter.</summary>
        public IEnumerable<string> UnlockedPowers => _unlockedPowers;

        public IReadOnlyDictionary<string, int> PowerBonuses => _bonus;

        public void RestorePowers(IEnumerable<string> unlocked, IEnumerable<KeyValuePair<string, int>> bonuses)
        {
            _unlockedPowers.Clear();
            _bonus.Clear();
            _charges.Clear();
            if (unlocked != null) foreach (var id in unlocked) _unlockedPowers.Add(id);
            if (bonuses != null) foreach (var kv in bonuses) _bonus[kv.Key] = Math.Max(0, kv.Value);
            MirrorPowers();
        }

        partial void TryApplyPowersImpl(EffectRecord e, ref bool handled)
        {
            switch (e.kind)
            {
                case EffectKind.UnlockPower:
                    UnlockPower(e.targetId);
                    handled = true;
                    break;
                case EffectKind.AddPowerCharges:
                    AddPowerCharges(e.targetId, e.amount);
                    handled = true;
                    break;
            }
        }
    }
}
