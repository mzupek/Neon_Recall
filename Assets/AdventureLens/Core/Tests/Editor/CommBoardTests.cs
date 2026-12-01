using System.Collections.Generic;
using System.Linq;
using AdventureLens.Core.Content;
using AdventureLens.Core.Life;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.CommBoard;
using NUnit.Framework;

namespace AdventureLens.Core.Tests.EditMode
{
    /// <summary>SW2: comm_board runtime (Simon board, no enemy). Rounds, variations, seeded randomization, miss life.</summary>
    public class CommBoardTests
    {
        private static CommPatternRecord ThreeRounds() => new CommPatternRecord
        {
            hasPattern = true,
            rounds = 3,
            defaultVariation = "normal",
            defaultSequenceSource = "authored",
            roundsSpec = new List<CommPatternRoundRecord>
            {
                new CommPatternRoundRecord { index = 1, variation = "normal", sequenceSource = "authored", sequence = new List<int> { 1, 2, 3 } },
                new CommPatternRoundRecord { index = 2, variation = "reverse" },
                new CommPatternRoundRecord { index = 3, variation = "normal", sequenceSource = "randomized" }
            }
        };

        private static PlayerLife Life() => new PlayerLife(PlayerLifeConfig.CreateDefault()); // 5 hearts, 100 points

        private static CommBoardModule Start(CommBoardSetup setup, IPlayerLife life, int seed = 7)
        {
            var m = new CommBoardModule(setup, life);
            m.Begin(new PuzzleContext { Life = life, Rng = new SeededRng(seed) });
            return m;
        }

        private static void TapBack(CommBoardModule m)
        {
            m.FinishWatch();
            foreach (var pad in m.CurrentRound.Expected.ToList()) m.Press(pad);
        }

        [Test]
        public void Registered_As_Comm_Board()
        {
            PuzzleModuleRegistry.ResetForTests();
            Assert.IsTrue(PuzzleModuleRegistry.IsRegistered("comm_board"));
            Assert.AreEqual("comm_board", PuzzleModuleRegistry.Create("comm_board").ModuleType);
        }

