using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Flow;
using AdventureLens.Core.Puzzles;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.EditMode
{
    /// <summary>SW5: continuePolicy from data, the world-start chain, and miss damage precedence.</summary>
    public class Sw5ContinueTests
    {
        private ContentDatabase _db;

        [SetUp]
        public void SetUp()
        {
            WorldStart.UseMapChain = false;
            _db = ScriptableObject.CreateInstance<ContentDatabase>();
            _db.header.startWorldId = "w1";
            _db.worlds.Add(new WorldRecord
            {
                id = "w1",
                key = "world-1",
                mapStartNodeId = "n-intro",
                mapNodes = new List<MapNodeRecord>
                {
                    new MapNodeRecord { id = "n-gate", stageId = "s-gate" },
                    new MapNodeRecord { id = "n-intro", stageId = "s-intro" }
                }
            });
            _db.stages.Add(new StageRecord { id = "s-intro", key = "intro", worldId = "w1", entrySceneId = "scene-intro" });
            _db.stages.Add(new StageRecord { id = "s-gate", key = "gate", worldId = "w1" });
            _db.encounters.Add(new EncounterRecord { id = "e-gate", key = "enc-gate-drone", stageId = "s-gate" });
        }

        [TearDown]
        public void TearDown()
        {
            WorldStart.UseMapChain = false;
            UnityEngine.Object.DestroyImmediate(_db);
        }

        [Test]
        public void Continue_Policy_Comes_From_Data_Per_Mode()
        {
            Assert.AreEqual(ContinuePolicy.ContinueToWorldStart, new AdventureSession(_db, GamePlayMode.Adventure).Policy);
            Assert.AreEqual(ContinuePolicy.GameOver, new AdventureSession(_db, GamePlayMode.Classic).Policy);

            _db.continuePolicyAdventure = "gameOver";
            var adv = new AdventureSession(_db, GamePlayMode.Adventure);
            Assert.AreEqual(ContinuePolicy.GameOver, adv.Policy, "data wins over the built-in default");
            Assert.Throws<InvalidOperationException>(() => adv.ContinueToWorldStart("w1"));

            _db.continuePolicyAdventure = "";
            Assert.AreEqual(ContinuePolicy.ContinueToWorldStart, new AdventureSession(_db, GamePlayMode.Adventure).Policy, "empty falls back");
            Assert.AreEqual(ContinuePolicy.ContinueToWorldStart, new AdventureSession(null, GamePlayMode.Adventure).Policy);
        }

        [Test]
        public void World_Start_Uses_Map_Chain_When_No_World_Entry_Scene()
        {
            var t = WorldStart.Resolve(_db, "w1");
            Assert.AreEqual("scene-intro", t.SceneId);
            Assert.AreEqual("mapStartStage", t.Source);
            Assert.AreEqual("n-intro", t.NodeId);
            Assert.AreEqual("s-intro", t.StageId);
        }

        [Test]
        public void Interim_Rule_Prefers_World_Entry_Scene_Until_Map_Exists()
        {
            _db.worlds[0].entrySceneId = "scene-world-entry";
            Assert.AreEqual("scene-world-entry", WorldStart.Resolve(_db, "w1").SceneId);
            Assert.AreEqual("worldEntryScene", WorldStart.Resolve(_db, "w1").Source);

            WorldStart.UseMapChain = true;
            Assert.AreEqual("scene-intro", WorldStart.Resolve(_db, "w1").SceneId, "with a map the chain wins");
        }

        [Test]
        public void Node_Derived_Scene_Wins_Over_Stage_Lookup()
        {
            _db.worlds[0].mapNodes[1].sceneId = "scene-derived";
            WorldStart.UseMapChain = true;
            var t = WorldStart.Resolve(_db, "w1");
            Assert.AreEqual("scene-derived", t.SceneId);
            Assert.AreEqual("mapStartNode", t.Source);
        }

        [Test]
        public void Nothing_Exported_Leaves_Title_Route()
        {
            _db.stages[0].entrySceneId = null;
            var t = WorldStart.Resolve(_db, "w1");
            Assert.IsFalse(t.HasScene);
            Assert.AreEqual("none", t.Source);
            Assert.AreEqual("w1", t.WorldId);
        }

        [Test]
        public void Continue_Resolves_The_Lost_Encounters_World()
        {
            var s = new AdventureSession(_db);
            var t = s.ContinueToWorldStart(WorldStart.WorldOfEncounter(_db, _db.FindEncounter("enc-gate-drone")));
            Assert.AreEqual("w1", t.WorldId);
            Assert.AreEqual("scene-intro", t.SceneId);
            Assert.IsTrue(s.IsWorldStartReplay);
            Assert.AreEqual(1, s.Continues);
        }

        [Test]
        public void Miss_Damage_Precedence_Difficulty_Phase_Encounter_Module()
        {
            var enc = new EncounterRecord { hasMissDamage = true, missDamage = 20 };
            var phase = new EncounterPhaseRecord { hasMissDamage = true, missDamage = 10 };
            var diff = new DifficultyProfileRecord { hasMissDamage = true, missDamage = 20 };
            Assert.AreEqual(10, MissDamageRule.Resolve(10, null, null, null));
            Assert.AreEqual(20, MissDamageRule.Resolve(10, enc, null, null));
            Assert.AreEqual(10, MissDamageRule.Resolve(20, enc, phase, null));
            Assert.AreEqual(20, MissDamageRule.Resolve(10, enc, phase, diff));
        }
    }
}
