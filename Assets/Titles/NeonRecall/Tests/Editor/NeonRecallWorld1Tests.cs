using System;
using System.Collections.Generic;
using System.Linq;
using AdventureLens.Core.Content;
using AdventureLens.Core.Flow;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.CommBoard;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;
using NUnit.Framework;
using UnityEngine;

namespace NeonRecall.Title.Tests
{
    /// <summary>
    /// World 1 routing (Title Start → intro → mentor → hover runs + lock-ins → Gate approach → two-phase Gate → Results), driven
    /// through the same World1Flow the Adventure_World1 scene runs, on the real baked content.
    /// </summary>
    public class NeonRecallWorld1Tests
    {
        private const string HoverKey = "enc-hover-test";
        private const string LockInKey = "enc-comm-hover-lockin";

        private ContentDatabase _db;

        [SetUp]
        public void SetUp()
        {
            NeonRecallContent.ResetCache();
            _db = NeonRecallContent.Database;
            Assert.IsNotNull(_db, "baked NeonRecallContent.asset not reachable");
            AdventureSessionService.ResetForTests();
            World1HoverConfig.UseTestTrack = true;
        }

        [TearDown]
        public void TearDown()
        {
            World1HoverConfig.UseTestTrack = false;
            AdventureSessionService.ResetForTests();
        }

        [Test]
        public void Sequence_Order_Comes_From_Baked_World1()
        {
            var world = _db.FindWorld(_db.header.startWorldId);
            Assert.IsNotNull(world, "start world");
            var steps = World1Sequence.Build(_db, world.id);
            CollectionAssert.AreEqual(
                new[] { World1StepKind.Cutscene, World1StepKind.Cutscene, World1StepKind.HoverChain, World1StepKind.GateApproach, World1StepKind.Battle },
                steps.Select(s => s.Kind).ToArray(), string.Join(" > ", steps));
            Assert.AreEqual(world.entrySceneId, steps[0].SceneId, "the world entry scene (Intro) first");
            StringAssert.StartsWith("2e254fb5", steps[0].SceneId);
            Assert.AreEqual(_db.FindStage("meet_your_mentor").entrySceneId, steps[1].SceneId, "mentor before the hover chain");
            StringAssert.StartsWith("726c72b9", steps[1].SceneId);
            Assert.IsTrue(steps[1].IsMentor);
            Assert.AreEqual(_db.FindEncounter(HoverKey).id, steps[2].EncounterId);
            Assert.AreEqual(World1Sequence.GateApproachLabel, steps[3].Label);
            Assert.AreEqual(_db.FindEncounter(NeonRecallContent.GateDroneEncounterKey).id, steps[4].EncounterId, "the two-phase Gate last");
            Assert.AreEqual(2, _db.FindEncounter(NeonRecallContent.GateDroneEncounterKey).phases.Count);
        }

        [Test]
        public void New_Game_Plays_Intro_Mentor_Four_Hover_Runs_Each_Unlocking_One_Pad_Then_Approach_Then_Gate()
        {
            var session = AdventureSessionService.StartNew();
            var flow = new World1Flow(session);
            Assert.IsFalse(flow.IsReplay);
            flow.Start();
            Assert.AreEqual(World1FlowState.Cutscene, flow.State);
            flow.CompleteCutscene();
            Assert.AreEqual(World1FlowState.Cutscene, flow.State, "mentor before hover");
            Assert.AreEqual(_db.FindStage("meet_your_mentor").entrySceneId, flow.CurrentStep.SceneId);
            flow.CompleteCutscene();

            var hover = _db.FindEncounter(HoverKey);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, session.Comm.UnlockedPadList().OrderBy(p => p).ToArray(), "pads 1-4 at start");
            for (int i = 0; i < hover.lockInSetIds.Count; i++)
            {
                Assert.AreEqual(World1FlowState.HoverRun, flow.State, $"hover run {i + 1}");
                var set = _db.FindShardSet(hover.lockInSetIds[i]);
                Assert.AreEqual(set.id, flow.Chain.CurrentSetId);
                Assert.AreEqual(set.sequenceLength, flow.HoverRun.Checkpoints, "checkpoints = the set's sequenceLength");
                DriveHoverRun(flow);

                Assert.AreEqual(World1FlowState.LockIn, flow.State, $"lock-in {i + 1}");
                Assert.AreEqual(4 + i, session.Comm.PadCount, "no pad before its lock-in");
                DriveLockIn(flow, win: true);
                CollectionAssert.AreEqual(new[] { 5 + i }, flow.LastPadsUnlocked, $"lock-in {i + 1} unlocks pad {5 + i}");
                Assert.IsTrue(session.Comm.IsPadUnlocked(5 + i));
                Assert.AreEqual(5 + i, session.Comm.PadCount);
            }

