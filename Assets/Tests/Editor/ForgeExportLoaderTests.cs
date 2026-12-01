using System.IO;
using System.Collections.Generic;
using NUnit.Framework;
using NeonRecall.IndieForge;
using NeonRecall.Shell.GateHack;
using NeonRecall.Shell.Framework;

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

        [Test]
        public void Prefers_Manifest_Storyboards_And_Maps_V2_Gate_Clips()
        {
            var loader = ForgeExportLoader.LoadOrThrow();
            Assert.IsTrue(ForgeExportLoader.HasManifestStoryboards(loader.Manifest));

            Assert.AreEqual("3a1883ae-9923-446c-a8f0-16a5d6559c04",
                loader.GetShotByNameOrThrow(PresentationShotCues.Hit).background.clipId);
            Assert.AreEqual("7f6e5d9a-853f-4b34-a46f-d39d67b2cb99",
                loader.GetShotByNameOrThrow(PresentationShotCues.VsIntro).background.clipId);
            Assert.AreEqual("9ea13fd5-6ec6-44c9-8312-038dde6ba2d3",
                loader.GetShotByNameOrThrow(PresentationShotCues.FinisherKo).background.clipId);
            Assert.AreEqual("319f2c7f-3a02-49f5-af00-53e12458a519",
                loader.GetShotByNameOrThrow(PresentationShotCues.Defeat).background.clipId);

            var miss = loader.GetShotByNameOrThrow(PresentationShotCues.Miss);
            Assert.IsTrue(miss.background == null || string.IsNullOrEmpty(miss.background.clipId),
                "Miss has no clip and must skip cleanly");
            Assert.AreEqual(0, miss.audioBlocks.Count, "do not invent Miss audio when the manifest has no audioTrack");

            var establish = loader.GetShotByNameOrThrow(PresentationShotCues.Establish);
            Assert.AreEqual("1fc48973-4ea6-5e13-8f38-2ad0668d2db2", establish.background.visualAssetId);
            Assert.AreEqual("library/backgrounds/1793895282747-01_establish.png", establish.background.image);
            Assert.AreEqual(0, establish.audioBlocks.Count);

            // Old test clips stay in the catalog but no shot references them.
            Assert.IsTrue(loader.Clips.ContainsKey("ef59207f-d87d-463b-abcb-7276bb7f9599"));
            Assert.IsTrue(loader.Clips.ContainsKey("e98b0a86-1ff5-49d9-af0a-3e7fae8bce7f"));
            foreach (var shot in loader.Storyboard.shots)
            {
                var clip = shot.background != null ? shot.background.clipId : null;
                Assert.AreNotEqual("ef59207f-d87d-463b-abcb-7276bb7f9599", clip);
                Assert.AreNotEqual("e98b0a86-1ff5-49d9-af0a-3e7fae8bce7f", clip);
            }
        }

        [Test]
        public void Cue_Names_Resolve_From_Manifest_Gate_Storyboard()
        {
            var loader = ForgeExportLoader.LoadOrThrow();
            string[] names =
            {
                PresentationShotCues.Establish, PresentationShotCues.VsIntro,
                PresentationShotCues.WatchPattern, PresentationShotCues.PlayerInput,
                PresentationShotCues.Hit, PresentationShotCues.Miss,
                PresentationShotCues.FinisherKo, PresentationShotCues.Defeat
            };
            foreach (var name in names)
            {
                Assert.DoesNotThrow(() => loader.GetShotByNameOrThrow(name), name);
            }
        }

        [Test]
        public void HasManifestStoryboards_False_When_No_Shots_Gate_Wins_Name_Collisions()
        {
            Assert.IsFalse(ForgeExportLoader.HasManifestStoryboards(null));
            Assert.IsFalse(ForgeExportLoader.HasManifestStoryboards(new ExportManifest()));
            Assert.IsFalse(ForgeExportLoader.HasManifestStoryboards(new ExportManifest
            {
                storyboards = new List<ExportStoryboardRef> { new ExportStoryboardRef { name = "Empty" } }
            }));

            var mapped = ForgeExportLoader.MapStoryboardsFromManifest(new ExportManifest
            {
                storyboards = new List<ExportStoryboardRef>
                {
                    new ExportStoryboardRef
                    {
                        id = "other",
                        name = "Other",
                        shots = new List<ExportShot> { new ExportShot { id = "s1", name = "Hit", backgroundClipId = "old" } }
                    },
                    new ExportStoryboardRef
                    {
                        id = PresentationShotCues.StoryboardId,
                        name = "Gate",
                        shots = new List<ExportShot>
                        {
                            new ExportShot { id = "s2", name = "Hit", backgroundClipId = "v2-hit" },
                            new ExportShot { id = "s3", name = "Miss" }
                        }
                    }
                }
            });
            // First name wins (Gate is mapped first), matching cue lookup.
            StoryboardShot hit = null, miss = null;
            foreach (var shot in mapped.shots)
            {
                if (shot.name == "Hit" && hit == null) hit = shot;
                if (shot.name == "Miss" && miss == null) miss = shot;
            }
            Assert.AreEqual("v2-hit", hit.background.clipId, "Gate storyboard wins name collisions");
            Assert.IsNull(miss.background, "a shot with no clip has no background and is skipped cleanly");
            Assert.AreEqual(0, miss.audioBlocks.Count);
        }
    }
}
