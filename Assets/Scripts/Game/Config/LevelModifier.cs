using UnityEngine;

namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Per-level gameplay twist for Arcade mode. Assigned by the world-band
    /// progression so individual levels feel distinct within a world.
    /// </summary>
    public enum LevelModifierType
    {
        None = 0,
        SpeedRound = 1, // One-level playback speed boost on top of the band lerp
        Reverse = 2,    // Player must enter the sequence backwards
        Blackout = 3,   // Board goes dark during the recall phase
        Decoy = 4,      // Off-palette decoy flashes are mixed into the watch phase
    }

    /// <summary>
    /// Display copy and tuning constants for level modifiers (intro card,
    /// phase banner and speed math all read from here).
    /// </summary>
    public static class LevelModifierInfo
    {
        /// <summary>Extra playback speed applied for the SpeedRound modifier.</summary>
        public const float SpeedRoundMultiplier = 1.25f;

        /// <summary>Board brightness while Blackout is active during recall.</summary>
        public const float BlackoutBrightness = 0.15f;

        public static string DisplayName(LevelModifierType type)
        {
            switch (type)
            {
                case LevelModifierType.SpeedRound: return "SPEED ROUND";
                case LevelModifierType.Reverse: return "REVERSE";
                case LevelModifierType.Blackout: return "BLACKOUT";
                case LevelModifierType.Decoy: return "DECOYS";
                default: return string.Empty;
            }
        }

        /// <summary>One-line rule explanation for the level intro card.</summary>
        public static string Tagline(LevelModifierType type)
        {
            switch (type)
            {
                case LevelModifierType.SpeedRound: return "PATTERNS PLAY FASTER";
                case LevelModifierType.Reverse: return "TAP BACKWARDS - LAST TILE FIRST";
                case LevelModifierType.Blackout: return "TILES GO DARK ON YOUR TURN";
                case LevelModifierType.Decoy: return "IGNORE THE ODD-COLORED FLASHES";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// Short action-oriented label for the persistent on-screen chip shown for
        /// the whole modifier level (what the player's hands should do).
        /// </summary>
        public static string ChipText(LevelModifierType type)
        {
            switch (type)
            {
                case LevelModifierType.SpeedRound: return "SPEED ROUND";
                case LevelModifierType.Reverse: return "ENTER BACKWARDS";
                case LevelModifierType.Blackout: return "BLACKOUT";
                case LevelModifierType.Decoy: return "IGNORE DECOYS";
                default: return string.Empty;
            }
        }

        /// <summary>Override for the WATCH banner, or null to keep the default.</summary>
        public static string WatchBannerText(LevelModifierType type)
        {
            switch (type)
            {
                case LevelModifierType.SpeedRound: return "WATCH - FAST!";
                case LevelModifierType.Decoy: return "WATCH - IGNORE DECOYS";
                default: return null;
            }
        }

        /// <summary>Override for the YOUR TURN banner, or null to keep the default.</summary>
        public static string RecallBannerText(LevelModifierType type)
        {
            switch (type)
            {
                case LevelModifierType.Reverse: return "ENTER BACKWARDS!";
                case LevelModifierType.Blackout: return "BLACKOUT!";
                default: return null;
            }
        }

        public static Color AccentColor(LevelModifierType type)
        {
            switch (type)
            {
                case LevelModifierType.SpeedRound: return new Color(1f, 0.55f, 0.15f);
                case LevelModifierType.Reverse: return new Color(1f, 0.3f, 0.8f);
                case LevelModifierType.Blackout: return new Color(0.6f, 0.45f, 1f);
                case LevelModifierType.Decoy: return new Color(0.7f, 0.78f, 0.85f);
                default: return Color.white;
            }
        }

        /// <summary>
        /// The decoy flash color for a world: the complementary hue of the world's
        /// primary color, so the decoys always contrast with the real (palette-colored)
        /// pulses no matter which world is active.
        /// </summary>
        public static Color DecoyFlashColor(Color worldPrimary)
        {
            Color.RGBToHSV(worldPrimary, out float hue, out float saturation, out float value);
            float decoyHue = (hue + 0.5f) % 1f;
            return Color.HSVToRGB(decoyHue, Mathf.Max(0.75f, saturation), 1f);
        }
    }
}
