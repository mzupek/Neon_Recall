using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;
using AdventureLens.Core.Flow;
using AdventureLens.Core.Life;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.MemoryPad;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.EditMode
{
    /// <summary>Step 4: encounter runner, memory_pad module, flag effects and the Adventure continue rules.</summary>
    public class Step4RunnerTests
    {
        private const string GateId = "enc-gate-id";
        private const string WinFlag = "flag-gate-open";
        private const string LoseCount = "flag-gate-attempts";

        private ContentDatabase _db;

        [SetUp]
        public void SetUp()
        {
            PuzzleModuleRegistry.ResetForTests();
            _db = ScriptableObject.CreateInstance<ContentDatabase>();
            _db.header.contentHash = "sha256:test";
            _db.header.startWorldId = "world-1-id";
            _db.worlds.Add(new WorldRecord { id = "world-1-id", key = "world-1", name = "World 1" });
            _db.stages.Add(new StageRecord { id = "stage-gate-id", key = "the_gate", worldId = "world-1-id" });
            _db.flags.Add(new FlagRecord { id = WinFlag, key = "gate_open", type = FlagType.Bool, defaultValue = new FlagValue { type = FlagType.Bool } });
            _db.flags.Add(new FlagRecord { id = LoseCount, key = "gate_attempts", type = FlagType.Int, defaultValue = new FlagValue { type = FlagType.Int } });
            var gate = new EncounterRecord
            {
                id = GateId,
                key = "enc-gate-drone",
                stageId = "stage-gate-id",
                typeId = "battle",
                moduleId = MemoryPadModule.TypeId,
                moduleParamsBaked = true,
                moduleParams = GateParams().ToList()
            };
            gate.onWin.Add(new EffectRecord { kind = EffectKind.SetFlag, targetId = WinFlag, value = new FlagValue { type = FlagType.Bool, boolValue = true } });
            gate.onWin.Add(new EffectRecord { kind = EffectKind.UnlockStage, targetId = "stage-city-id" });
            gate.onLose.Add(new EffectRecord { kind = EffectKind.IncFlag, targetId = LoseCount, amount = 1 });
            _db.encounters.Add(gate);
        }

        [TearDown]
        public void TearDown()
        {
            if (_db != null) UnityEngine.Object.DestroyImmediate(_db);
        }

        private static ModuleParams GateParams() => new ModuleParams()
            .Set("rounds", 3).Set("locks", 3)
            .Set("patternLengthLock1", 3).Set("patternLengthLock2", 4).Set("patternLengthLock3", 5)
            .Set("startPattern", "1-5-7").Set("missDamage", 10)
            .Set("missResetsCurrentLock", true).Set("openedLocksPersist", true)
            .Set("watchReplaysAfterLock", true).Set("showHeroHpNextToLockStrip", true).Set("winGoesToResults", true);

        private static PlayerLife NewLife() => new PlayerLife(PlayerLifeConfig.CreateDefault());

        private EncounterRunner NewRunner(AdventureSession session, List<EncounterRunnerState> states = null)
        {
            var runner = new EncounterRunner(session, NewLife);
            if (states != null) runner.StateChanged += states.Add;
            return runner;
        }

        private static MemoryPadModule Pad(EncounterRunner r) => (MemoryPadModule)r.Module;

        private static void SolveCurrent(MemoryPadModule pad)
        {
            pad.FinishWatch();
            foreach (var tile in new List<int>(pad.Pattern)) pad.Press(tile);
        }

        private static void WinAll(EncounterRunner r)
        {
            var pad = Pad(r);
            while (pad.Phase != MemoryPadPhase.Won)
            {
                SolveCurrent(pad);
                pad.ContinueAfterUnlock();
            }
        }

        private static void LoseAll(EncounterRunner r)
        {
            var pad = Pad(r);
            while (pad.Phase != MemoryPadPhase.Lost)
            {
                if (pad.Phase == MemoryPadPhase.ResolvingMiss) pad.ContinueAfterMiss();
                pad.FinishWatch();
                pad.Press(pad.Pattern[pad.InputIndex] == 9 ? 1 : pad.Pattern[pad.InputIndex] + 1);
            }
        }

        // ---------- memory_pad params ----------

        [Test]
        public void MemoryPad_GateParams_Validate_Clean_And_Read_3_4_5_From_157()
        {
            var sink = new ValidationList();
            var s = MemoryPadSettings.FromParams(GateParams(), sink);
            Assert.IsTrue(sink.Ok, string.Join("\n", sink.Errors));
            Assert.IsEmpty(sink.Warnings, string.Join("\n", sink.Warnings));
            Assert.AreEqual(3, s.lockCount);
            CollectionAssert.AreEqual(new[] { 3, 4, 5 }, s.patternLengths);
            CollectionAssert.AreEqual(new[] { 1, 5, 7 }, s.startPattern);
            Assert.AreEqual(10, s.missDamage);
            Assert.IsTrue(s.missResetsCurrentLock);
            Assert.IsTrue(s.openedLocksPersist);
        }

        [Test]
        public void MemoryPad_Bad_Params_Fail_Loudly()
        {
            var sink = new ValidationList();
            new MemoryPadModule().Validate(new ModuleParams().Set("locks", 2).Set("patternLengthLock1", 3).Set("startPattern", "1-x").Set("missDamage", 15), sink);
            Assert.IsTrue(sink.Errors.Exists(e => e.Contains("patternLengthLock2")), string.Join("\n", sink.Errors));
            Assert.IsTrue(sink.Errors.Exists(e => e.Contains("startPattern")));
            Assert.IsTrue(sink.Errors.Exists(e => e.Contains("missDamage")));
        }

        [Test]
        public void MemoryPad_Missing_Locks_And_Typo_Key()
        {
            var sink = new ValidationList();
            MemoryPadSettings.FromParams(new ModuleParams().Set("lockz", 3), sink);
            Assert.IsTrue(sink.Errors.Exists(e => e.Contains("params.locks")));
            Assert.IsTrue(sink.Warnings.Exists(w => w.Contains("lockz")));
        }

        [Test]
        public void Registry_Unknown_Module_Throws()
        {
            Assert.IsTrue(PuzzleModuleRegistry.IsRegistered("memory_pad"));
            Assert.Throws<InvalidOperationException>(() => PuzzleModuleRegistry.Create("not_a_module"));
        }

        // ---------- runner ----------

        [Test]
        public void Runner_Walks_Brief_Intro_Ready_Play_Resolve_Outro_Effects_Return_On_Win()
        {
            var states = new List<EncounterRunnerState>();
            var session = new AdventureSession(_db);
            var r = NewRunner(session, states);
            Assert.IsTrue(r.Begin("enc-gate-drone"));
            Assert.AreEqual(EncounterRunnerState.Intro, r.State);
            Assert.AreEqual(MemoryPadPhase.Idle, Pad(r).Phase, "the module must not start before Play");
            r.IntroDone();
            r.ReadyDone();
            Assert.AreEqual(MemoryPadPhase.Watch, Pad(r).Phase);
            WinAll(r);
            Assert.AreEqual(EncounterRunnerState.Outro, r.State, "the win card waits for a tap");
            r.OutroDone();

            CollectionAssert.AreEqual(new[]
            {
                EncounterRunnerState.Brief, EncounterRunnerState.Intro, EncounterRunnerState.Ready, EncounterRunnerState.Play,
                EncounterRunnerState.Resolve, EncounterRunnerState.Outro, EncounterRunnerState.Effects, EncounterRunnerState.Return
            }, states);
            Assert.IsTrue(r.Outcome.Won);
            Assert.IsTrue(r.Outcome.Perfect);
            Assert.AreEqual(EncounterExit.Results, r.Outcome.Exit);
            Assert.IsTrue(session.Flags.GetBool(WinFlag), "onWin setFlag ran through the effect engine");
            Assert.AreEqual(1, r.Outcome.Effects.Applied.Count);
            Assert.AreEqual(1, r.Outcome.Effects.Deferred.Count, "unlockStage waits for Step 6, reported not dropped");
            Assert.AreEqual(EffectKind.UnlockStage, r.Outcome.Effects.Deferred[0].kind);
            Assert.IsTrue(session.IsCleared(GateId));
        }

        [Test]
        public void Runner_Brief_Gives_A_Fresh_Full_Life_Each_Encounter()
        {
            var session = new AdventureSession(_db);
            var first = NewRunner(session);
            first.Begin(GateId);
            first.IntroDone();
            first.ReadyDone();
            Pad(first).FinishWatch();
            Pad(first).Press(9);
            Assert.AreEqual(90, first.Life.Points);

            var second = NewRunner(session);
            second.Begin(GateId);
            Assert.AreNotSame(first.Life, second.Life);
            Assert.AreEqual(100, second.Life.Points);
        }

        [Test]
        public void Adventure_Loss_Goes_To_Continue_Screen_And_Runs_OnLose_Flags()
        {
            var session = new AdventureSession(_db, GamePlayMode.Adventure);
            var r = NewRunner(session);
            r.Begin(GateId);
            r.IntroDone();
            r.ReadyDone();
            LoseAll(r);
            Assert.AreEqual(EncounterRunnerState.Outro, r.State);
            r.OutroDone();
            Assert.IsFalse(r.Outcome.Won);
            Assert.AreEqual(10, r.Outcome.Misses);
            Assert.AreEqual(100, r.Outcome.DamageTaken);
            Assert.AreEqual(EncounterExit.ContinueScreen, r.Outcome.Exit);
            Assert.AreEqual(1, session.Flags.GetInt(LoseCount));
            Assert.IsFalse(session.Flags.GetBool(WinFlag));
            Assert.IsFalse(session.IsCleared(GateId));
        }

        [Test]
        public void GameOver_Policy_Loss_Is_Game_Over()
        {
            _db.continuePolicyAdventure = "gameOver";
            var session = new AdventureSession(_db, GamePlayMode.Adventure);
            var r = NewRunner(session);
            r.Begin(GateId);
            r.IntroDone();
            r.ReadyDone();
            LoseAll(r);
            r.OutroDone();
            Assert.AreEqual(EncounterExit.GameOver, r.Outcome.Exit);
            Assert.Throws<InvalidOperationException>(() => session.ContinueToWorldStart("world-1-id"));
        }

        [Test]
        public void Abort_Fires_No_Win_Or_Lose_Effects()
        {
            var session = new AdventureSession(_db);
            var r = NewRunner(session);
            EncounterOutcome done = null;
            r.Completed += o => done = o;
            r.Begin(GateId);
            r.IntroDone();
            r.ReadyDone();
            r.Abort();
            Assert.AreEqual(EncounterRunnerState.Aborted, r.State);
            Assert.AreEqual(EncounterExit.Aborted, done.Exit);
            Assert.IsTrue(Pad(r).IsAborted);
            Assert.AreEqual(MemoryPadPressResult.Ignored, Pad(r).Press(1));
            Assert.AreEqual(0, session.Flags.GetInt(LoseCount));
            Assert.IsFalse(session.Flags.GetBool(WinFlag));
        }

        [Test]
        public void Runner_Is_Player_Driven_No_Skipping_States()
        {
            var r = NewRunner(new AdventureSession(_db));
            r.Begin(GateId);
            Assert.Throws<InvalidOperationException>(() => r.ReadyDone());
            Assert.Throws<InvalidOperationException>(() => r.OutroDone());
            r.IntroDone();
            r.ReadyDone();
            for (int i = 0; i < 1000; i++) r.Tick(1f);
            Assert.AreEqual(EncounterRunnerState.Play, r.State, "time alone never advances play");
        }

        // ---------- continue to world start ----------

        [Test]
        public void Continue_Keeps_Flags_And_Cleared_And_Resolves_World_Start()
        {
            var session = new AdventureSession(_db);
            session.Flags.Set(WinFlag, new FlagValue { type = FlagType.Bool, boolValue = true });
            session.MarkCleared("enc-hover-id");
            var target = session.ContinueToWorldStart(WorldStart.WorldOfEncounter(_db, _db.FindEncounter(GateId)));
            Assert.AreEqual("world-1-id", target.WorldId);
            Assert.IsFalse(target.HasScene, "a v3.0 export has no worlds[].entrySceneId; the title uses its entry route");
            Assert.IsTrue(session.Flags.GetBool(WinFlag));
            Assert.IsTrue(session.IsCleared("enc-hover-id"));
            Assert.AreEqual(1, session.Continues);

            _db.worlds[0].entrySceneId = "scene-world-1-start";
            Assert.AreEqual("scene-world-1-start", WorldStart.Resolve(_db, "world-1-id").SceneId);
        }

        [Test]
        public void World_Start_Replay_Does_Not_Refight_A_Won_Encounter_Or_Refire_Its_Effects()
        {
            var session = new AdventureSession(_db);
            var win = NewRunner(session);
            win.Begin(GateId);
            win.IntroDone();
            win.ReadyDone();
            WinAll(win);
            win.OutroDone();
            Assert.AreEqual(1, win.Outcome.Effects.Applied.Count);

            session.ContinueToWorldStart("world-1-id");
            var replay = NewRunner(session);
            int completed = 0;
            replay.Completed += _ => completed++;
            Assert.IsFalse(replay.Begin(GateId), "a won Gate is not refought");
            Assert.AreEqual(EncounterExit.Skipped, replay.Outcome.Exit);
            Assert.AreEqual(0, replay.Outcome.Effects.Applied.Count);
            Assert.AreEqual(1, completed);
            Assert.IsFalse(session.IsWorldStartReplay);

            var later = NewRunner(session);
            Assert.IsTrue(later.Begin(GateId), "outside a replay (Retry on Results) the Gate plays again");
        }

        [Test]
        public void World_Start_Replay_Refights_A_Lost_Encounter_From_Lock_One_With_Full_Life()
        {
            var session = new AdventureSession(_db);
            var lost = NewRunner(session);
            lost.Begin(GateId);
            lost.IntroDone();
            lost.ReadyDone();
            SolveCurrent(Pad(lost));
            Pad(lost).ContinueAfterUnlock();
            Assert.AreEqual(1, Pad(lost).LocksOpened);
            LoseAll(lost);
            lost.OutroDone();

            session.ContinueToWorldStart("world-1-id");
            var replay = NewRunner(session);
            Assert.IsTrue(replay.Begin(GateId));
            replay.IntroDone();
            replay.ReadyDone();
            Assert.AreEqual(0, Pad(replay).LocksOpened, "in-world encounter progress resets");
            Assert.AreEqual(3, Pad(replay).Pattern.Count);
            Assert.AreEqual(100, replay.Life.Points, "hearts refill");
        }

        // ---------- flag effects ----------

        [Test]
        public void FlagStore_Types_Defaults_And_Clear()
        {
            var flags = new FlagStore(_db);
            Assert.IsFalse(flags.GetBool("gate_open"), "by key, declared default");
            new EffectRunner(flags).Run(new List<EffectRecord>
            {
                new EffectRecord { kind = EffectKind.SetFlag, targetId = WinFlag, value = new FlagValue { type = FlagType.Bool, boolValue = true } },
                new EffectRecord { kind = EffectKind.IncFlag, targetId = LoseCount, amount = 2 },
                new EffectRecord { kind = EffectKind.IncFlag, targetId = LoseCount, amount = 1 },
            });
            Assert.IsTrue(flags.GetBool(WinFlag));
            Assert.AreEqual(3, flags.GetInt(LoseCount));
            new EffectRunner(flags).Run(new List<EffectRecord> { new EffectRecord { kind = EffectKind.ClearFlag, targetId = LoseCount } });
            Assert.AreEqual(0, flags.GetInt(LoseCount));
            Assert.Throws<InvalidOperationException>(() => flags.Inc(WinFlag, 1), "incFlag is for int flags only");
            Assert.Throws<InvalidOperationException>(() => flags.Set("undeclared", new FlagValue()), "unknown flags fail loudly");
        }
    }
}
