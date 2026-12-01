using System.Collections.Generic;
using System.Linq;
using AdventureLens.Core.Comm;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;
using AdventureLens.Core.Flow;
using AdventureLens.Core.Life;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.CommBoard;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.EditMode
{
    /// <summary>SW7: Pattern Echo charges per encounter, refilled at encounter start and after a continue.</summary>
    public class CommEchoTests
    {
        private ContentDatabase _db;

        [SetUp]
        public void SetUp()
        {
            PuzzleModuleRegistry.ResetForTests();
            _db = ScriptableObject.CreateInstance<ContentDatabase>();
            _db.commBoard.present = true;
            _db.flags.Add(new FlagRecord { id = "f-hover", key = "hoverboard_test_passed", type = FlagType.Bool, defaultValue = new FlagValue { type = FlagType.Bool } });
            _db.flags.Add(new FlagRecord { id = "f-echo", key = "power_pattern_echo", type = FlagType.Bool, defaultValue = new FlagValue { type = FlagType.Bool } });
            _db.commBoard.powers.Add(new PowerRecord
            {
                id = "pw-echo", key = "power_pattern_echo", name = "Pattern Echo", behavior = CommState.EchoBehavior,
                flagId = "f-echo", chargesPerEncounter = 1, unlocksOnFlagId = "f-hover"
            });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_db);

        private static FlagValue True => new FlagValue { type = FlagType.Bool, boolValue = true };

        [Test]
        public void Locked_Until_Its_Flag_Then_Mirrors_And_Refills_To_Cap()
        {
            var flags = new FlagStore(_db);
            var c = new CommState(_db, flags);
            c.RefillPowers();
            Assert.IsFalse(c.IsPowerAvailable("pw-echo"));
            Assert.AreEqual(0, c.PowerCharges("pw-echo"));

            flags.Set("f-hover", True);
            Assert.IsTrue(flags.GetBool("f-echo"), "power_<key> mirror follows availability");
            c.RefillPowers();
            Assert.AreEqual(1, c.PowerCharges("pw-echo"));
            Assert.IsTrue(c.TryUsePower("pw-echo"));
            Assert.IsFalse(c.TryUsePower("pw-echo"), "one charge per encounter");
            c.RefillPowers();
            Assert.AreEqual(1, c.PowerCharges("pw-echo"));
        }

        [Test]
        public void Unlock_And_Add_Charges_Effects_Raise_The_Cap_And_Arrive_Full()
        {
            var flags = new FlagStore(_db);
            var c = new CommState(_db, flags);
            var report = new EffectRunner(flags, c).Run(new List<EffectRecord>
            {
                new EffectRecord { kind = EffectKind.UnlockPower, targetId = "pw-echo" },
                new EffectRecord { kind = EffectKind.AddPowerCharges, targetId = "pw-echo", amount = 2 }
            });
            Assert.AreEqual(2, report.Applied.Count);
            Assert.AreEqual(3, c.PowerCap("pw-echo"));
            Assert.AreEqual(3, c.PowerCharges("pw-echo"));
            Assert.IsTrue(flags.GetBool("f-echo"));
            c.TryUsePower("pw-echo");
            c.TryUsePower("pw-echo");
            c.RefillPowers();
            Assert.AreEqual(3, c.PowerCharges("pw-echo"));
        }

        [Test]
        public void Runner_Refills_Echo_At_Encounter_Start_Including_After_A_Continue()
        {
            _db.encounters.Add(new EncounterRecord { id = "e1", key = "enc-comm", moduleId = CommBoardModule.TypeId });
            var s = new AdventureSession(_db);
            s.Comm.UnlockPower("pw-echo");
            s.Comm.TryUsePower("pw-echo");
            Assert.AreEqual(0, s.Comm.PowerCharges("pw-echo"));

            s.ContinueToWorldStart(null);
            Assert.AreEqual(0, s.Comm.PowerCharges("pw-echo"), "refill happens when the next encounter starts");
            var runner = new EncounterRunner(s, () => new PlayerLife(PlayerLifeConfig.CreateDefault()));
            Assert.IsTrue(runner.Begin("enc-comm", life => new CommBoardModule(new CommBoardSetup(), life)));
            Assert.AreEqual(1, s.Comm.PowerCharges("pw-echo"));
        }

        [Test]
        public void Echo_Replays_The_Round_Without_A_Miss()
        {
            var c = new CommState(_db, new FlagStore(_db));
            c.UnlockPower("pw-echo");
            var life = new PlayerLife(PlayerLifeConfig.CreateDefault());
            var settings = CommBoardSettings.CreateDefaults();
            settings.sequenceLengths = new[] { 3 };
            var m = new CommBoardModule(new CommBoardSetup { Settings = settings, Pads = new[] { 1, 2, 3, 4 } }, life);
            m.Begin(new PuzzleContext { Life = life, Rng = new SeededRng(5) });
            int watches = 0, echoes = 0;
            m.WatchStarted += (p, r, v) => watches++;
            m.EchoUsed += r => echoes++;

            Assert.IsFalse(c.TryEcho(m), "only during YOUR TURN");
            m.FinishWatch();
            m.Press(m.CurrentRound.Expected[0]);
            Assert.IsTrue(c.TryEcho(m));
            Assert.AreEqual(CommBoardPhase.Watch, m.Phase);
            Assert.AreEqual(0, m.InputIndex, "partial input discarded");
            Assert.AreEqual(1, watches);
            Assert.AreEqual(1, echoes);
            Assert.AreEqual(100, life.Points, "no damage");
            m.FinishWatch();
            Assert.IsFalse(c.TryEcho(m), "no charges left");
        }

        [Test]
        public void No_Board_Data_Means_No_Powers()
        {
            _db.commBoard.present = false;
            var c = new CommState(_db, new FlagStore(_db));
            Assert.IsNull(c.EchoPower);
            c.RefillPowers();
            Assert.IsFalse(c.TryUsePower("pw-echo"));
        }
    }
}
