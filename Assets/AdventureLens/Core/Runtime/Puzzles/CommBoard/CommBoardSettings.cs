using System;
using System.Collections.Generic;

namespace AdventureLens.Core.Puzzles.CommBoard
{
    /// <summary>
    /// comm_board params (Forge paramSpecs: padCount, sequenceLengths, playbackStepSec, missSpendsLife,
    /// missDamage, missFeedback, retryAttempts). Encounter-level fields override these at setup.
    /// </summary>
    public sealed class CommBoardSettings
    {
        public const int MinPadCount = 4;
        public const int DamageMultiple = 10;

        public int padCount = MinPadCount;
        public int[] sequenceLengths = Array.Empty<int>();
        /// <summary>Seconds per playback step; 0 or less = the title's own timing (Forge may omit it).</summary>
        public float playbackStepSec;
        public bool missSpendsLife = true;
        public int missDamage = 10;
        /// <summary>"static": a miss plays static, never a buzzer.</summary>
        public string missFeedback = "static";
        /// <summary>Misses allowed per round before the module loses; -1 = unlimited (no mid-sequence cap).</summary>
        public int retryAttempts = -1;

        public static CommBoardSettings CreateDefaults() => new CommBoardSettings();

        public CommBoardSettings Clone() => new CommBoardSettings
        {
            padCount = padCount,
            sequenceLengths = sequenceLengths != null ? (int[])sequenceLengths.Clone() : Array.Empty<int>(),
            playbackStepSec = playbackStepSec,
            missSpendsLife = missSpendsLife,
            missDamage = missDamage,
            missFeedback = missFeedback,
            retryAttempts = retryAttempts
        };

        public int LengthForRound(int roundIndexZeroBased, int fallback)
        {
            if (sequenceLengths == null || sequenceLengths.Length == 0) return Math.Max(1, fallback);
            var i = Math.Max(0, Math.Min(roundIndexZeroBased, sequenceLengths.Length - 1));
            return Math.Max(1, sequenceLengths[i]);
        }

        public static CommBoardSettings FromParams(ModuleParams p, IValidationSink sink, string at = "params")
        {
            var s = CreateDefaults();
            sink = sink ?? new ValidationList();
            p = p ?? new ModuleParams();

            if (p.Has("padCount"))
            {
                if (p.TryGetInt("padCount", out var pads) && pads >= MinPadCount) s.padCount = pads;
                else sink.Error(at + ".padCount", $"must be a whole number of at least {MinPadCount}");
            }

            if (p.Has("sequenceLengths"))
            {
                if (p.TryGetIntList("sequenceLengths", out var lengths) && lengths.Length > 0 && Array.TrueForAll(lengths, n => n >= 1))
                {
                    s.sequenceLengths = lengths;
                }
                else
                {
                    sink.Error(at + ".sequenceLengths", "must be a list of whole numbers of at least 1, e.g. [2, 3, 4]");
                }
            }

            if (p.Has("playbackStepSec"))
            {
                if (p.TryGetNumber("playbackStepSec", out var step) && step > 0) s.playbackStepSec = (float)step;
                else sink.Error(at + ".playbackStepSec", "must be a number above 0");
            }

            if (p.Has("missSpendsLife"))
            {
                if (p.TryGetBool("missSpendsLife", out var spend)) s.missSpendsLife = spend;
                else sink.Error(at + ".missSpendsLife", "must be true or false");
            }

            if (p.Has("missDamage"))
            {
                if (p.TryGetInt("missDamage", out var dmg) && dmg >= 0 && dmg % DamageMultiple == 0)
                {
                    s.missDamage = dmg;
                    if (dmg != 10 && dmg != 20) sink.Warn(at + ".missDamage", $"missDamage {dmg} is not 10 (half a heart) or 20 (a whole heart)");
                }
                else
                {
                    sink.Error(at + ".missDamage", $"must be a whole multiple of {DamageMultiple} (half a heart)");
                }
            }

            if (p.Has("missFeedback"))
            {
                if (p.TryGetString("missFeedback", out var fb) && fb == "static") s.missFeedback = fb;
                else sink.Error(at + ".missFeedback", "must be \"static\" (a miss plays static, never a buzzer)");
            }

            if (p.Has("retryAttempts"))
            {
                if (p.TryGetInt("retryAttempts", out var tries) && tries >= 1) s.retryAttempts = tries;
                else sink.Error(at + ".retryAttempts", "must be a whole number of at least 1 (omit it for unlimited)");
            }

            foreach (var key in p.Keys)
            {
                if (!IsKnownKey(key)) sink.Warn(at + "." + key, "not a comm_board param; ignored");
            }

            return s;
        }

        private static bool IsKnownKey(string key)
        {
            switch (key)
            {
                case "padCount":
                case "sequenceLengths":
                case "playbackStepSec":
                case "missSpendsLife":
                case "missDamage":
                case "missFeedback":
                case "retryAttempts":
                    return true;
                default:
                    return false;
            }
        }
    }

    /// <summary>One comm_board round: what plays, and what the player must tap back.</summary>
    public sealed class CommRound
    {
        public int Index;
        public string Variation = CommPattern.Normal;
        public bool Randomized;
        /// <summary>Pads in playback order (1-based).</summary>
        public readonly List<int> Playback = new List<int>();
        /// <summary>Pads the player taps, in order (reverse = playback reversed).</summary>
        public readonly List<int> Expected = new List<int>();
    }
}
