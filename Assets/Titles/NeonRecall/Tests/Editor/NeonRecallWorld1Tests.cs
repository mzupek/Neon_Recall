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

namespace NeonRecall.Title.Tests
{
    /// <summary>
    /// World 1 routing (Title Start → intro → hover runs + lock-ins → mentor → two-phase Gate → Results), driven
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
        }

        [TearDown]
        public void TearDown()
        {
            AdventureSessionService.ResetForTests();
        }

        [Test]
        public void Sequence_Order_Comes_From_Baked_World1()
        {
            var world = _db.FindWorld(_db.header.startWorldId);
            Assert.IsNotNull(world, "start world");
            var steps = World1Sequence.Build(_db, world.id);
            CollectionAssert.AreEqual(
                new[] { World1StepKind.Cutscene, World1StepKind.HoverChain, World1StepKind.Cutscene, World1StepKind.Battle },
                steps.Select(s => s.Kind).ToArray(), string.Join(" > ", steps));
            Assert.AreEqual(world.entrySceneId, steps[0].SceneId, "the world entry scene (Intro) first");
            StringAssert.StartsWith("2e254fb5", steps[0].SceneId);
            Assert.AreEqual(_db.FindEncounter(HoverKey).id, steps[1].EncounterId);
            Assert.AreEqual(_db.FindStage("meet_your_mentor").entrySceneId, steps[2].SceneId, "mentor placeholder scene");
            StringAssert.StartsWith("726c72b9", steps[2].SceneId);
            Assert.AreEqual(_db.FindEncounter(NeonRecallContent.GateDroneEncounterKey).id, steps[3].EncounterId, "the two-phase Gate last");
            Assert.AreEqual(2, _db.FindEncounter(NeonRecallContent.GateDroneEncounterKey).phases.Count);
        }

        [Test]
        public void New_Game_Plays_Intro_Four_Hover_Runs_Each_Unlocking_One_Pad_Then_Mentor_Then_Gate()
        {
            var session = AdventureSessionService.StartNew();
            var flow = new World1Flow(session);
            Assert.IsFalse(flow.IsReplay);
            flow.Start();
            Assert.AreEqual(World1FlowState.Cutscene, flow.State);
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

            Assert.AreEqual(World1FlowState.Cutscene, flow.State, "mentor scene after the hover chain");
            Assert.AreEqual(_db.FindStage("meet_your_mentor").entrySceneId, flow.CurrentStep.SceneId);
            Assert.IsTrue(session.IsCleared(hover.id));
            Assert.IsTrue(session.Flags.GetBool("hoverboard_test_passed"), "hover onWin ran through the effect engine");

            flow.CompleteCutscene();
            Assert.AreEqual(World1FlowState.BattleRequested, flow.State);
            Assert.AreEqual(_db.FindEncounter(NeonRecallContent.GateDroneEncounterKey).id, flow.CurrentStep.EncounterId);

            var log = flow.Log.Select(l => l.Split(':')[0]).ToArray();
            CollectionAssert.AreEqual(new[]
            {
                "Cutscene", "HoverRun", "LockIn", "HoverRun", "LockIn", "HoverRun", "LockIn", "HoverRun", "LockIn", "Cleared", "Cutscene", "Battle"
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
            Assert.AreEqual(World1FlowState.Cutscene, replay.State, "cleared hover chain skipped: straight to the mentor scene");
            Assert.AreEqual(_db.FindStage("meet_your_mentor").entrySceneId, replay.CurrentStep.SceneId);
            Assert.Contains("Skipped:" + _db.FindEncounter(HoverKey).id, replay.Log.ToList());
            replay.CompleteCutscene();
            Assert.AreEqual(World1FlowState.BattleRequested, replay.State);
            Assert.AreEqual(8, session.Comm.PadCount, "pads earned before the loss are kept");

            // The Gate was not won, so the replay plays it again.
            RunGate(session, win: true, out var began);
            Assert.IsTrue(began, "the uncleared Gate is not skipped on replay");
        }

        [Test]
        public void LockIn_Loss_Continue_Replays_From_World_Start_With_Locked_Sets_Kept()
        {
            var session = AdventureSessionService.StartNew();
            var hover = _db.FindEncounter(HoverKey);
            var flow = new World1Flow(session);
            flow.Start();
            flow.CompleteCutscene();
            DriveHoverRun(flow);
            DriveLockIn(flow, win: true);
            DriveHoverRun(flow);
            DriveLockIn(flow, win: false);
            Assert.AreEqual(World1FlowState.Lost, flow.State);
            Assert.AreEqual(LockInKey, flow.LostEncounterKey);
            Assert.AreEqual(5, session.Comm.PadCount);

            AdventureSessionService.RecordLoss(flow.LostEncounterKey);
            var target = AdventureSessionService.ContinueToWorldStart(AdventureSessionService.LastLostEncounterKey);
            Assert.AreEqual(_db.FindWorld(_db.header.startWorldId).entrySceneId, target.SceneId);

            var replay = new World1Flow(AdventureSessionService.Current);
            replay.Start();
            replay.CompleteCutscene();
            Assert.AreEqual(World1FlowState.HoverRun, replay.State, "the uncleared hover chain plays again");
            Assert.AreEqual(hover.lockInSetIds[1], replay.Chain.CurrentSetId, "the locked first set is not replayed");
            Assert.AreEqual(3, replay.Chain.RemainingSets.Count);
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
            flow.Start();
            var guard = 100;
            while (flow.State != World1FlowState.BattleRequested && guard-- > 0)
            {
                switch (flow.State)
                {
                    case World1FlowState.Cutscene: flow.CompleteCutscene(); break;
                    case World1FlowState.HoverRun: DriveHoverRun(flow); break;
                    case World1FlowState.LockIn: DriveLockIn(flow, true); break;
                    default: Assert.Fail("unexpected " + flow.State); break;
                }
            }

            Assert.AreEqual(World1FlowState.BattleRequested, flow.State);
        }

        private static void DriveHoverRun(World1Flow flow)
        {
            Assert.AreEqual(World1FlowState.HoverRun, flow.State);
            var run = flow.HoverRun;
            Assert.IsFalse(run.PressLane(run.TargetLane % run.Lanes + 1), "a wrong lane does not pass");
            var guard = 50;
            while (flow.State == World1FlowState.HoverRun && guard-- > 0) Assert.IsTrue(run.PressLane(run.TargetLane));
            Assert.IsTrue(run.IsWon);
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