            Assert.AreEqual(World1FlowState.GateApproach, flow.State, "Gate approach after the hover chain");
            Assert.IsTrue(session.IsCleared(hover.id));
            Assert.IsTrue(session.Flags.GetBool("hoverboard_test_passed"), "hover onWin ran through the effect engine");
            Assert.IsTrue(session.Comm.IsPowerAvailable(session.Comm.EchoPower.id), "Pattern Echo unlocks with the hover flag");

            flow.CollectApproachShard();
            flow.CompleteGateApproach();
            Assert.AreEqual(World1FlowState.BattleRequested, flow.State);
            Assert.AreEqual(_db.FindEncounter(NeonRecallContent.GateDroneEncounterKey).id, flow.CurrentStep.EncounterId);

            var log = flow.Log.Select(l => l.Split(':')[0]).ToArray();
            CollectionAssert.AreEqual(new[]
            {
                "Cutscene", "Cutscene", "HoverRun", "LockIn", "HoverRun", "LockIn", "HoverRun", "LockIn", "HoverRun", "LockIn", "Cleared", "GateApproach", "ApproachShard", "Battle"
            }, log, string.Join(" > ", flow.Log));
        }

        [Test]
        public void Gate_Win_Exits_To_Results_And_Clears_The_Gate()
        {
            var session = AdventureSessionService.StartNew();
            var outcome = RunGate(session, win: true, out var began);
            Assert.IsTrue(began);
            Assert.IsTrue(outcome.Won);
            Assert.AreEqual(EncounterExit.Results, outcome.Exit, "a Gate win routes to Results");
            Assert.IsTrue(session.IsCleared(_db.FindEncounter(NeonRecallContent.GateDroneEncounterKey).id));
        }

        [Test]
        public void Gate_Loss_Continue_Returns_To_World_Start_And_Skips_Cleared_Hover_Chain()
        {
            var session = AdventureSessionService.StartNew();
            var flow = new World1Flow(session);
            PlayToBattle(flow);
            Assert.AreEqual(8, session.Comm.PadCount);

            var lost = RunGate(session, win: false, out _);
            Assert.AreEqual(EncounterExit.ContinueScreen, lost.Exit, "a Gate loss shows the continue prompt");
            AdventureSessionService.RecordLoss(NeonRecallContent.GateDroneEncounterKey);

            var target = AdventureSessionService.ContinueToWorldStart(AdventureSessionService.LastLostEncounterKey);
            Assert.AreEqual(_db.FindWorld(_db.header.startWorldId).entrySceneId, target.SceneId, "continue goes to the world start");
            Assert.AreEqual(1, session.Continues);

            var replay = new World1Flow(AdventureSessionService.Current);
            Assert.IsTrue(replay.IsReplay);
            replay.Start();
            Assert.AreEqual(World1FlowState.Cutscene, replay.State);
            Assert.AreEqual(target.SceneId, replay.CurrentStep.SceneId);
            replay.CompleteCutscene();
            Assert.AreEqual(World1FlowState.Cutscene, replay.State, "cleared hover chain skipped: mentor still plays");
            Assert.AreEqual(_db.FindStage("meet_your_mentor").entrySceneId, replay.CurrentStep.SceneId);
            replay.CompleteCutscene();
            Assert.Contains("Skipped:" + _db.FindEncounter(HoverKey).id, replay.Log.ToList());
            Assert.AreEqual(World1FlowState.GateApproach, replay.State);
            replay.CompleteGateApproach();
            Assert.AreEqual(World1FlowState.BattleRequested, replay.State);
            Assert.AreEqual(8, session.Comm.PadCount, "pads earned before the Gate loss are kept");

            // The Gate was not won, so the replay plays it again.
            RunGate(session, win: true, out var began);
            Assert.IsTrue(began, "the uncleared Gate is not skipped on replay");
        }

