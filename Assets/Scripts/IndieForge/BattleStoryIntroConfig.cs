using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace NeonRecall.IndieForge
{
    /// <summary>
    /// Gate Drone story / how-to / countdown copy. Loaded from battle-story-intro.json
    /// so it can later come from the Indie Forge Game Definition.
    /// </summary>
    [Serializable]
    public sealed class BattleStoryIntroConfig
    {
        public const string ThemeSlotName = "Gate Drone Story Intro";
        public const string ThemeFileName = "battle-story-intro.json";

        public int schemaVersion = 1;
        public string name = ThemeSlotName;
        public string backgroundImage = "backgrounds/1793895282754-02_vs_intro.png";
        public float typewriterCharsPerSec = 38f;
        public float linePauseSec = 0.28f;
        public float countdownBeatSec = 0.7f;
        public string[] storyLines;
        public HowToBlock howTo;
        public string[] countdownBeats;
        public string countdownSlamBeat = "HACK!";
        public string notes;

        [Serializable]
        public sealed class HowToBlock
        {
            public string[] lines;
            /// <summary>Plain tokens to emphasize (magenta bold), e.g. WATCH, REPEAT.</summary>
            public string[] emphasize;
        }

        public static BattleStoryIntroConfig LoadOrDefault(string exportRoot = null)
        {
            string root = string.IsNullOrEmpty(exportRoot)
                ? ForgeExportLoader.DefaultExportRoot
                : Path.GetFullPath(exportRoot);
            string path = Path.Combine(root, ThemeFileName);
            if (File.Exists(path))
            {
                try
                {
                    var cfg = JsonConvert.DeserializeObject<BattleStoryIntroConfig>(File.ReadAllText(path));
                    if (cfg != null)
                    {
                        cfg.EnsureDefaults();
                        return cfg;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[BattleStoryIntroConfig] Failed to parse {path}: {ex.Message}");
                }
            }

            Debug.LogWarning($"[BattleStoryIntroConfig] Missing {path}; using embedded defaults.");
            return CreateEmbeddedDefaults();
        }

        public void EnsureDefaults()
        {
            if (storyLines == null || storyLines.Length == 0)
                storyLines = CreateEmbeddedDefaults().storyLines;
            if (howTo == null || howTo.lines == null || howTo.lines.Length == 0)
                howTo = CreateEmbeddedDefaults().howTo;
            if (countdownBeats == null || countdownBeats.Length == 0)
                countdownBeats = CreateEmbeddedDefaults().countdownBeats;
            if (string.IsNullOrEmpty(countdownSlamBeat))
                countdownSlamBeat = "HACK!";
            if (string.IsNullOrEmpty(backgroundImage))
                backgroundImage = "backgrounds/1793895282754-02_vs_intro.png";
            if (typewriterCharsPerSec < 8f) typewriterCharsPerSec = 38f;
            if (countdownBeatSec < 0.2f) countdownBeatSec = 0.7f;
        }

        public static BattleStoryIntroConfig CreateEmbeddedDefaults()
        {
            return new BattleStoryIntroConfig
            {
                name = ThemeSlotName,
                backgroundImage = "backgrounds/1793895282754-02_vs_intro.png",
                typewriterCharsPerSec = 38f,
                linePauseSec = 0.28f,
                countdownBeatSec = 0.7f,
                storyLines = new[]
                {
                    "The city gate. Sealed tight, and guarded.",
                    "A Gate Drone locks onto you. Its keypad is the only way in.",
                    "Crack all three locks to fry the drone and open the gate."
                },
                howTo = new HowToBlock
                {
                    lines = new[]
                    {
                        "WATCH the pattern. REPEAT it on the keypad.",
                        "Each lock you crack makes the next pattern longer."
                    },
                    emphasize = new[] { "WATCH", "REPEAT" }
                },
                countdownBeats = new[] { "READY...", "SET..." },
                countdownSlamBeat = "HACK!",
                notes = "Sidecar copy for Gate Drone lock-1 story intro. Definition theme slot TBD."
            };
        }
    }
}
