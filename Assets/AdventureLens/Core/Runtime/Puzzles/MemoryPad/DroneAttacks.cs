using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;

namespace AdventureLens.Core.Puzzles.MemoryPad
{
    /// <summary>One rolled attack-table row with its kind params read (SW10).</summary>
    public sealed class DroneAttack
    {
        public const string Damage = "damage";
        public const string ExtendPattern = "extendPattern";
        public const string PatternSwap = "patternSwap";
        public const string GlitchObscure = "glitchObscure";

        public AttackRowRecord Row;
        public string Kind;
        public int DamageAmount;
        /// <summary>extendPattern: steps added.</summary>
        public int By;
        /// <summary>patternSwap / glitchObscure: steps shown before it bites (0 = at start).</summary>
        public int AfterStep;
        /// <summary>patternSwap: "swap" or "randomizeRemaining".</summary>
        public string Mode;
        /// <summary>glitchObscure: seconds the target is obscured.</summary>
        public float DurationSec;
        /// <summary>glitchObscure: "pads" or "screen".</summary>
        public string Target;

        public string Label => Row?.label ?? Row?.id ?? Kind;

        public bool ChangesPattern => Kind == ExtendPattern || Kind == PatternSwap;

        public static DroneAttack FromRow(AttackRowRecord row)
        {
            var a = new DroneAttack { Row = row, Kind = row?.kind, DamageAmount = row != null && row.hasDamage ? row.damage : 0 };
            if (row?.parameters == null) return a;
            foreach (var p in row.parameters)
            {
                switch (p.key)
                {
                    case "by": a.By = (int)p.numberValue; break;
                    case "afterStep": a.AfterStep = (int)p.numberValue; break;
                    case "mode": a.Mode = p.stringValue; break;
                    case "durationSec": a.DurationSec = (float)p.numberValue; break;
                    case "target": a.Target = p.stringValue; break;
                }
            }

            return a;
        }
    }

    /// <summary>
    /// SW10: Gate Drone attacks are data. Rows are eligible when minRound &lt;= round &lt;= maxRound (0 = no
    /// bound) and weight &gt; 0; one is picked by weight with the seeded Rng. extendPattern and
    /// patternSwap rewrite the lock's pattern before its playback; glitchObscure is presentation only;
    /// damage hits player life. Kinds and params were validated against settings.modules attackKinds at import.
    /// </summary>
    public static class DroneAttackPlanner
    {
        public static List<AttackRowRecord> Eligible(IEnumerable<AttackRowRecord> rows, int round)
        {
            var list = new List<AttackRowRecord>();
            if (rows == null) return list;
            foreach (var r in rows)
            {
                if (r == null || r.weight <= 0) continue;
                if (r.minRound > 0 && round < r.minRound) continue;
                if (r.maxRound > 0 && round > r.maxRound) continue;
                list.Add(r);
            }

            return list;
        }

        /// <summary>Weighted pick among eligible rows for this 1-based lock round, or null.</summary>
        public static DroneAttack Pick(IEnumerable<AttackRowRecord> rows, int round, IRng rng)
        {
            var eligible = Eligible(rows, round);
            if (eligible.Count == 0 || rng == null) return null;
            int total = 0;
            foreach (var r in eligible) total += r.weight;
            int roll = rng.Range(0, total);
            foreach (var r in eligible)
            {
                if (roll < r.weight) return DroneAttack.FromRow(r);
                roll -= r.weight;
            }

            return DroneAttack.FromRow(eligible[eligible.Count - 1]);
        }

        /// <summary>The pattern after an extendPattern or patternSwap attack (a copy; other kinds return it unchanged).</summary>
        public static List<int> ApplyToPattern(IReadOnlyList<int> pattern, DroneAttack attack, IRng rng, int padCount)
        {
            var result = new List<int>(pattern ?? Array.Empty<int>());
            if (attack == null || rng == null || padCount < 1) return result;
            switch (attack.Kind)
            {
                case DroneAttack.ExtendPattern:
                    for (int i = 0; i < Math.Max(0, attack.By); i++) result.Add(rng.Range(1, padCount + 1));
                    break;
                case DroneAttack.PatternSwap:
                    int from = Math.Max(0, Math.Min(attack.AfterStep, result.Count));
                    if (attack.Mode == "randomizeRemaining")
                    {
                        for (int i = from; i < result.Count; i++) result[i] = rng.Range(1, padCount + 1);
                    }
                    else if (from + 1 < result.Count)
                    {
                        // swap: the next two steps trade places.
                        (result[from], result[from + 1]) = (result[from + 1], result[from]);
                    }

                    break;
            }

            return result;
        }
    }
}