        [Test]
        public void LockIn_Loss_Continue_Restarts_Hover_And_Resets_Board_To_Four()
        {
            var session = AdventureSessionService.StartNew();
            var hover = _db.FindEncounter(HoverKey);
            var flow = new World1Flow(session);
            flow.Start();
            CompleteOpeningCutscenes(flow);
            DriveHoverRun(flow);
            DriveLockIn(flow, win: true);
            DriveHoverRun(flow);
            DriveLockIn(flow, win: false);
            Assert.AreEqual(World1FlowState.Lost, flow.State);
            Assert.AreEqual(LockInKey, flow.LostEncounterKey);
            Assert.AreEqual(5, session.Comm.PadCount, "the successful first lock-in still shows until Continue");

            AdventureSessionService.RecordLoss(flow.LostEncounterKey);
            var target = AdventureSessionService.ContinueToWorldStart(AdventureSessionService.LastLostEncounterKey);
            Assert.AreEqual(_db.FindWorld(_db.header.startWorldId).entrySceneId, target.SceneId);
            Assert.AreEqual(4, session.Comm.PadCount, "hover fail Continue resets the board to 4");
            Assert.IsFalse(session.Comm.IsSetLocked(hover.lockInSetIds[0]), "successful hover sets unlock so the chain restarts");

            var replay = new World1Flow(AdventureSessionService.Current);
            replay.Start();
            CompleteOpeningCutscenes(replay);
            Assert.AreEqual(World1FlowState.HoverRun, replay.State, "the uncleared hover chain plays again");
            Assert.AreEqual(hover.lockInSetIds[0], replay.Chain.CurrentSetId, "the hover section restarts at run 1");
            Assert.AreEqual(4, replay.Chain.RemainingSets.Count);
            Assert.AreEqual(4, session.Comm.PadCount);
        }

        [Test]
        public void Hover_Run_Is_Begun_Before_The_Screen_Draws_It()
        {
            // The screen builds its lane buttons when the state turns to HoverRun. The run must already be begun
            // by then, or the lanes were hidden and the status read "lane 0" (the stuck screen).
            var session = AdventureSessionService.StartNew();
            var flow = new World1Flow(session);
            var seen = new List<string>();
            flow.StateChanged += state =>
            {
                if (state != World1FlowState.HoverRun) return;
                var run = flow.HoverRun;
                seen.Add($"lanes={run.Lanes} lit={run.TargetLane} running={run.IsRunning}");
                Assert.AreEqual(3, run.Lanes, "3 lanes when the hover state is announced");
                Assert.That(run.TargetLane, Is.InRange(1, 3), "the lit lane is 1-3, never 0");
                Assert.IsTrue(run.IsRunning);
            };
            flow.Start();
            CompleteOpeningCutscenes(flow);
            Assert.AreEqual(World1FlowState.HoverRun, flow.State);
            DriveHoverRun(flow);
            DriveLockIn(flow, win: true);
            Assert.AreEqual(2, seen.Count, "second hover run announced too: " + string.Join(" | ", seen));
        }

        [Test]
        public void Hover_Run_Lit_Lane_Is_Always_One_To_Three_Until_It_Finishes()
        {
            var session = AdventureSessionService.StartNew();
            var flow = new World1Flow(session);
            flow.Start();
            CompleteOpeningCutscenes(flow);
            var run = flow.HoverRun;
            var guard = 4000;
            while (flow.State == World1FlowState.HoverRun && run.IsRunning && guard-- > 0)
            {
                if (run.TargetLane != 0) Assert.That(run.TargetLane, Is.InRange(1, 3));
                ApplyCue(run);
                run.Tick(0.02f);
            }
            Assert.IsTrue(run.IsWon);
        }

