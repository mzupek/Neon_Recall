using System.Collections.Generic;
using NeonRecall.IndieForge;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NeonRecall.Tests.EditMode
{
    public class ShotCalloutTests
    {
        private static ExportCallout C(
            string id,
            string text,
            string kind = "bubble",
            int? order = null,
            float? ax = null,
            float? ay = null,
            float startMs = 0f,
            float durationMs = 0f,
            string tailLayerId = null)
        {
            return new ExportCallout
            {
                id = id,
                kind = kind,
                text = text,
                order = order,
                anchor = ax.HasValue || ay.HasValue
                    ? new ExportCalloutAnchor { x = ax ?? 0.5f, y = ay ?? 0.2f }
                    : new ExportCalloutAnchor { x = 0.5f, y = 0.2f },
                startMs = startMs,
                durationMs = durationMs,
                tailLayerId = tailLayerId
            };
        }

        // ---------- mapping ----------

        [Test]
        public void MapCallouts_Sorts_By_Order_Then_Array_Index()
        {
            var mapped = ForgeExportLoader.MapCallouts(new List<ExportCallout>
            {
                C("c-b", "Callout two", order: 2),
                C("c-a", "Callout one", order: 0),
                C("c-c", "Callout three", order: 1)
            });
            Assert.AreEqual(3, mapped.Count);
            Assert.AreEqual("Callout one", mapped[0].text);
            Assert.AreEqual("Callout two", mapped[2].text);
            Assert.AreEqual("Callout three", mapped[1].text);
            Assert.AreEqual(0, mapped[0].order);
            Assert.AreEqual(1, mapped[1].order);
            Assert.AreEqual(2, mapped[2].order);
        }

        [Test]
        public void MapCallouts_Falls_Back_To_Array_Order_When_Order_Is_Missing()
        {
            var mapped = ForgeExportLoader.MapCallouts(new List<ExportCallout>
            {
                C("a", "Callout one"),
                C("b", "Callout two"),
                C("c", "Callout three")
            });
            CollectionAssert.AreEqual(new[] { "Callout one", "Callout two", "Callout three" }, mapped.ConvertAll(x => x.text));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, mapped.ConvertAll(x => x.order));
        }

        [Test]
        public void MapCallouts_Ignores_Timed_Fields_When_Sorting()
        {
            var mapped = ForgeExportLoader.MapCallouts(new List<ExportCallout>
            {
                C("late", "Callout one", order: 0, startMs: 9000f, durationMs: 100f),
                C("early", "Callout two", order: 1, startMs: 0f, durationMs: 8000f)
            });
            Assert.AreEqual("Callout one", mapped[0].text, "order wins; startMs is ignored");
            Assert.AreEqual("Callout two", mapped[1].text);
        }

        [Test]
        public void MapCallout_Applies_Safe_Defaults()
        {
            var unknown = ForgeExportLoader.MapCallout(C("k", "Callout one", kind: "whisper", ax: -1f, ay: 2f), 4);
            Assert.AreEqual(StoryboardCalloutKind.Bubble, unknown.kind);
            Assert.AreEqual(0.5f, unknown.anchorX);
            Assert.AreEqual(0.2f, unknown.anchorY);
            Assert.AreEqual(4, unknown.order);

            var caption = ForgeExportLoader.MapCallout(new ExportCallout
            {
                id = "cap",
                kind = "caption",
                text = "Callout two",
                tailLayerId = "layer-1",
                tailTargetId = "layer-1",
                tailTargetKind = "layer",
                fontRef = "missing-font",
                paletteRef = "missing-palette",
                styleKey = "shout"
            });
            Assert.AreEqual(StoryboardCalloutKind.Caption, caption.kind);
            Assert.IsNull(caption.tailLayerId, "a caption gets no tail");
            Assert.AreEqual("shout", caption.styleKey, "unknown style refs are kept for the view, which uses defaults");

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("empty text"));
            Assert.IsNull(ForgeExportLoader.MapCallout(C("empty", "   ")));
            Assert.AreEqual(0, ForgeExportLoader.MapCallouts(null).Count);
            Assert.AreEqual(0, ForgeExportLoader.MapCallouts(new List<ExportCallout>()).Count);
        }

        [Test]
        public void MapCallouts_Matches_Forge_Official_Shape_And_Ignores_Stray_Timing_Keys()
        {
            // Shape from IndieForgeAI EXPORT.md / docs/samples/export-callouts (35ffa50, 6b34b77):
            // required order/id/kind/text/anchor; optional speaker, tails (together, never on caption),
            // style/font/palette, dialogue/line. No startMs, durationMs, or calloutAdvance.
            var official = new List<ExportCallout>
            {
                new ExportCallout
                {
                    anchor = new ExportCalloutAnchor { x = 0.5f, y = 0.08f },
                    id = "callout-caption",
                    kind = "caption",
                    order = 0,
                    styleKey = "narration",
                    text = "Callout one"
                },
                new ExportCallout
                {
                    anchor = new ExportCalloutAnchor { x = 0.62f, y = 0.18f },
                    dialogueId = "dlg-intro",
                    id = "callout-bubble",
                    kind = "bubble",
                    lineId = "greet",
                    order = 1,
                    speakerCharacterId = "char-guide",
                    styleKey = "shout",
                    tailLayerId = "layer-guide-top",
                    tailTargetId = "char-guide",
                    tailTargetKind = "character",
                    text = "Callout two"
                },
                new ExportCallout
                {
                    anchor = new ExportCalloutAnchor { x = 0.8f, y = 0.25f },
                    fontRef = "default",
                    id = "callout-thought",
                    kind = "thought",
                    order = 2,
                    paletteRef = "default",
                    tailLayerId = "layer-prop",
                    tailTargetId = "layer-prop",
                    tailTargetKind = "layer",
                    text = "Callout three"
                }
            };
            var mapped = ForgeExportLoader.MapCallouts(official);
            Assert.AreEqual(3, mapped.Count);
            CollectionAssert.AreEqual(new[] { "Callout one", "Callout two", "Callout three" }, mapped.ConvertAll(x => x.text));
            Assert.AreEqual(StoryboardCalloutKind.Caption, mapped[0].kind);
            Assert.IsNull(mapped[0].tailLayerId);
            Assert.AreEqual(StoryboardCalloutKind.Bubble, mapped[1].kind);
            Assert.AreEqual("layer-guide-top", mapped[1].tailLayerId);
            Assert.AreEqual("char-guide", mapped[1].speakerCharacterId);
            Assert.AreEqual("dlg-intro", mapped[1].dialogueId);
            Assert.AreEqual("greet", mapped[1].lineId);
            Assert.AreEqual(StoryboardCalloutKind.Thought, mapped[2].kind);
            Assert.AreEqual("layer-prop", mapped[2].tailLayerId);
            Assert.AreEqual("default", mapped[2].fontRef);
            Assert.AreEqual("default", mapped[2].paletteRef);

            official[0].startMs = 9000f;
            official[0].durationMs = 2500f;
            official[2].startMs = 0f;
            official[2].durationMs = 100f;
            var again = ForgeExportLoader.MapCallouts(official);
            CollectionAssert.AreEqual(new[] { "Callout one", "Callout two", "Callout three" }, again.ConvertAll(x => x.text), "stray startMs/durationMs are ignored");
        }

        [Test]
        public void MapShot_Copies_Callouts_And_Does_Not_Keep_Timings_On_The_Runtime_Type()
        {
            var shot = ForgeExportLoader.MapShot(new ExportShot
            {
                id = "s",
                name = "Screen 1",
                durationSec = 5f,
                callouts = new List<ExportCallout>
                {
                    C("c1", "Callout one", order: 1, startMs: 400f, durationMs: 2000f),
                    C("c0", "Callout zero", order: 0, startMs: 0f, durationMs: 100f)
                }
            });
            Assert.AreEqual(2, shot.callouts.Count);
            Assert.AreEqual("Callout zero", shot.callouts[0].text);
            Assert.AreEqual("Callout one", shot.callouts[1].text);
            Assert.IsNull(shot.callouts[0].GetType().GetField("startMs"));
            Assert.IsNull(shot.callouts[0].GetType().GetField("durationMs"));
        }

        // ---------- state machine ----------

        [Test]
        public void Playback_Types_Completes_And_Advances_Only_On_Tap()
        {
            var play = new ShotCalloutPlayback();
            play.Begin(new List<StoryboardCallout>
            {
                new StoryboardCallout { id = "1", text = "Callout one" },
                new StoryboardCallout { id = "2", text = "Callout two" },
                new StoryboardCallout { id = "3", text = "Callout three" }
            });
            Assert.AreEqual(ShotCalloutPlayback.Phase.Typing, play.CurrentPhase);
            Assert.AreEqual(0, play.Index);
            Assert.AreEqual("", play.VisibleText);

            play.Tick(1f / ShotCalloutPlayback.CharsPerSec);
            Assert.AreEqual("C", play.VisibleText);
            Assert.AreEqual(ShotCalloutPlayback.Phase.Typing, play.CurrentPhase);

            var mid = play.Tap();
            Assert.AreEqual(ShotCalloutPlayback.TapResult.CompletedLine, mid);
            Assert.AreEqual(ShotCalloutPlayback.Phase.Complete, play.CurrentPhase);
            Assert.AreEqual("Callout one", play.VisibleText);
            Assert.IsTrue(play.ShowAdvanceMarker);
            Assert.AreEqual(0, play.Index, "completing a line does not skip ahead");

            // A second tap without a debounce in the machine would go next; the director enforces debounce.
            Assert.AreEqual(ShotCalloutPlayback.TapResult.NextCallout, play.Tap());
            Assert.AreEqual(1, play.Index);
            Assert.AreEqual("Callout two", play.FullText);
            Assert.AreEqual(ShotCalloutPlayback.Phase.Typing, play.CurrentPhase);
            Assert.IsFalse(play.ShowAdvanceMarker);

            play.Tick(10f);
            Assert.AreEqual(ShotCalloutPlayback.Phase.Complete, play.CurrentPhase);
            Assert.AreEqual("Callout two", play.VisibleText);
            Assert.AreEqual(ShotCalloutPlayback.TapResult.NextCallout, play.Tap());
            Assert.AreEqual(2, play.Index);
            play.Tap(); // complete three
            Assert.AreEqual("Callout three", play.VisibleText);
            Assert.AreEqual(ShotCalloutPlayback.TapResult.AdvanceShot, play.Tap());
            Assert.IsTrue(play.IsDone);
            Assert.AreEqual(2, play.Index);
            Assert.AreEqual(ShotCalloutPlayback.TapResult.AdvanceShot, play.Tap(), "further taps keep asking to advance the shot");
        }

        [Test]
        public void Playback_Empty_List_Advances_On_First_Tap()
        {
            var play = new ShotCalloutPlayback();
            play.Begin(null);
            Assert.IsTrue(play.IsDone);
            Assert.AreEqual(0, play.Count);
            Assert.AreEqual(ShotCalloutPlayback.TapResult.AdvanceShot, play.Tap());
        }

        [Test]
        public void Playback_Does_Not_Auto_Advance_When_Typing_Finishes()
        {
            var play = new ShotCalloutPlayback();
            play.Begin(new[] { new StoryboardCallout { text = "Hi" }, new StoryboardCallout { text = "Callout two" } });
            play.Tick(10f);
            Assert.AreEqual(ShotCalloutPlayback.Phase.Complete, play.CurrentPhase);
            Assert.AreEqual(0, play.Index);
            Assert.AreEqual("Hi", play.VisibleText);
        }

        // ---------- geometry ----------

        private static readonly object[] Screens =
        {
            new object[] { "Landscape_1920x1080", 1920, 1080, new Rect(0, 0, 1920, 1080) },
            new object[] { "Portrait_1080x2400", 1080, 2400, new Rect(0, 0, 1080, 2400) },
            new object[] { "LandscapePhone_2400x1080", 2400, 1080, new Rect(0, 0, 2400, 1080) }
        };

        [TestCaseSource(nameof(Screens))]
        public void Callout_Box_Fits_Safe_Area_And_Clears_The_Prompt(string name, int w, int h, Rect safePx)
        {
            var safe = PhoneLayout.SafeRefSize(safePx, w, h);
            var box = PhoneLayout.Callout.Place(
                safe,
                new Vector2(0.95f, 0.02f),
                "Callout one is a short fixture line.",
                hasSpeaker: true,
                hasMarker: true,
                wantTail: true,
                tailAnchorYDown: new Vector2(0.2f, 0.8f),
                screenW: w,
                screenH: h,
                safePx: safePx);

            Assert.AreEqual(PhoneLayout.CalloutFontSize, box.FontSize);
            Assert.GreaterOrEqual(box.FontSize, PhoneLayout.CalloutMinFontSize);
            Assert.LessOrEqual(box.FontSize, PhoneLayout.CalloutFontSizeMax);
            Assert.LessOrEqual(box.Rect.width, box.MaxWidth + 0.01f);
            Assert.LessOrEqual(box.MaxWidth, safe.x * PhoneLayout.CalloutMaxWidthFrac + 0.01f);

            var allowed = PhoneLayout.Callout.AllowedRect(safe);
            Assert.GreaterOrEqual(box.Rect.xMin, allowed.xMin - 0.01f, name + " left");
            Assert.LessOrEqual(box.Rect.xMax, allowed.xMax + 0.01f, name + " right");
            Assert.GreaterOrEqual(box.Rect.yMin, allowed.yMin - 0.01f, name + " above the prompt band");
            Assert.LessOrEqual(box.Rect.yMax, allowed.yMax + 0.01f, name + " below the title band");
            Assert.IsTrue(box.HasTail, name + " tail toward the authored layer point");

            var promptTop = PhoneLayout.World1.Prompt.Y * safe.y + PhoneLayout.World1.Prompt.H * safe.y;
            Assert.GreaterOrEqual(box.Rect.yMin, promptTop - 0.01f, name + " clears World1.Prompt");
        }

        [Test]
        public void Callout_Without_A_Layer_Has_No_Tail()
        {
            var safe = PhoneLayout.SafeRefSize(new Rect(0, 0, 1920, 1080), 1920, 1080);
            var box = PhoneLayout.Callout.Place(safe, new Vector2(0.5f, 0.2f), "Callout one", false, true, true, null, 1920, 1080, new Rect(0, 0, 1920, 1080));
            Assert.IsFalse(box.HasTail);
        }
    }
}
