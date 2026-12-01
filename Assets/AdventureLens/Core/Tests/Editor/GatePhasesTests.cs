using System.Collections.Generic;
using System.Linq;
using AdventureLens.Core.Comm;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;
using AdventureLens.Core.Flow;
using AdventureLens.Core.Life;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.CommBoard;
using AdventureLens.Core.Puzzles.MemoryPad;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.EditMode
{
    /// <summary>SW10: Gate phases (memory_pad then comm_board hack), drone attacks, drone HP visual.</summary>
    public class GatePhasesTests
    {
        private sealed class FixedRng : IRng
        {
            private readonly Queue<int> _values;
            public FixedRng(params int[] values) { _values = new Queue<int>(values); }
            public int Range(int min, int max) => _values.Count > 0 ? Mathf.Clamp(_values.Dequeue(), min, max - 1) : min;
        }

        private static AttackRowRecord Row(string id, string kind, int weight, int min = 0, int max = 0, params TuningParam[] p)
        {
            var r = new AttackRowRecord { id = id, label = id, kind = kind, weight = weight, minRound = min, maxRound = max };
            r.parameters.AddRange(p);
            return r;
        }

        private static TuningParam Num(string k, double v) => new TuningParam { key = k, kind = TuningParamKind.Number, numberValue = v };
        private static TuningParam Str(string k, string v) => new TuningParam { key = k, kind = TuningParamKind.String, stringValue = v };

        [Test]
        public void Attacks_Respect_Min_And_Max_Round_And_Weight()
        {
            var rows = new List<AttackRowRecord>
            {
                Row("taser_arc", "damage", 2),
                Row("scan_jam", "extendPattern", 1, min: 2, p: Num("by", 1)),
                Row("late", "glitchObscure", 1, min: 3, max: 3),
                Row("never", "damage", 0)
            };
            CollectionAssert.AreEqual(new[] { "taser_arc" }, DroneAttackPlanner.Eligible(rows, 1).Select(r => r.id));
            CollectionAssert.AreEqual(new[] { "taser_arc", "scan_jam" }, DroneAttackPlanner.Eligible(rows, 2).Select(r => r.id));
            Assert.AreEqual(3, DroneAttackPlanner.Eligible(rows, 3).Count);
            Assert.AreEqual("taser_arc", DroneAttackPlanner.Pick(rows, 2, new FixedRng(1)).Row.id, "roll 1 < weight 2");
            Assert.AreEqual("scan_jam", DroneAttackPlanner.Pick(rows, 2, new FixedRng(2)).Row.id);
        }

        [Test]
        public void Pattern_Attacks_Rewrite_The_Lock()
        {
            var pattern = new List<int> { 1, 5, 7 };
            var extend = DroneAttack.FromRow(Row("x", "extendPattern", 1, p: Num("by", 2)));
            CollectionAssert.AreEqual(new[] { 1, 5, 7, 4, 9 }, DroneAttackPlanner.ApplyToPattern(pattern, extend, new FixedRng(4, 9), 9));
            var swap = DroneAttack.FromRow(Row("s", "patternSwap", 1, p: new[] { Num("afterStep", 1), Str("mode", "swap") }));
            CollectionAssert.AreEqual(new[] { 1, 7, 5 }, DroneAttackPlanner.ApplyToPattern(pattern, swap, new FixedRng(), 9));
            var rnd = DroneAttack.FromRow(Row("r", "patternSwap", 1, p: new[] { Num("afterStep", 2), Str("mode", "randomizeRemaining") }));
            CollectionAssert.AreEqual(new[] { 1, 5, 3 }, DroneAttackPlanner.ApplyToPattern(pattern, rnd, new FixedRng(3), 9));
            var glitch = DroneAttack.FromRow(Row("g", "glitchObscure", 1, p: new[] { Num("durationSec", 1.5), Str("target", "pads"), Num("afterStep", 0) }));
            CollectionAssert.AreEqual(pattern, DroneAttackPlanner.ApplyToPattern(pattern, glitch, new FixedRng(), 9));
            Assert.AreEqual(1.5f, glitch.DurationSec);
            Assert.AreEqual("pads", glitch.Target);
            CollectionAssert.AreEqual(new[] { 1, 5, 7 }, pattern, "the source is not mutated");
        }

        [Test]
        public void Damage_Attack_Hits_Player_Life_And_Can_Lose()
        {
            var life = new PlayerLife(PlayerLifeConfig.CreateDefault());
            var m = new MemoryPadModule(MemoryPadSettings.CreateDefaults(), life);
            bool lost = false;
            m.Finished += o => lost = !o.Won;
            m.Begin(new PuzzleContext { Life = life });
            Assert.AreEqual(20, m.ApplyAttackDamage(20));
            Assert.AreEqual(80, life.Points);
            Assert.IsTrue(m.ReplacePattern(new[] { 2, 2, 2, 2 }));
            CollectionAssert.AreEqual(new[] { 2, 2, 2, 2 }, m.Pattern);
            m.ApplyAttackDamage(100);
            Assert.IsTrue(lost);
            Assert.AreEqual(MemoryPadPhase.Lost, m.Phase);
        }

        private ContentDatabase GateDb(out FlagStore flags)
        {
            var db = ScriptableObject.CreateInstance<ContentDatabase>();
            db.flags.Add(new FlagRecord { id = "f-win", key = "gate_open", type = FlagType.Int, defaultValue = new FlagValue { type = FlagType.Int } });
            var gate = new EncounterRecord { id = "e-gate", key = "enc-gate-drone", moduleId = MemoryPadModule.TypeId };
            gate.onWin.Add(new EffectRecord { kind = EffectKind.IncFlag, targetId = "f-win", amount = 1 });
            gate.phases.Add(new EncounterPhaseRecord { key = "keypad", moduleId = MemoryPadModule.TypeId });
            gate.phases.Add(new EncounterPhaseRecord
            {
                key = "hack", moduleId = CommBoardModule.TypeId, padSource = "unlockedShards",
                pattern = new CommPatternRecord { hasPattern = true, rounds = 1, defaultSequenceSource = "authored", roundsSpec = { new CommPatternRoundRecord { index = 1, variation = "normal", sequenceSource = "authored", sequence = { 1, 2 } } } }
            });
            db.encounters.Add(gate);
            flags = null;
            return db;
        }

        private static MemoryPadSettings OneLock()
        {
            var s = MemoryPadSettings.CreateDefaults();
            s.lockCount = 1;
            return s;
        }

        private static void TapBack(MemoryPadModule m)
        {
            m.FinishWatch();
            foreach (var b in m.Pattern.ToList()) m.Press(b);
        }

        [Test]
        public void Phases_Run_In_Order_And_OnWin_Fires_Once_After_The_Hack()
        {
            var db = GateDb(out _);
            try
            {
                var session = new AdventureSession(db);
                var runner = new EncounterRunner(session, () => new PlayerLife(PlayerLifeConfig.CreateDefault()));
                PhasedModule phased = null;
                var gate = db.FindEncounter("enc-gate-drone");
                Assert.IsTrue(runner.Begin("enc-gate-drone", life => phased = new PhasedModule(gate.phases, (i, ph) =>
                    i == 0 ? (IPuzzleModule)new MemoryPadModule(OneLock(), life)
                           : new CommBoardModule(CommBoardSetupFactory.FromEncounter(gate, ph, null, PhasedModule.PadsFor(ph, session.Comm), null), life))));
                var started = new List<int>();
                phased.PhaseStarted += (i, m) => started.Add(i);
                runner.IntroDone();
                runner.ReadyDone();
                TapBack((MemoryPadModule)phased.Modules[0]);
                Assert.AreEqual(EncounterRunnerState.Play, runner.State, "phase 1 won: the hack starts, no outro yet");
                Assert.AreEqual(1, phased.PhaseIndex);
                var hack = (CommBoardModule)phased.Current;
                CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, PhasedModule.PadsFor(gate.phases[1], session.Comm), "no shards held: the unlocked pads");

                var meter = new DroneHpMeter();
                Assert.AreEqual(1f, meter.Update(hack));
                hack.FinishWatch();
                hack.Press(3); // miss
                Assert.AreEqual(1f, meter.Update(hack), "a miss never heals or drains");
                hack.ContinueAfterMiss();
                hack.FinishWatch();
                hack.Press(1);
                hack.Press(2);
                Assert.AreEqual(0f, meter.Update(hack));
                Assert.AreEqual(EncounterRunnerState.Outro, runner.State);
                runner.OutroDone();
                Assert.IsTrue(runner.Outcome.Won);
                Assert.AreEqual(1, session.Flags.GetInt("f-win"), "onWin once, after the last phase");
                Assert.AreEqual(1, runner.Outcome.Misses);
                CollectionAssert.AreEqual(new[] { 0, 1 }, started, "keypad phase, then the hack");
            }
            finally
            {
                Object.DestroyImmediate(db);
            }
        }

        [Test]
        public void Losing_The_Hack_Loses_The_Gate_Without_OnWin()
        {
            var db = GateDb(out _);
            try
            {
                var session = new AdventureSession(db);
                var cfg = PlayerLifeConfig.CreateDefault();
                var runner = new EncounterRunner(session, () => new PlayerLife(cfg));
                PhasedModule phased = null;
                var gate = db.FindEncounter("enc-gate-drone");
                gate.phases[1].hasMissDamage = true;
                gate.phases[1].missDamage = 20;
                runner.Begin("enc-gate-drone", life => phased = new PhasedModule(gate.phases, (i, ph) =>
                    i == 0 ? (IPuzzleModule)new MemoryPadModule(OneLock(), life)
                           : new CommBoardModule(CommBoardSetupFactory.FromEncounter(gate, ph, null, null, null), life)));
                runner.IntroDone();
                runner.ReadyDone();
                TapBack((MemoryPadModule)phased.Modules[0]);
                var hack = (CommBoardModule)phased.Current;
                for (int i = 0; i < 10 && hack.Phase != CommBoardPhase.Lost; i++)
                {
                    if (hack.Phase == CommBoardPhase.ResolvingMiss) hack.ContinueAfterMiss();
                    hack.FinishWatch();
                    hack.Press(4);
                }

                Assert.AreEqual(CommBoardPhase.Lost, hack.Phase);
                runner.OutroDone();
                Assert.IsFalse(runner.Outcome.Won);
                Assert.AreEqual(EncounterExit.ContinueScreen, runner.Outcome.Exit);
                Assert.AreEqual(0, session.Flags.GetInt("f-win"));
            }
            finally
            {
                Object.DestroyImmediate(db);
            }
        }

        [Test]
        public void Hack_Pads_Use_Held_Shards_When_Any()
        {
            var db = ScriptableObject.CreateInstance<ContentDatabase>();
            try
            {
                db.commBoard.present = true;
                db.commBoard.startingPadCount = 4;
                db.commBoard.maxPadCount = 4;
                for (int i = 1; i <= 4; i++) db.commBoard.pads.Add(new CommPadRecord { index = i, unlockedByDefault = true });
                db.shards.Add(new ShardRecord { id = "a", padIndex = 1 });
                db.shards.Add(new ShardRecord { id = "c", padIndex = 3 });
                var comm = new CommState(db, new FlagStore(db));
                comm.GrantShard("a");
                comm.GrantShard("c");
                CollectionAssert.AreEqual(new[] { 1, 3 }, PhasedModule.PadsFor(new EncounterPhaseRecord { padSource = "unlockedShards" }, comm));
                CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, PhasedModule.PadsFor(new EncounterPhaseRecord(), comm));
            }
            finally
            {
                Object.DestroyImmediate(db);
            }
        }

        [Test]
        public void Single_Phase_Encounter_Is_Not_Phased()
        {
            Assert.IsFalse(PhasedModule.HasPhases(new EncounterRecord()));
            var e = new EncounterRecord();
            e.phases.Add(new EncounterPhaseRecord { moduleId = MemoryPadModule.TypeId });
            Assert.IsFalse(PhasedModule.HasPhases(e));
        }
    }
}