        // ---------- phone layout: 1920x1080 landscape, 1080x2400 portrait, 2400x1080 landscape phone, with and without a notch ----------

        private static IEnumerable<TestCaseData> Screens()
        {
            yield return new TestCaseData(1920, 1080, new Rect(0, 0, 1920, 1080)).SetName("Landscape_1920x1080");
            yield return new TestCaseData(1080, 2400, new Rect(0, 0, 1080, 2400)).SetName("Portrait_1080x2400");
            yield return new TestCaseData(2400, 1080, new Rect(0, 0, 2400, 1080)).SetName("LandscapePhone_2400x1080");
            yield return new TestCaseData(1080, 2400, new Rect(0, 102, 1080, 2400 - 102 - 150)).SetName("Portrait_1080x2400_Notch");
            yield return new TestCaseData(2400, 1080, new Rect(132, 63, 2400 - 132 - 132, 1080 - 63)).SetName("LandscapePhone_Notch");
        }

        private static Vector2 SafeRef(int w, int h, Rect safe) => PhoneLayout.SafeRefSize(safe, w, h);

        private static Rect Within(Rect parent, PhoneLayout.NormRect r)
        {
            var u = r.ToUnits(new Vector2(parent.width, parent.height));
            return new Rect(parent.x + u.x, parent.y + u.y, u.width, u.height);
        }

        [TestCaseSource(nameof(Screens))]
        public void World1_Lanes_And_Pads_Are_Big_On_Screen_And_Do_Not_Overlap(int w, int h, Rect safePx)
        {
            var safe = SafeRef(w, h, safePx);
            var safeRect = new Rect(0, 0, safe.x, safe.y);
            var controls = Within(safeRect, PhoneLayout.World1.Controls);
            var bands = new[]
            {
                Within(safeRect, PhoneLayout.World1.Title), Within(safeRect, PhoneLayout.World1.Banner), Within(safeRect, PhoneLayout.World1.Status),
                controls, Within(safeRect, PhoneLayout.World1.Prompt)
            };
            for (int i = 0; i < bands.Length; i++)
            {
                Assert.IsTrue(Contains(safeRect, bands[i]), "band " + i + " inside the safe area");
                if (i > 0) Assert.GreaterOrEqual(bands[i - 1].yMin, bands[i].yMax - 0.01f, "band " + i + " is below band " + (i - 1));
            }

            foreach (var count in new[] { 1, 2, 3 })
            {
                var lanes = new List<Rect>();
                for (int i = 0; i < count; i++) lanes.Add(Within(controls, PhoneLayout.World1.Lane(i, count)));
                AssertTouchGrid(lanes, controls, $"{count} lanes");
            }

            foreach (var total in new[] { 4, 8 })
            {
                var pads = new List<Rect>();
                for (int p = 1; p <= total; p++) pads.Add(Within(controls, PhoneLayout.World1.Pad(p, total)));
                AssertTouchGrid(pads, controls, $"{total} pads");
            }
        }

