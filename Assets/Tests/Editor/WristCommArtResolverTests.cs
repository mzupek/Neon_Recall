using System.Collections.Generic;
using NUnit.Framework;
using NeonRecall.IndieForge;
using NeonRecall.Shell.Framework;

namespace NeonRecall.Tests.EditMode
{
    public class WristCommArtResolverTests
    {
        [Test]
        public void Empty_Catalog_Falls_Back_To_No_Art()
        {
            var r = WristCommArtResolver.Resolve(null);
            Assert.IsFalse(r.HasFrame);
            Assert.IsNull(r.Pad(1));
            r = WristCommArtResolver.Resolve(new List<StoryboardAsset>());
            Assert.IsFalse(r.HasFrame);
            Assert.AreEqual(0, r.Pads.Count);
        }

        [Test]
        public void Matches_Frame_By_Id_Or_Name_And_Pads_By_Ph_Comm_Pad_Name()
        {
            var assets = new List<StoryboardAsset>
            {
                new StoryboardAsset { id = WristCommArtResolver.HudFrameId, name = "Something Else" },
                new StoryboardAsset { id = "pad-1", name = "PH Comm Pad 1" },
                new StoryboardAsset { id = "pad-8", name = "PH Comm Pad 8" },
                new StoryboardAsset { id = "unrelated", name = "Lock Strip Housing" }
            };
            var r = WristCommArtResolver.Resolve(assets);
            Assert.AreEqual(WristCommArtResolver.HudFrameId, r.Frame.id);
            Assert.AreEqual("pad-1", r.Pad(1).id);
            Assert.AreEqual("pad-8", r.Pad(8).id);
            Assert.IsNull(r.Pad(2));

            r = WristCommArtResolver.Resolve(new List<StoryboardAsset>
            {
                new StoryboardAsset { id = "other-id", name = WristCommArtResolver.HudFrameName }
            });
            Assert.AreEqual("other-id", r.Frame.id);
        }

        [Test]
        public void Matches_Tagged_Assets_When_Names_Are_Loose()
        {
            var r = WristCommArtResolver.Resolve(new List<StoryboardAsset>
            {
                new StoryboardAsset
                {
                    id = "frame-tag",
                    name = "Wrist gadget HUD Frame",
                    tags = new List<string> { "placeholder" }
                },
                new StoryboardAsset
                {
                    id = "pad-3-tag",
                    name = "Comm Pad 3",
                    tags = new List<string> { "mvp", "comm" }
                }
            });
            Assert.AreEqual("frame-tag", r.Frame.id);
            Assert.AreEqual("pad-3-tag", r.Pad(3).id);
        }

        [Test]
        public void Live_Export_Resolves_Hud_Frame_And_Pads_1_Through_8()
        {
            var loader = ForgeExportLoader.LoadOrThrow();
            var r = WristCommArtResolver.Resolve(loader.Assets.Values);
            Assert.IsTrue(r.HasFrame);
            Assert.AreEqual(WristCommArtResolver.HudFrameId, r.Frame.id);
            StringAssert.AreEqualIgnoringCase(WristCommArtResolver.HudFrameName, r.Frame.name);
            for (int n = 1; n <= 8; n++)
            {
                Assert.IsNotNull(r.Pad(n), "PH Comm Pad " + n);
                StringAssert.AreEqualIgnoringCase("PH Comm Pad " + n, r.Pad(n).name);
                Assert.DoesNotThrow(() => loader.LoadAssetImage(r.Pad(n).id));
                Assert.DoesNotThrow(() => loader.LoadAssetStateTexture(r.Pad(n).id, "Idle"));
                Assert.DoesNotThrow(() => loader.LoadAssetStateTexture(r.Pad(n).id, "Lit"));
            }
            Assert.DoesNotThrow(() => loader.LoadAssetImage(r.Frame.id));
        }
    }
}
