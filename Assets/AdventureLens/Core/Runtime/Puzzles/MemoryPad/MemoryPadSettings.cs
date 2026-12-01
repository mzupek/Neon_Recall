using System;
using System.Collections.Generic;

namespace AdventureLens.Core.Puzzles.MemoryPad
{
    /// <summary>
    /// memory_pad rules, read from the encounter's baked Forge tuning params (Gate Drone: locks 3,
    /// patternLengthLock1..3 = 3, 4, 5, startPattern "1-5-7", missDamage 10, missResetsCurrentLock,
    /// openedLocksPersist).
    /// </summary>
    public sealed class MemoryPadSettings
    {
        public const int DefaultPadCount = 9;
        public const int DamageMultiple = 10;

        /// <summary>Tuning keys that belong to presentation or notes. Accepted without a warning.</summary>
        public static readonly string[] PresentationKeys =
        {
            "rounds", "watchReplaysAfterLock", "showHeroHpNextToLockStrip", "winGoesToResults"
        };

        /// <summary>Only used when the module has no shared PlayerLife (old tests, safe defaults).</summary>
        public int heroMaxHp = 100;
        public int missDamage = 10;
        public int lockCount = 3;
        public int[] patternLengths = { 3, 4, 5 };
        public int[] startPattern = { 1, 5, 7 };
        public bool missResetsCurrentLock = true;
        public bool openedLocksPersist = true;
        public int padCount = DefaultPadCount;

        public static MemoryPadSettings CreateDefaults() => new MemoryPadSettings();

        public int PatternLengthForLock(int lockIndexZeroBased)
        {
            if (patternLengths == null || patternLengths.Length == 0) return 3;
            var i = Math.Max(0, Math.Min(lockIndexZeroBased, patternLengths.Length - 1));
            return Math.Max(1, patternLengths[i]);
        }

        public MemoryPadSettings Clone() => new MemoryPadSettings
        {
            heroMaxHp = heroMaxHp,
            missDamage = missDamage,
            lockCount = lockCount,
            patternLengths = patternLengths != null ? (int[])patternLengths.Clone() : null,
            startPattern = startPattern != null ? (int[])startPattern.Clone() : null,
            missResetsCurrentLock = missResetsCurrentLock,
            openedLocksPersist = openedLocksPersist,
            padCount = padCount
        };

        /// <summary>
        /// Reads and checks params. Problems go to <paramref name="sink"/> (path prefix <paramref name="at"/>);
        /// any value that fails keeps its default.
        /// </summary>
        public static MemoryPadSettings FromParams(ModuleParams p, IValidationSink sink, string at = "params")
        {
            var s = CreateDefaults();
            sink = sink ?? new ValidationList();
            p = p ?? new ModuleParams();

            if (p.Has("padCount"))
            {
                if (p.TryGetInt("padCount", out var pads) && pads >= 1 && pads <= 9)
                {
                    s.padCount = pads;
                }
                else
                {
                    sink.Error(at + ".padCount", "must be a whole number from 1 to 9");
                }
            }

            if (!p.Has("locks"))
            {
                sink.Error(at + ".locks", "memory_pad needs \"locks\" (how many locks open the encounter)");
            }
            else if (p.TryGetInt("locks", out var locks) && locks >= 1)
            {
                s.lockCount = locks;
            }
            else
            {
                sink.Error(at + ".locks", "must be a whole number of at least 1");
            }

            var lengths = new List<int>();
            for (var i = 1; i <= s.lockCount; i++)
            {
                var key = "patternLengthLock" + i;
                if (!p.Has(key))
                {
                    sink.Error(at + "." + key, $"missing; memory_pad needs one pattern length per lock (locks = {s.lockCount})");
                    lengths.Add(i < s.patternLengths.Length ? s.patternLengths[i - 1] : 3);
                }
                else if (p.TryGetInt(key, out var len) && len >= 1)
                {
                    lengths.Add(len);
                }
                else
                {
                    sink.Error(at + "." + key, "must be a whole number of at least 1");
                    lengths.Add(3);
                }
            }

            s.patternLengths = lengths.ToArray();

            if (p.Has("startPattern"))
            {
                if (p.TryGetString("startPattern", out var text) && TryParsePattern(text, s.padCount, out var seed))
                {
                    s.startPattern = seed;
                }
                else
                {
                    sink.Error(at + ".startPattern", $"must look like \"1-5-7\" with pads 1 to {s.padCount}");
                }
            }

            if (p.Has("missDamage"))
            {
                if (p.TryGetInt("missDamage", out var dmg) && dmg >= 0 && dmg % DamageMultiple == 0)
                {
                    s.missDamage = dmg;
                }
                else
                {
                    sink.Error(at + ".missDamage", $"must be a whole multiple of {DamageMultiple} (half a heart)");
                }
            }

            ReadBool(p, sink, at, "missResetsCurrentLock", ref s.missResetsCurrentLock);
            ReadBool(p, sink, at, "openedLocksPersist", ref s.openedLocksPersist);

            if (p.TryGetInt("rounds", out var rounds) && rounds != s.lockCount)
            {
                sink.Warn(at + ".rounds", $"rounds {rounds} differs from locks {s.lockCount}; locks wins");
            }

            foreach (var key in p.Keys)
            {
                if (!IsKnownKey(key))
                {
                    sink.Warn(at + "." + key, "not a memory_pad param; ignored");
                }
            }

            return s;
        }

        public static bool TryParsePattern(string text, int padCount, out int[] pattern)
        {
            pattern = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var parts = text.Split(new[] { '-', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;
            var list = new List<int>();
            foreach (var part in parts)
            {
                if (!int.TryParse(part, out var n) || n < 1 || n > padCount) return false;
                list.Add(n);
            }

            pattern = list.ToArray();
            return true;
        }

        private static void ReadBool(ModuleParams p, IValidationSink sink, string at, string key, ref bool field)
        {
            if (!p.Has(key)) return;
            if (p.TryGetBool(key, out var v)) field = v;
            else sink.Error(at + "." + key, "must be true or false");
        }

        private static bool IsKnownKey(string key)
        {
            switch (key)
            {
                case "locks":
                case "startPattern":
                case "missDamage":
                case "missResetsCurrentLock":
                case "openedLocksPersist":
                case "padCount":
                    return true;
            }

            if (key.StartsWith("patternLengthLock", StringComparison.Ordinal)) return true;
            return Array.IndexOf(PresentationKeys, key) >= 0;
        }
    }
}
