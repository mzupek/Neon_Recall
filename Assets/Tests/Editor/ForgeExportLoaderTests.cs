using System.IO;
using NUnit.Framework;
using NeonRecall.IndieForge;
using NeonRecall.Shell.GateHack;

namespace NeonRecall.Tests.EditMode
{
    public class ForgeExportLoaderTests
    {
        [Test]
        public void Loader_ResolvesEveryReferencedId()
        {
            string root = ForgeExportLoader.DefaultExportRoot;
            Assert.IsTrue(Directory.Exists(root), $"Export missing at {root}");

            var loader = ForgeExportLoader.LoadOrThrow(root);
            Assert.IsNotNull(loader.Manifest);
            Assert.IsNotNull(loader.Storyboard);
            Assert.GreaterOrEqual(loader.Storyboard.shots.Count, 8);
            Assert.IsNotNull(loader.GetShotByNameOrThrow("Watch Pattern"));
            Assert.IsNotNull(loader.FindAssetByNameContains("Lock Strip Housing"));
            Assert.IsNotNull(loader.FindAssetByNameContains("Power Fault Warning"));
            Assert.IsNotNull(loader.FindAudioByNameContains("Tone 05"));
            Assert.DoesNotThrow(() => loader.LoadCharacterSlotTexture(loader.HeroCharacterId, "ready"));
            Assert.DoesNotThrow(() => loader.LoadCharacterSlotTexture(loader.DroneCharacterId, "hurt"));
        }

        [Test]
        public void GateHackTuning_PatternLengthsAre_3_4_5()
        {
            var tuning = GateHackTuning.CreateDefault();
            Assert.AreEqual(3, tuning.PatternLengthForLock(0));
            Assert.AreEqual(4, tuning.PatternLengthForLock(1));
            Assert.AreEqual(5, tuning.PatternLengthForLock(2));
            CollectionAssert.AreEqual(new[] { 1, 5, 7 }, tuning.authoredPatternSeed);
        }
    }
}
