using System.IO;
using NUnit.Framework;
using NeonRecall.IndieForge;
using NeonRecall.Shell.GateHack;
using UnityEngine;

namespace NeonRecall.Tests.EditMode
{
    public class GateKeypadAudioTests
    {
        [Test]
        public void Resources_Contain_AllNineTones_AndPress()
        {
            for (int n = 1; n <= 9; n++)
            {
                var tone = GateKeypadAudio.LoadToneOrThrow(n);
                Assert.IsNotNull(tone, $"Tone_0{n}");
            }
            Assert.IsNotNull(GateKeypadAudio.LoadPressOrThrow());
        }

        [Test]
        public void ButtonFive_MapsTo_Tone05_NotTone02()
        {
            var tone5 = GateKeypadAudio.LoadToneOrThrow(5);
            var tone2 = GateKeypadAudio.LoadToneOrThrow(2);
            Assert.AreNotSame(tone2, tone5);
            Assert.IsTrue(tone5.name.IndexOf("05") >= 0 || tone5.name.IndexOf("Tone_05") >= 0 ||
                          tone5.name.IndexOf("7c8ada05") >= 0 || tone5.name == "Tone_05",
                $"Unexpected Tone 05 clip name: {tone5.name}");
        }

        [Test]
        public void ForgeExport_ListsAllKeypadTonesAndPress()
        {
            var loader = ForgeExportLoader.LoadOrThrow();
            for (int n = 1; n <= 9; n++)
            {
                Assert.IsNotNull(loader.FindAudioByNameContains($"Tone 0{n}"), $"Forge Tone 0{n}");
            }
            Assert.IsNotNull(loader.FindAudioByNameContains("Keypad Press"));
        }

        [Test]
        public void BattleMoments_ResolveAuthoredMedia()
        {
            var loader = ForgeExportLoader.LoadOrThrow();

            var vs = loader.GetShotByNameOrThrow("VS Intro");
            Assert.IsNotNull(vs.background);
            Assert.IsFalse(string.IsNullOrEmpty(vs.background.image));
            Assert.IsTrue(File.Exists(Path.Combine(loader.Root, vs.background.image.Replace('/', Path.DirectorySeparatorChar))));

            var hit = loader.GetShotByNameOrThrow("Hit");
            Assert.IsFalse(string.IsNullOrEmpty(hit.background.clipId));
            Assert.DoesNotThrow(() => loader.GetClipAbsolutePath(hit.background.clipId));

            var miss = loader.GetShotByNameOrThrow("Miss");
            Assert.IsTrue(miss.background == null || string.IsNullOrEmpty(miss.background.clipId),
                "Miss has no authored clip; the cue skips the video cleanly");

            var finisher = loader.GetShotByNameOrThrow("Finisher KO");
            Assert.IsFalse(string.IsNullOrEmpty(finisher.background.image));
            Assert.IsTrue(File.Exists(Path.Combine(loader.Root, finisher.background.image.Replace('/', Path.DirectorySeparatorChar))));

            var defeat = loader.GetShotByNameOrThrow("Defeat");
            Assert.IsFalse(string.IsNullOrEmpty(defeat.background.image));
            Assert.IsTrue(File.Exists(Path.Combine(loader.Root, defeat.background.image.Replace('/', Path.DirectorySeparatorChar))));

            Assert.DoesNotThrow(() => loader.LoadCharacterSlotTexture(loader.HeroCharacterId, "win"));
            Assert.DoesNotThrow(() => loader.LoadCharacterSlotTexture(loader.DroneCharacterId, "defeat"));
            Assert.IsNotNull(loader.FindPresetByType("versus"));
            Assert.IsNotNull(loader.FindPresetByType("zoom_punch"));
            Assert.IsNotNull(loader.FindPresetByType("flash"));
            Assert.IsNotNull(loader.FindPresetByType("shake"));
        }

        [Test]
        public void NoTone01Fallback_WhenToneMissingWouldThrow()
        {
            // ResolveTone path uses LoadToneOrThrow — all 1..9 must resolve independently.
            for (int n = 1; n <= 9; n++)
            {
                Assert.DoesNotThrow(() => GateKeypadAudio.LoadToneOrThrow(n));
            }
        }
    }
}