        [Test]
        public void Four_Pad_Board_Plays_Normal_Reverse_And_Randomized_Rounds()
        {
            var life = Life();
            var m = Start(new CommBoardSetup { Pattern = ThreeRounds(), Pads = new[] { 1, 2, 3, 4 } }, life);
            PuzzleOutcome outcome = null;
            m.Finished += o => outcome = o;

            Assert.AreEqual(3, m.TotalRounds);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, m.Rounds[0].Expected);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, m.Rounds[1].Playback, "round 2 replays the authored sequence");
            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, m.Rounds[1].Expected, "reverse: tap it back backwards");
            Assert.IsTrue(m.Rounds[2].Randomized);
            Assert.AreEqual(3, m.Rounds[2].Playback.Count);
            Assert.IsTrue(m.Rounds[2].Playback.All(p => p >= 1 && p <= 4));

            TapBack(m);
            Assert.AreEqual(CommBoardPhase.ResolvingRound, m.Phase);
            m.ContinueAfterRound();
            TapBack(m);
            m.ContinueAfterRound();
            TapBack(m);
            Assert.AreEqual(CommBoardPhase.Won, m.Phase);
            Assert.IsTrue(outcome.Won);
            Assert.IsTrue(outcome.Perfect);
            Assert.AreEqual(1f, m.Progress);
            Assert.AreEqual(100, life.Points);
        }

        [Test]
        public void Randomized_Rounds_Repeat_With_The_Same_Seed()
        {
            var a = Start(new CommBoardSetup { Pattern = ThreeRounds(), Pads = new[] { 1, 2, 3, 4 } }, Life(), seed: 42);
            var b = Start(new CommBoardSetup { Pattern = ThreeRounds(), Pads = new[] { 1, 2, 3, 4 } }, Life(), seed: 42);
            CollectionAssert.AreEqual(a.Rounds[2].Playback, b.Rounds[2].Playback);
        }

        [Test]
        public void Lock_In_Set_Sequence_Wins_For_Authored_Rounds()
        {
            var pattern = ThreeRounds();
            var m = Start(new CommBoardSetup { Pattern = pattern, Pads = new[] { 1, 2, 3, 4 }, BaseSequence = new[] { 4, 1 } }, Life());
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, m.Rounds[0].Playback, "a round's own authored sequence still wins");
            CollectionAssert.AreEqual(new[] { 1, 4 }, m.Rounds[1].Expected, "reverse of the set's sequence");
            Assert.AreEqual(2, m.Rounds[2].Playback.Count, "randomized round takes the set's length");
        }

        [Test]
        public void Reverse_Round_Rejects_Forward_Taps()
        {
            var life = Life();
            var m = Start(new CommBoardSetup { Pattern = ThreeRounds(), Pads = new[] { 1, 2, 3, 4 } }, life);
            TapBack(m);
            m.ContinueAfterRound();
            m.FinishWatch();
            Assert.AreEqual(CommPressResult.Miss, m.Press(1));
            Assert.AreEqual(90, life.Points, "missDamage 10 = half a heart");
            Assert.AreEqual(CommBoardPhase.ResolvingMiss, m.Phase);
            m.ContinueAfterMiss();
            Assert.AreEqual(CommBoardPhase.Watch, m.Phase, "the same round plays again");
            Assert.AreEqual(1, m.RoundIndex);
        }

        [Test]
        public void No_Mid_Sequence_Attempt_Cap_By_Default()
        {
            var life = Life();
            var m = Start(new CommBoardSetup { Pattern = ThreeRounds(), Pads = new[] { 1, 2, 3, 4 } }, life);
            for (var i = 0; i < 9; i++)
            {
                m.FinishWatch();
                m.Press(4);
                Assert.AreEqual(CommBoardPhase.ResolvingMiss, m.Phase, $"miss {i + 1}");
                m.ContinueAfterMiss();
            }

            Assert.AreEqual(10, life.Points);
            m.FinishWatch();
            m.Press(4);
            Assert.AreEqual(CommBoardPhase.Lost, m.Phase, "0 life loses (continue rules apply)");
        }

        [Test]
        public void Retry_Attempts_Caps_Misses_When_Authored()
        {
            var settings = CommBoardSettings.CreateDefaults();
            settings.retryAttempts = 2;
            var m = Start(new CommBoardSetup { Settings = settings, Pattern = ThreeRounds(), Pads = new[] { 1, 2, 3, 4 } }, Life());
            m.FinishWatch();
            m.Press(4);
            m.ContinueAfterMiss();
            m.FinishWatch();
            m.Press(4);
            Assert.AreEqual(CommBoardPhase.Lost, m.Phase);
        }

        [Test]
        public void Miss_Can_Cost_A_Whole_Heart_Or_Nothing()
        {
            var settings = CommBoardSettings.CreateDefaults();
            settings.missDamage = 20;
            var life = Life();
            var m = Start(new CommBoardSetup { Settings = settings, Pattern = ThreeRounds(), Pads = new[] { 1, 2, 3, 4 } }, life);
            m.FinishWatch();
            m.Press(4);
            Assert.AreEqual(80, life.Points);

            var free = CommBoardSettings.CreateDefaults();
            free.missSpendsLife = false;
            var life2 = Life();
            var m2 = Start(new CommBoardSetup { Settings = free, Pattern = ThreeRounds(), Pads = new[] { 1, 2, 3, 4 } }, life2);
            m2.FinishWatch();
            m2.Press(4);
            Assert.AreEqual(100, life2.Points);
        }

        [Test]
        public void Locked_Pad_Press_Is_Ignored_Not_A_Miss()
        {
            var life = Life();
            var m = Start(new CommBoardSetup { Pattern = ThreeRounds(), Pads = new[] { 1, 2, 3, 4 } }, life);
            m.FinishWatch();
            Assert.AreEqual(CommPressResult.Ignored, m.Press(7));
            Assert.AreEqual(100, life.Points);
        }

        [Test]
        public void No_Pattern_Uses_Sequence_Lengths_Randomized()
        {
            var p = new ModuleParams().Set("padCount", 4).SetList("sequenceLengths", 2, 3, 4).Set("missDamage", 10);
            var check = new ValidationList();
            var settings = CommBoardSettings.FromParams(p, check);
            Assert.IsTrue(check.Ok, string.Join("\n", check.Errors));
            var m = Start(new CommBoardSetup { Settings = settings }, Life());
            Assert.AreEqual(3, m.TotalRounds);
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, m.Rounds.Select(r => r.Playback.Count));
        }

        [Test]
        public void Params_Validation()
        {
            var check = new ValidationList();
            CommBoardSettings.FromParams(new ModuleParams().Set("padCount", 3).Set("missDamage", 15).Set("missFeedback", "buzzer").Set("wobble", 1), check);
            Assert.IsTrue(check.Errors.Any(e => e.Contains("padCount")));
            Assert.IsTrue(check.Errors.Any(e => e.Contains("missDamage")));
            Assert.IsTrue(check.Errors.Any(e => e.Contains("missFeedback")));
            Assert.IsTrue(check.Warnings.Any(w => w.Contains("wobble")));

            var warn = new ValidationList();
            CommBoardSettings.FromParams(new ModuleParams().Set("missDamage", 30), warn);
            Assert.IsTrue(warn.Ok);
            Assert.IsTrue(warn.Warnings.Any(w => w.Contains("missDamage 30")));
        }

        [Test]
        public void Unknown_Variation_Fails_Loudly()
        {
            var pattern = ThreeRounds();
            pattern.roundsSpec[1].variation = "zigzag";
            Assert.Throws<System.InvalidOperationException>(() => Start(new CommBoardSetup { Pattern = pattern, Pads = new[] { 1, 2, 3, 4 } }, Life()));
        }

        [Test]
        public void Setup_From_Encounter_Uses_Encounter_Then_Difficulty_Miss_Damage()
        {
            var enc = new EncounterRecord { moduleId = "comm_board", hasMissDamage = true, missDamage = 10, pattern = ThreeRounds() };
            enc.moduleParams.Add(new TuningParam { key = "padCount", kind = TuningParamKind.Number, numberValue = 4 });
            var setup = CommBoardSetupFactory.FromEncounter(enc, null, null, new[] { 1, 2, 3, 4 }, null);
            Assert.AreEqual(10, setup.Settings.missDamage);
            Assert.AreSame(enc.pattern, setup.Pattern);
            var hard = new DifficultyProfileRecord { key = "hard", hasMissDamage = true, missDamage = 20 };
            Assert.AreEqual(20, CommBoardSetupFactory.FromEncounter(enc, null, hard, null, null).Settings.missDamage);
        }

        // ---------------- SW4 static miss feedback ----------------

        [Test]
        public void Miss_Plays_Static_Cue_From_CommBoard_Audio()
        {
            var db = UnityEngine.ScriptableObject.CreateInstance<ContentDatabase>();
            try
            {
                db.commBoard.present = true;
                db.commBoard.staticMissAudioId = "aud-static";
                var m = Start(new CommBoardSetup { Pattern = ThreeRounds(), Pads = new[] { 1, 2, 3, 4 } }, Life());
                var played = new List<string>();
                using (CommMissFeedback.Attach(m, db, played.Add))
                {
                    m.FinishWatch();
                    m.Press(4); // round 1 expects 1, 2, 3
                }

                CollectionAssert.AreEqual(new[] { "aud-static" }, played);
                Assert.AreEqual("static", m.Settings.missFeedback);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(db);
            }
        }

        [Test]
        public void Static_Cue_Absent_Or_Unknown_Mode_Plays_Nothing()
        {
            var db = UnityEngine.ScriptableObject.CreateInstance<ContentDatabase>();
            try
            {
                Assert.IsNull(CommMissFeedback.AudioIdFor(db, "static"), "no clip authored");
                db.commBoard.staticMissAudioId = "aud-static";
                Assert.AreEqual("aud-static", CommMissFeedback.AudioIdFor(db, null), "omitted mode means static");
                Assert.IsNull(CommMissFeedback.AudioIdFor(db, "buzzer"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(db);
            }
        }
    }
}
