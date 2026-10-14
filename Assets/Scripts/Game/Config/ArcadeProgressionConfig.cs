using System.Collections.Generic;
using NeonRecall.Progression;
using UnityEngine;

namespace NeonRecall.Game.Config
{
    [System.Serializable]
    public class ArcadeBoardOption
    {
        [Tooltip("Board layout (which cells are active).")]
        public BoardDefinition board;

        [Tooltip("Sequence pack drawn from while this board is active (ShuffleBag mode recommended).")]
        public PatternSequenceSet sequenceSet;
    }

    /// <summary>
    /// One world's slice of the campaign: N levels sharing a world theme, a set of
    /// board+pack options rotated across its levels, an allowed sequence-length range,
    /// and speed/meter values that lerp from the band's start to its end so difficulty
    /// rises smoothly (Tetris-style) instead of per-authored-level.
    /// </summary>
    [System.Serializable]
    public class WorldBand
    {
        [Tooltip("World theme (music, background, colors) active for every level in this band.")]
        public WorldData world;

        [Tooltip("How many levels this band spans.")]
        [Min(1)] public int levelCount = 10;

        [Tooltip("Board + sequence pack options used in this band. The band is split into equal segments, one per option, in order.")]
        public List<ArcadeBoardOption> boards = new List<ArcadeBoardOption>();
        
        [Tooltip("Optional explicit per-level board indices (0-based into boards list). If provided, overrides automatic splitting. Must have exactly levelCount entries.")]
        public List<int> levelBoardIndices = new List<int>();

        [Tooltip("Shortest sequence length drawn from the pack in this band.")]
        [Min(1)] public int minSequenceLength = 2;

        [Tooltip("Longest sequence length drawn from the pack in this band.")]
        [Min(1)] public int maxSequenceLength = 4;

        [Tooltip("Playback speed multiplier at the band's first level.")]
        [Min(0.1f)] public float speedMultiplierStart = 1f;

        [Tooltip("Playback speed multiplier at the band's last level (lerped in between).")]
        [Min(0.1f)] public float speedMultiplierEnd = 1.2f;

        [Tooltip("Sequences to complete (meter target) at the band's first level.")]
        [Min(1)] public int meterTargetStart = 3;

        [Tooltip("Sequences to complete (meter target) at the band's last level (lerped in between).")]
        [Min(1)] public int meterTargetEnd = 4;

        [Tooltip("Modifiers this band may use. Twist levels (3rd and 5th of the band) cycle through this list; empty = no twists in this band.")]
        public List<LevelModifierType> modifierPool = new List<LevelModifierType>();
    }

    /// <summary>
    /// Fully-resolved settings for one arcade level, produced from the world bands.
    /// </summary>
    public struct ArcadeLevelSettings
    {
        public BoardDefinition board;
        public PatternSequenceSet sequenceSet;
        public int sequencesToComplete;
        public float playbackSpeedMultiplier;
        public int minSequenceLength;
        public int maxSequenceLength;
        public WorldData world;

        /// <summary>0-1 progress through the world band (drives tile hue shift etc.).</summary>
        public float bandProgress;

        /// <summary>Gameplay twist for this level (None on most levels).</summary>
        public LevelModifierType modifier;

        /// <summary>True when this level lies past the campaign cap (endless territory).</summary>
        public bool isEndless;

        /// <summary>Full passes over the campaign completed before this level (0 during the campaign).</summary>
        public int endlessLoop;
    }

    /// <summary>
    /// Data-driven campaign + endless progression for Arcade mode.
    /// The campaign is the sum of all world bands (e.g. 5 worlds x 10 levels = 50).
    /// Past the cap, the bands loop from the start while playback speed keeps ramping
    /// per loop - one continuous run, one continuous score.
    /// </summary>
    [CreateAssetMenu(fileName = "ArcadeProgressionConfig", menuName = "Neon Recall/Config/Arcade Progression Config")]
    public class ArcadeProgressionConfig : ScriptableObject
    {
        [Header("Campaign (world bands, in order)")]
        public List<WorldBand> worldBands = new List<WorldBand>();

        [Header("Endless (past the campaign cap)")]
        [Tooltip("Extra playback speed added per full loop of the campaign once it has been beaten.")]
        [Min(0f)] public float endlessSpeedRampPerLoop = 0.15f;

        [Tooltip("Cap on the total playback speed multiplier so late levels stay humanly readable.")]
        [Min(0.5f)] public float maxPlaybackSpeedMultiplier = 2.5f;

        /// <summary>Total campaign length: the sum of all band level counts.</summary>
        public int TotalCampaignLevels
        {
            get
            {
                int total = 0;
                if (worldBands != null)
                {
                    foreach (WorldBand band in worldBands)
                    {
                        if (band != null)
                        {
                            total += Mathf.Max(1, band.levelCount);
                        }
                    }
                }
                return total;
            }
        }

