using System.Collections.Generic;
using System.Linq;
using AdventureLens.Core.Content;
using AdventureLens.Core.Flow;
using AdventureLens.Core.Life;
using AdventureLens.Core.Noise;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.CommBoard;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.EditMode
{
    /// <summary>SW3: noise profiles. Encounter overrides world; stages advance on progressesOn; separate from music.</summary>
    public class NoiseTrackerTests
    {
        private static NoiseProfileRecord Profile(string id, string progressesOn, int stages, bool loopLast = false)
        {
            var p = new NoiseProfileRecord { id = id, key = id, name = id, progressesOn = progressesOn };
            for (int i = 1; i <= stages; i++)
            {
                p.stages.Add(new NoiseStageRecord { index = i, audioId = "a" + i, intensity = 0.2f * i, loop = loopLast && i == stages });
            }

            return p;
        }

        private ContentDatabase _db;

        [SetUp]
        public void SetUp()
        {
            _db = ScriptableObject.CreateInstance<ContentDatabase>();
            _db.worlds.Add(new WorldRecord { id = "w1", key = "world-1", noiseProfileId = "np-world" });
            _db.stages.Add(new StageRecord { id = "s1", key = "stage-1", worldId = "w1" });
            _db.encounters.Add(new EncounterRecord { id = "e1", key = "enc-plain", stageId = "s1" });
            _db.encounters.Add(new EncounterRecord { id = "e2", key = "enc-hack", stageId = "s1", noiseProfileId = "np-hack" });
            _db.noiseProfiles.Add(Profile("np-world", "round", 3));
            _db.noiseProfiles.Add(Profile("np-hack", "miss", 2, loopLast: true));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_db);

        [Test]
        public void Encounter_Profile_Overrides_World()
        {
            Assert.AreEqual("np-hack", NoiseProfiles.ResolveForEncounter(_db, "enc-hack").id);
            Assert.AreEqual("np-world", NoiseProfiles.ResolveForEncounter(_db, "enc-plain").id);
        }

        [Test]
        public void No_Profile_Authored_Keeps_Tracker_Silent()
        {
            _db.worlds[0].noiseProfileId = null;
            var t = new NoiseTracker();
            int changes = 0;
            t.StageChanged += s => changes++;
            t.BeginEncounter(NoiseProfiles.ResolveForEncounter(_db, "enc-plain"));
            Assert.IsFalse(t.IsActive);
            Assert.IsFalse(t.Notify(NoiseEvent.Round));
            Assert.AreEqual(0, changes);
        }

        [Test]
        public void Round_Profile_Steps_On_Rounds_Only_And_Clamps()
        {
            var t = new NoiseTracker();
            var seen = new List<int>();
            t.StageChanged += s => seen.Add(s?.index ?? 0);
            t.BeginEncounter(Profile("p", "round", 3));
            Assert.IsFalse(t.Notify(NoiseEvent.Miss));
            Assert.IsFalse(t.Notify(NoiseEvent.Lock));
            Assert.IsTrue(t.Notify(NoiseEvent.Round));
            Assert.IsTrue(t.Notify(NoiseEvent.Round));
            Assert.IsFalse(t.Notify(NoiseEvent.Round), "clamped at the last stage");
            Assert.AreEqual(3, t.CurrentStage.index);
            t.EndEncounter();
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 0 }, seen, "0 = stopped");
        }

        [Test]
        public void Miss_Profile_Holds_Looping_Last_Stage_And_Restarts_Next_Encounter()
        {
            var p = Profile("p", "miss", 2, loopLast: true);
            var t = new NoiseTracker();
            t.BeginEncounter(p);
            t.Notify(NoiseEvent.Miss);
            t.Notify(NoiseEvent.Miss);
            Assert.AreEqual(2, t.CurrentStage.index);
            Assert.IsTrue(t.CurrentStage.loop);
            t.BeginEncounter(p);
            Assert.AreEqual(1, t.CurrentStage.index, "round / miss progress resets with the encounter");
        }

        [Test]
        public void Encounter_Profile_Picks_Stage_At_Start_And_Holds()
        {
            var p = Profile("p", "encounter", 3);
            var t = new NoiseTracker();
            t.BeginEncounter(p);
            Assert.AreEqual(1, t.CurrentStage.index);
            Assert.IsFalse(t.Notify(NoiseEvent.Round));
            Assert.IsFalse(t.Notify(NoiseEvent.Miss));
            t.BeginEncounter(p);
            Assert.AreEqual(2, t.CurrentStage.index);
            t.BeginEncounter(p);
            t.BeginEncounter(p);
            Assert.AreEqual(3, t.CurrentStage.index, "clamped");
        }

        [Test]
        public void Lock_Profile_Carries_Across_Encounters_And_Restores()
        {
            var p = Profile("p", "lock", 3);
            var t = new NoiseTracker();
            t.BeginEncounter(p);
            Assert.IsTrue(t.Notify(NoiseEvent.Lock));
            t.EndEncounter();
            t.BeginEncounter(p);
            Assert.AreEqual(2, t.CurrentStage.index, "lock progress carries over");

            var saved = t.Carried.ToList();
            var fresh = new NoiseTracker();
            fresh.RestoreCarried(saved);
            fresh.BeginEncounter(p);
            Assert.AreEqual(2, fresh.CurrentStage.index);
        }

        [Test]
        public void Game_Authored_Mode_Holds_Stage()
        {
            var t = new NoiseTracker();
            t.BeginEncounter(Profile("p", "heartbeat", 3));
            Assert.AreEqual(1, t.CurrentStage.index);
            Assert.IsFalse(t.Notify(NoiseEvent.Round));
            Assert.IsFalse(t.Notify(NoiseEvent.Miss));
            Assert.IsFalse(t.Notify(NoiseEvent.Lock));
        }

        [Test]
        public void Comm_Board_Rounds_And_Misses_Drive_The_Tracker()
        {
            var settings = CommBoardSettings.CreateDefaults();
            settings.sequenceLengths = new[] { 3, 3 };
            var setup = new CommBoardSetup
            {
                Settings = settings,
                Pattern = new CommPatternRecord { hasPattern = true, rounds = 2, defaultVariation = "normal", defaultSequenceSource = "randomized" },
                Pads = new[] { 1, 2, 3, 4 }
            };
            var life = new PlayerLife(PlayerLifeConfig.CreateDefault());
            var m = new CommBoardModule(setup, life);
            m.Begin(new PuzzleContext { Life = life, Rng = new SeededRng(3) });

            var roundT = new NoiseTracker();
            roundT.BeginEncounter(Profile("r", "round", 3));
            var missT = new NoiseTracker();
            missT.BeginEncounter(Profile("m", "miss", 3));
            using (roundT.Attach(m))
            using (missT.Attach(m))
            {
                m.FinishWatch();
                int wrong = Enumerable.Range(1, 4).First(p => p != m.CurrentRound.Expected[0]);
                m.Press(wrong);
                Assert.AreEqual(2, missT.CurrentStage.index, "a miss steps the miss profile");
                Assert.AreEqual(1, roundT.CurrentStage.index, "a miss alone does not finish the round");
                m.ContinueAfterMiss();
                m.FinishWatch();
                foreach (var pad in m.CurrentRound.Expected.ToList()) m.Press(pad);
                Assert.AreEqual(2, roundT.CurrentStage.index, "a finished round steps the round profile");
            }

            // Unhooked: further play does not step.
            m.ContinueAfterRound();
            m.FinishWatch();
            foreach (var pad in m.CurrentRound.Expected.ToList()) m.Press(pad);
            Assert.AreEqual(2, roundT.CurrentStage.index);
        }

        [Test]
        public void Session_Owns_One_Tracker()
        {
            var a = new AdventureSession(_db);
            var b = new AdventureSession(_db);
            Assert.IsNotNull(a.Noise);
            Assert.AreNotSame(a.Noise, b.Noise, "a New Game starts fresh noise");
        }
    }
}