        private static bool Contains(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.01f && inner.xMax <= outer.xMax + 0.01f && inner.yMin >= outer.yMin - 0.01f && inner.yMax <= outer.yMax + 0.01f;

        private static void AssertTouchGrid(List<Rect> rects, Rect container, string what)
        {
            for (int i = 0; i < rects.Count; i++)
            {
                Assert.IsTrue(Contains(container, rects[i]), $"{what}: #{i + 1} inside its area");
                Assert.GreaterOrEqual(rects[i].width, PhoneLayout.MinTouchTarget, $"{what}: #{i + 1} width {rects[i].width:0}");
                Assert.GreaterOrEqual(rects[i].height, PhoneLayout.MinTouchTarget, $"{what}: #{i + 1} height {rects[i].height:0}");
                for (int j = i + 1; j < rects.Count; j++)
                {
                    Assert.IsFalse(rects[i].Overlaps(rects[j]), $"{what}: #{i + 1} overlaps #{j + 1}");
                }
            }
        }

        [TestCaseSource(nameof(Screens))]
        public void Gate_Pad_Is_Bigger_Than_Before_Fits_The_Safe_Area_And_Clears_The_Hud(int w, int h, Rect safePx)
        {
            var safe = SafeRef(w, h, safePx);
            var l = PhoneLayout.GatePad(safe);
            Assert.Greater(l.ButtonSize, 110f, "buttons are bigger than the old 110");
            Assert.Greater(l.Size, 520f - 0.01f, "housing at least the old 520 (it only shrinks if the screen is tiny)");
            Assert.GreaterOrEqual(l.ButtonSize + 2f * l.HitPadding, PhoneLayout.MinTouchTarget, "touch area incl. padding");
            Assert.Less(l.ButtonSize + 2f * l.HitPadding, l.Pitch, "touch areas of neighbours do not overlap");
            Assert.LessOrEqual(l.Size, safe.x + 0.01f, "inside the safe width");
            // Safe area centred coordinates (y up). The pad is centred at GatePadCenterY.
            var half = l.Size * 0.5f;
            var top = PhoneLayout.GatePadCenterY + half;
            var bottom = PhoneLayout.GatePadCenterY - half;
            Assert.LessOrEqual(top, safe.y * 0.5f - 210f, "below the callout (100 high, 160 down) and the lock strip");
            Assert.GreaterOrEqual(bottom, -safe.y * 0.5f, "above the bottom edge");
            // Hero HP is bottom-left: 24..304 wide, 36..92 up. Either clear sideways or clear above it.
            var padLeftFromLeftEdge = safe.x * 0.5f - half;
            var hpTopFromBottom = 92f;
            var padBottomFromBottom = bottom + safe.y * 0.5f;
            Assert.IsTrue(padLeftFromLeftEdge >= 304f + 8f || padBottomFromBottom >= hpTopFromBottom + 8f, "keypad clears the hero HP bar");
        }

        [TestCaseSource(nameof(Screens))]
        public void Continue_Screen_Buttons_Are_Big_And_Inside_The_Card(int w, int h, Rect safePx)
        {
            var safe = SafeRef(w, h, safePx);
            var c = PhoneLayout.Continue(safe);
            Assert.LessOrEqual(c.CardSize.x, safe.x + 0.01f);
            Assert.LessOrEqual(c.CardSize.y, safe.y + 0.01f);
            Assert.GreaterOrEqual(c.ContinueButtonSize.y, 120f, "Continue was 56 high");
            Assert.GreaterOrEqual(c.ContinueButtonSize.x, 400f, "Continue was 300 wide");
            Assert.GreaterOrEqual(c.QuitButtonSize.y, 90f);
            var halfW = c.CardSize.x * 0.5f;
            var halfH = c.CardSize.y * 0.5f;
            Rect R(float y, Vector2 size) => new Rect(-size.x * 0.5f, y - size.y * 0.5f, size.x, size.y);
            var card = new Rect(-halfW, -halfH, c.CardSize.x, c.CardSize.y);
            var title = R(c.TitleY, new Vector2(c.CardSize.x - 40f, 70f));
            var body = R(c.BodyY, new Vector2(c.CardSize.x - 60f, 120f));
            var cont = R(c.ContinueY, c.ContinueButtonSize);
            var quit = R(c.QuitY, c.QuitButtonSize);
            foreach (var r in new[] { title, body, cont, quit }) Assert.IsTrue(Contains(card, r), "inside the card: " + r);
            Assert.IsFalse(title.Overlaps(body));
            Assert.IsFalse(body.Overlaps(cont));
            Assert.IsFalse(cont.Overlaps(quit));
        }

        [Test]
        public void Shell_Routes_World1_Scene()
        {
            Assert.AreEqual("Adventure_World1", ShellScenes.World1);
            Assert.AreNotEqual(ShellScenes.Walk, ShellScenes.World1);
        }

        // ---------- helpers ----------

        private static void PlayToBattle(World1Flow flow)
        {
            World1HoverConfig.UseTestTrack = true;
            flow.Start();
            var guard = 100;
            while (flow.State != World1FlowState.BattleRequested && guard-- > 0)
            {
                switch (flow.State)
                {
                    case World1FlowState.Cutscene: flow.CompleteCutscene(); break;
                    case World1FlowState.HoverRun: DriveHoverRun(flow); break;
                    case World1FlowState.LockIn: DriveLockIn(flow, true); break;
                    case World1FlowState.GateApproach: flow.CompleteGateApproach(); break;
                    default: Assert.Fail("unexpected " + flow.State); break;
                }
            }

            Assert.AreEqual(World1FlowState.BattleRequested, flow.State);
        }

        private static void CompleteOpeningCutscenes(World1Flow flow)
        {
            var guard = 8;
            while (flow.State == World1FlowState.Cutscene && guard-- > 0) flow.CompleteCutscene();
        }

        private static void DriveHoverRun(World1Flow flow)
        {
            World1HoverConfig.UseTestTrack = true;
            Assert.AreEqual(World1FlowState.HoverRun, flow.State);
            var run = flow.HoverRun;
            var guard = 4000;
            while (flow.State == World1FlowState.HoverRun && run.IsRunning && guard-- > 0)
            {
                ApplyCue(run);
                run.Tick(0.02f);
            }

            Assert.IsTrue(run.IsWon, $"run ended Distance={run.Distance} EndZ={run.EndZ} shards={run.Passed}/{run.Checkpoints} hits={run.DebrisHits}");
        }

        private static void ApplyCue(HoverRunModule run)
        {
            HoverInputCue cue;
            while ((cue = run.NextCue()) != null && run.Distance + 0.25f >= cue.Z)
            {
                switch (cue.Action)
                {
                    case HoverSteer.Left: run.SteerLeft(); break;
                    case HoverSteer.Right: run.SteerRight(); break;
                    case HoverSteer.Jump: run.Jump(); break;
                    case HoverSteer.Duck: run.Duck(); break;
                }
                run.ConsumeCue(cue);
            }
        }

        private static void DriveLockIn(World1Flow flow, bool win)
        {
            Assert.AreEqual(World1FlowState.LockIn, flow.State);
            var m = flow.LockIn;
            var guard = 1000;
            while (flow.State == World1FlowState.LockIn && guard-- > 0)
            {
                switch (m.Phase)
                {
                    case CommBoardPhase.Watch: m.FinishWatch(); break;
                    case CommBoardPhase.YourTurn:
                        var expected = m.CurrentRound.Expected[m.InputIndex];
                        m.Press(win ? expected : m.Pads.First(p => p != expected));
                        break;
                    case CommBoardPhase.ResolvingMiss: m.ContinueAfterMiss(); break;
                    case CommBoardPhase.ResolvingRound: m.ContinueAfterRound(); break;
                    default: Assert.Fail("lock-in stuck in " + m.Phase); break;
                }
            }

            Assert.AreEqual(World1FlowState.LockInOutro, flow.State);
            Assert.AreEqual(win ? CommBoardPhase.Won : CommBoardPhase.Lost, m.Phase);
            flow.CompleteLockInOutro();
        }

        private EncounterOutcome RunGate(AdventureSession session, bool win, out bool began)
        {
            var runner = new EncounterRunner(session, () => NeonRecallLife.CreateForEncounter(_db, NeonRecallContent.DifficultyKey));
            var stub = new StubModule();
            began = runner.Begin(NeonRecallContent.GateDroneEncounterKey, _ => stub);
            if (!began) return runner.Outcome;
            runner.IntroDone();
            runner.ReadyDone();
            stub.Finish(win);
            Assert.AreEqual(EncounterRunnerState.Outro, runner.State);
            runner.OutroDone();
            return runner.Outcome;
        }

        private sealed class StubModule : IPuzzleModule
        {
            public string ModuleType => "stub";
            public int Version => 1;
            public event Action<PuzzleOutcome> Finished;
            public void Validate(ModuleParams p, IValidationSink sink) { }
            public void Begin(PuzzleContext ctx) { }
            public void Tick(float dt) { }
            public void Abort() { }
            public void Finish(bool won) => Finished?.Invoke(new PuzzleOutcome { Won = won });
        }
    }
}
