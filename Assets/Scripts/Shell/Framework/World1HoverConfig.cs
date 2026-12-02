using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// World 1 hover-run tuning that is not in the Forge definition. Sequence lengths 2/3/4/5 come from
    /// the baked shard sets when present; these values are the fallback and the movement/track rules.
    /// </summary>
    public static class World1HoverConfig
    {
        public const int MovementLaneCount = 3;
        public static readonly int[] SequenceLengths = { 2, 3, 4, 5 };
        public static readonly float[] ScrollSpeeds = { 7f, 8.5f, 10f, 11.5f };
        public const float TestScrollSpeed = 14f;

        /// <summary>Points deducted for debris (1 heart). Matches playerLife pointsPerHeart on Normal.</summary>
        public const int DebrisDamage = 20;

        public const float InvulnSec = 1.0f;
        public const float JumpSec = 0.7f;
        public const float DuckSec = 0.7f;
        public const float HitHalfDepth = 1.15f;

        public const int MentorLineSlotCount = 3;
        public const int StartingSymbolCount = 4;

        public const string OverlayLeft = "HoverLeft";
        public const string OverlayRight = "HoverRight";
        public const string OverlayJump = "HoverJump";
        public const string OverlayDuck = "HoverDuck";
        public const string EchoButtonName = "PatternEchoButton";
        public const string ApproachShardName = "ApproachShard";
        public const string MentorSlotPrefix = "MentorLineSlot";

        /// <summary>Tests / PlayMode: use the short deterministic track and scripted cue list.</summary>
        public static bool UseTestTrack;

        public static int SequenceLengthForRun(int runIndexZeroBased)
        {
            var i = Mathf.Clamp(runIndexZeroBased, 0, SequenceLengths.Length - 1);
            return SequenceLengths[i];
        }

        public static float ScrollSpeedForRun(int runIndexZeroBased)
        {
            if (UseTestTrack) return TestScrollSpeed;
            var i = Mathf.Clamp(runIndexZeroBased, 0, ScrollSpeeds.Length - 1);
            return ScrollSpeeds[i];
        }

        /// <summary>Starting symbol set (not keypad numbers). Index 0 is symbol 1.</summary>
        public static readonly ShardSymbol[] Symbols =
        {
            new ShardSymbol { Id = 1, Label = "A", Color = new Color(0.15f, 0.95f, 1f) },
            new ShardSymbol { Id = 2, Label = "B", Color = new Color(1f, 0.3f, 0.85f) },
            new ShardSymbol { Id = 3, Label = "C", Color = new Color(1f, 0.85f, 0.2f) },
            new ShardSymbol { Id = 4, Label = "D", Color = new Color(0.35f, 1f, 0.45f) }
        };

        public static ShardSymbol Symbol(int id)
        {
            for (int i = 0; i < Symbols.Length; i++)
            {
                if (Symbols[i].Id == id) return Symbols[i];
            }

            return new ShardSymbol { Id = id, Label = id.ToString(), Color = Color.white };
        }

        public static IReadOnlyList<int> RequiredSymbolsForRun(int runIndexZeroBased, IReadOnlyList<int> bakedSequence)
        {
            if (bakedSequence != null && bakedSequence.Count > 0) return bakedSequence;
            var n = SequenceLengthForRun(runIndexZeroBased);
            var list = new int[n];
            for (int i = 0; i < n; i++) list[i] = (i % StartingSymbolCount) + 1;
            return list;
        }
    }

    public struct ShardSymbol
    {
        public int Id;
        public string Label;
        public Color Color;
    }
}
