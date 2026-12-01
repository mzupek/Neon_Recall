using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;

namespace AdventureLens.Core.Puzzles.CommBoard
{
    /// <summary>
    /// Builds comm_board rounds from Forge's CommPatternSpec. Variations are an extensible list keyed by
    /// name (patternModes); each known mode maps playback to the expected input. An unknown mode throws
    /// (the importer already fails on it). Sequences are authored (roundsSpec[].sequence, the lock-in set's
    /// sequence) or randomized with the encounter's seeded Rng.
    /// </summary>
    public static class CommPattern
    {
        public const string Normal = "normal";
        public const string Reverse = "reverse";
        public const string Authored = "authored";
        public const string Randomized = "randomized";

        private static readonly Dictionary<string, Func<IReadOnlyList<int>, List<int>>> Modes =
            new Dictionary<string, Func<IReadOnlyList<int>, List<int>>>(StringComparer.Ordinal)
            {
                { Normal, seq => new List<int>(seq) },
                { Reverse, seq => { var l = new List<int>(seq); l.Reverse(); return l; } }
            };

        public static bool IsKnownMode(string mode) => mode != null && Modes.ContainsKey(mode);

        public static IEnumerable<string> KnownModes => Modes.Keys;

        public static List<int> ExpectedFor(string mode, IReadOnlyList<int> playback)
        {
            if (!IsKnownMode(mode)) throw new InvalidOperationException($"comm_board pattern mode \"{mode}\" is not implemented");
            return Modes[mode](playback);
        }

        /// <summary>
        /// Builds every round.
        /// </summary>
        /// <param name="spec">Encounter.pattern (or a phase's pattern). Null = one normal randomized round per sequenceLengths entry.</param>
        /// <param name="baseSequence">The lock-in set's sequence (hover handoff) or null.</param>
        /// <param name="pads">Pads the player can tap (1-based). Randomized steps draw from these.</param>
        public static List<CommRound> Build(CommPatternRecord spec, IReadOnlyList<int> baseSequence, IReadOnlyList<int> pads,
            CommBoardSettings settings, IRng rng)
        {
            settings = settings ?? CommBoardSettings.CreateDefaults();
            rng = rng ?? new SeededRng(1);
            if (pads == null || pads.Count == 0) throw new InvalidOperationException("comm_board needs at least one pad");

            var hasSpec = spec != null && spec.hasPattern;
            var roundCount = hasSpec ? Math.Max(1, spec.rounds) : Math.Max(1, settings.sequenceLengths?.Length ?? 1);
            var defaultVariation = hasSpec && !string.IsNullOrEmpty(spec.defaultVariation) ? spec.defaultVariation : Normal;
            var defaultSource = hasSpec && !string.IsNullOrEmpty(spec.defaultSequenceSource) ? spec.defaultSequenceSource : (baseSequence != null && baseSequence.Count > 0 ? Authored : Randomized);

            // The authored base: the set's sequence wins (hover handoff), else the first authored round sequence.
            IReadOnlyList<int> authoredBase = baseSequence != null && baseSequence.Count > 0 ? baseSequence : null;
            if (authoredBase == null && hasSpec)
            {
                foreach (var r in spec.roundsSpec)
                {
                    if (r?.sequence != null && r.sequence.Count > 0) { authoredBase = r.sequence; break; }
                }
            }

            var rounds = new List<CommRound>();
            for (var i = 1; i <= roundCount; i++)
            {
                var rs = hasSpec ? spec.roundsSpec.Find(r => r != null && r.index == i) : null;
                var round = new CommRound
                {
                    Index = i,
                    Variation = !string.IsNullOrEmpty(rs?.variation) ? rs.variation : defaultVariation
                };
                var source = !string.IsNullOrEmpty(rs?.sequenceSource) ? rs.sequenceSource : defaultSource;
                IReadOnlyList<int> authored = rs?.sequence != null && rs.sequence.Count > 0 ? rs.sequence : authoredBase;

                if (source == Authored && authored != null)
                {
                    foreach (var pad in authored) round.Playback.Add(pad);
                }
                else
                {
                    // Randomized: the round's own length, else the lock-in set's, else sequenceLengths, else the authored base length.
                    round.Randomized = true;
                    int length;
                    if (rs?.sequence != null && rs.sequence.Count > 0) length = rs.sequence.Count;
                    else if (baseSequence != null && baseSequence.Count > 0) length = baseSequence.Count; // hover handoff: the set's length wins
                    else if (settings.sequenceLengths != null && settings.sequenceLengths.Length > 0) length = settings.LengthForRound(i - 1, 3);
                    else length = authoredBase?.Count ?? 3;
                    for (var s = 0; s < length; s++) round.Playback.Add(pads[rng.Range(0, pads.Count)]);
                }

                round.Expected.AddRange(ExpectedFor(round.Variation, round.Playback));
                rounds.Add(round);
            }

            return rounds;
        }
    }
}
