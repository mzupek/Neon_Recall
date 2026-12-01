using AdventureLens.Core.Content;
using AdventureLens.Core.Flow;
using NeonRecall.Shell.Framework;
using NUnit.Framework;
using UnityEngine;

namespace NeonRecall.Title.Tests
{
    /// <summary>SW5: miss damage precedence on the shared life, data continuePolicy, and the lost encounter's world.</summary>
    public class NeonRecallSw5Tests
    {
        private ContentDatabase _copy;

        private ContentDatabase Copy()
        {
            NeonRecallContent.ResetCache();
            var baked = NeonRecallContent.Database;
            Assert.IsNotNull(baked, "baked NeonRecallContent.asset not reachable");
            _copy = Object.Instantiate(baked);
            return _copy;
        }

        [TearDown]
        public void TearDown()
        {
            NeonRecallContent.SetOverrideForTests(null);
            NeonRecallContent.DifficultyKey = NeonRecallContent.DefaultDifficultyKey;
            AdventureSessionService.ResetForTests();
            if (_copy != null) Object.DestroyImmediate(_copy);
        }

        [Test]
        public void Real_Content_Keeps_Tuning_Miss_Damage_And_Unlimited_Adventure_Continues()
        {
            var db = Copy();
            Assert.AreEqual(10, NeonRecallLife.MissDamage(db, NeonRecallContent.GateDroneEncounterKey, -1));
            Assert.AreEqual(ContinuePolicy.ContinueToWorldStart, AdventureSession.PolicyFor(db, GamePlayMode.Adventure));
            Assert.AreEqual(ContinuePolicy.GameOver, AdventureSession.PolicyFor(db, GamePlayMode.Classic), "Classic keeps its game over");
        }

        [Test]
        public void Encounter_Then_Difficulty_Miss_Damage_Override_Tuning()
        {
            var db = Copy();
            // The 3.1 export sets difficulty missDamage (story/normal 10, hard 20); clear it so each layer is tested alone.
            foreach (var d in db.difficultyProfiles) d.hasMissDamage = false;
            var gate = db.FindEncounter(NeonRecallContent.GateDroneEncounterKey);
            gate.hasMissDamage = true;
            gate.missDamage = 20;
            Assert.AreEqual(20, NeonRecallLife.MissDamage(db, NeonRecallContent.GateDroneEncounterKey, -1), "encounter missDamage over tuning");

            var normal = db.FindDifficulty("normal");
            normal.hasMissDamage = true;
            normal.missDamage = 10;
            Assert.AreEqual(10, NeonRecallLife.MissDamage(db, NeonRecallContent.GateDroneEncounterKey, -1), "difficulty wins");
            Assert.AreEqual(20, NeonRecallLife.MissDamage(db, NeonRecallContent.GateDroneEncounterKey, -1, "hard"), "other profiles fall through");
        }

        [Test]
        public void Lost_Encounter_Is_Remembered_For_The_Continue_And_Cleared_By_New_Game()
        {
            AdventureSessionService.RecordLoss(NeonRecallContent.GateDroneEncounterKey);
            Assert.AreEqual(NeonRecallContent.GateDroneEncounterKey, AdventureSessionService.LastLostEncounterKey);
            var target = AdventureSessionService.ContinueToWorldStart(AdventureSessionService.LastLostEncounterKey);
            Assert.IsNotNull(target.WorldId);
            Assert.IsTrue(AdventureSessionService.Current.IsWorldStartReplay);
            AdventureSessionService.StartNew();
            Assert.IsNull(AdventureSessionService.LastLostEncounterKey);
        }
    }
}