        /// <summary>
        /// Resolves settings for a 1-based level number, including endless looping and
        /// per-loop speed ramping past the campaign cap.
        /// </summary>
        public bool TryGetSettingsForLevel(int levelNumber, out ArcadeLevelSettings settings)
        {
            settings = default;

            int total = TotalCampaignLevels;
            if (worldBands == null || worldBands.Count == 0 || total <= 0 || levelNumber < 1)
            {
                return false;
            }

            int index = levelNumber - 1;
            int loops = index / total;
            index %= total;

            settings.isEndless = loops > 0;
            settings.endlessLoop = loops;

            // Walk the bands to find the one containing this level
            WorldBand band = null;
            int levelInBand = 0;
            int cursor = 0;
            foreach (WorldBand candidate in worldBands)
            {
                if (candidate == null)
                {
                    continue;
                }

                int count = Mathf.Max(1, candidate.levelCount);
                if (index < cursor + count)
                {
                    band = candidate;
                    levelInBand = index - cursor;
                    break;
                }
                cursor += count;
            }

            if (band == null)
            {
                return false;
            }

            int bandLevels = Mathf.Max(1, band.levelCount);
            float t = bandLevels > 1 ? (float)levelInBand / (bandLevels - 1) : 0f;

            // Board option: explicit per-level mapping or automatic splitting
            if (band.boards != null && band.boards.Count > 0)
            {
                int optionIndex;
                
                // Use explicit mapping if provided and valid
                if (band.levelBoardIndices != null && 
                    band.levelBoardIndices.Count == bandLevels &&
                    levelInBand < band.levelBoardIndices.Count)
                {
                    optionIndex = Mathf.Clamp(band.levelBoardIndices[levelInBand], 0, band.boards.Count - 1);
                }
                else
                {
                    // Automatic: split band into equal segments, one per option
                    optionIndex = Mathf.Clamp(levelInBand * band.boards.Count / bandLevels, 0, band.boards.Count - 1);
                }
                
                ArcadeBoardOption option = band.boards[optionIndex];
                if (option != null)
                {
                    settings.board = option.board;
                    settings.sequenceSet = option.sequenceSet;
                }
            }

            float speed = Mathf.Lerp(band.speedMultiplierStart, band.speedMultiplierEnd, t)
                          + loops * endlessSpeedRampPerLoop;
            settings.playbackSpeedMultiplier = Mathf.Min(speed, maxPlaybackSpeedMultiplier);

            settings.sequencesToComplete = Mathf.Max(1, Mathf.RoundToInt(
                Mathf.Lerp(band.meterTargetStart, band.meterTargetEnd, t)));

            settings.minSequenceLength = Mathf.Max(1, band.minSequenceLength);
            settings.maxSequenceLength = Mathf.Max(settings.minSequenceLength, band.maxSequenceLength);
            settings.world = band.world;
            settings.bandProgress = t;
            settings.modifier = ResolveModifier(band, levelInBand, loops, levelNumber);

            return true;
        }

        /// <summary>
        /// First level (1-based) of the world band containing the given campaign
        /// level - the "world checkpoint" a continue can restart from. Levels past
        /// the campaign cap clamp to the last band's start.
        /// </summary>
        public int GetWorldStartLevel(int levelNumber)
        {
            int total = TotalCampaignLevels;
            if (worldBands == null || worldBands.Count == 0 || total <= 0)
            {
                return 1;
            }

            int index = Mathf.Clamp(levelNumber - 1, 0, total - 1);
            int cursor = 0;
            foreach (WorldBand band in worldBands)
            {
                if (band == null)
                {
                    continue;
                }

                int count = Mathf.Max(1, band.levelCount);
                if (index < cursor + count)
                {
                    return cursor + 1;
                }
                cursor += count;
            }

            return 1;
        }

        // The four twist types used when endless loops draw from everything
        private static readonly LevelModifierType[] AllModifiers =
        {
            LevelModifierType.SpeedRound,
            LevelModifierType.Reverse,
            LevelModifierType.Blackout,
            LevelModifierType.Decoy,
        };

        /// <summary>
        /// Deterministic twist assignment: the 3rd and 5th level of each band carry a
        /// modifier (band level 1 is always clean so a new world can be learned), cycling
        /// the band's pool. Endless loops draw from ALL modifiers for maximum variety.
        /// </summary>
        private static LevelModifierType ResolveModifier(WorldBand band, int levelInBand, int loops, int levelNumber)
        {
            int positionInBand = levelInBand + 1; // 1-based
            if (positionInBand != 3 && positionInBand != 5)
            {
                return LevelModifierType.None;
            }

            int slotIndex = positionInBand == 3 ? 0 : 1;

            if (loops > 0)
            {
                // Endless: mix every twist, varied by level and loop so repeats differ
                return AllModifiers[(slotIndex + (levelNumber - 1) / 2 + loops) % AllModifiers.Length];
            }

            if (band.modifierPool == null || band.modifierPool.Count == 0)
            {
                return LevelModifierType.None;
            }

            return band.modifierPool[slotIndex % band.modifierPool.Count];
        }

        /// <summary>
        /// Returns the world for a 1-based level number (bands loop past the campaign cap),
        /// or null when the config is empty.
        /// </summary>
        public WorldData GetWorldForLevel(int levelNumber)
        {
            return TryGetSettingsForLevel(levelNumber, out ArcadeLevelSettings settings) ? settings.world : null;
        }
    }
}
