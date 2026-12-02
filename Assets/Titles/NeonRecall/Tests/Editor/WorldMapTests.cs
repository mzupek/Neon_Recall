using System.IO;
using System.Linq;
using AdventureLens.Core.Content;
using AdventureLens.Core.Flow;
using NeonRecall.Shell.Framework;
using NUnit.Framework;
using UnityEngine;

namespace NeonRecall.Title.Tests
{
    /// <summary>
    /// World map (Dec 1 plan + revision): nodes from the baked Forge map, unlock rules, the thin save round trip,
    /// and the per-world first-entry intro rule. Pure logic on the real baked content.
    /// </summary>
    public class WorldMapTests
    {
        private const string HoverKey = "enc-hover-test";
        private ContentDatabase _db;
        private string _savePath;

        [SetUp]
        public void SetUp()
        {
            NeonRecallContent.ResetCache();
            _db = NeonRecallContent.Database;
            Assert.IsNotNull(_db, "baked NeonRecallContent.asset not reachable");
            AdventureSessionService.ResetForTests();
            WorldMapService.ResetState();
            _savePath = Path.Combine(Path.GetTempPath(), "nr_worldmap_test_" + System.Guid.NewGuid().ToString("N") + ".json");
            WorldMapSave.PathOverride = _savePath;
        }

        [TearDown]
        public void TearDown()
        {
            WorldMapSave.Clear();
            WorldMapSave.PathOverride = null;
            WorldMapService.ResetState();
            AdventureSessionService.ResetForTests();
        }

        private WorldMapDefinition World1() => WorldMapDefinition.Build(_db, _db.header.startWorldId);

        // ---------------- definition ----------------

        [Test]
        public void World1_Map_Has_Mentor_Hover_Gate_And_The_Intro_Is_Not_A_Node()
        {
            var def = World1();
            var world = _db.FindWorld(_db.header.startWorldId);
            CollectionAssert.AreEqual(new[] { "Meet Your Mentor", "Hover Runs", "The Gate" }, def.Nodes.Select(n => n.Label).ToArray(), string.Join(" | ", def.Nodes));
            Assert.AreEqual(world.entrySceneId, def.IntroSceneId, "the world intro comes from worlds[].entrySceneId");
            Assert.IsFalse(def.Nodes.Any(n => n.Steps.Any(s => s.SceneId == world.entrySceneId && s.Kind == World1StepKind.Cutscene)), "the intro is not inside any node");
            Assert.IsTrue(def.Nodes[0].HasMentor);
            CollectionAssert.AreEqual(new[] { World1StepKind.HoverChain }, def.Nodes[1].Steps.Select(s => s.Kind).ToArray());
            Assert.AreEqual(_db.FindEncounter(HoverKey).id, def.Nodes[1].Steps[0].EncounterId);
            CollectionAssert.AreEqual(new[] { World1StepKind.GateApproach, World1StepKind.Battle }, def.Nodes[2].Steps.Select(s => s.Kind).ToArray(), "The Gate = Gate approach + Gate");
            Assert.AreEqual(def.Nodes[0].Id, def.StartNodeId);
            Assert.AreEqual(2, def.Paths.Count);
        }

        [Test]
        public void Importer_Keeps_Node_Pos_Paths_And_Backdrop()
        {
            var world = _db.FindWorld(_db.header.startWorldId);
            StringAssert.StartsWith("df22e7b0", world.mapBackgroundAssetId, "map.backgroundAssetId survives the bake");
            Assert.AreEqual(3, world.mapNodes.Count);
            Assert.IsTrue(world.mapNodes.All(n => n.hasPos), "every node keeps its pos");
            var gate = world.mapNodes.First(n => n.id == "n-the_gate");
            Assert.AreEqual(0.3326f, gate.posX, 0.001f);
            Assert.AreEqual(0.8216f, gate.posY, 0.001f);
            Assert.AreEqual(2, world.mapPaths.Count, "map.paths survive the bake");
            Assert.IsTrue(world.mapPaths.Any(p => p.from == "n-meet_your_mentor" && p.to == "n-the_gate"));
            Assert.AreEqual(world.mapBackgroundAssetId, World1().BackgroundAssetId);
        }

        [Test]
        public void PreMap_Forge_Uses_The_Placeholder_Layout_Until_Reauthored()
        {
            var def = World1();
            Assert.AreEqual("fallback:world1-order", def.Source, "Forge still starts the map on the Intro stage");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(World1MapPlaceholderLayout.NodeX[i], def.Nodes[i].X, 1e-4f);
                Assert.AreEqual(World1MapPlaceholderLayout.NodeY[i], def.Nodes[i].Y, 1e-4f);
            }

            Assert.AreEqual(0.120f, def.Nodes[0].X, 0.002f);
            Assert.AreEqual(0.890f, def.Nodes[0].Y, 0.002f);
            Assert.Greater(def.Paths[0].Waypoints.Count, 0, "the placeholder path bends along the preview polyline");
        }

        [Test]
        public void Reauthored_Forge_Map_Is_Used_As_Is()
        {
            var db = Object.Instantiate(_db);
            try
            {
                var world = db.FindWorld(db.header.startWorldId);
                var mentorStage = db.FindStage("meet_your_mentor");
                var hoverStage = db.FindStage("intro");
                // What Indie Forge Assistant is authoring: start on the Mentor, hover after Mentor, own labels and pos.
                world.mapStartNodeId = "n-meet_your_mentor";
                mentorStage.unlockAfter.Clear();
                hoverStage.unlockAfter.Clear();
                hoverStage.unlockAfter.Add(mentorStage.id);
                hoverStage.entrySceneId = null;
                var hoverNode = world.mapNodes.First(n => n.id == "n-intro");
                hoverNode.label = "Hover Runs (Forge)";
                hoverNode.posX = 0.5f;
                hoverNode.posY = 0.6f;

                var def = WorldMapDefinition.Build(db, world.id);
                Assert.AreEqual("forge", def.Source);
                Assert.AreEqual("n-meet_your_mentor", def.StartNodeId);
                var hover = def.Find("n-intro");
                Assert.AreEqual("Hover Runs (Forge)", hover.Label);
                Assert.AreEqual(0.5f, hover.X, 1e-4f);
                Assert.AreEqual(0.6f, hover.Y, 1e-4f);
                CollectionAssert.AreEqual(new[] { "n-meet_your_mentor" }, hover.UnlockAfter);
                CollectionAssert.Contains(def.Find("n-the_gate").UnlockAfter, "n-meet_your_mentor", "Gate unlockAfter from Forge");
                Assert.IsFalse(string.IsNullOrEmpty(def.Find("n-the_gate").ConditionJson), "Gate keeps its hoverboard_test_passed condition");
            }
            finally
            {
                Object.DestroyImmediate(db);
            }
        }

        // ---------------- unlock logic ----------------

        [Test]
        public void New_Game_Only_Mentor_Is_Open_Others_Locked_But_Visible()
        {
            var def = World1();
            var session = AdventureSessionService.StartNew();
            var progress = new WorldMapProgress();
            Assert.AreEqual(WorldMapNodeState.Open, def.StateOf(def.Nodes[0], progress, session));
            Assert.AreEqual(WorldMapNodeState.Locked, def.StateOf(def.Nodes[1], progress, session));
            Assert.AreEqual(WorldMapNodeState.Locked, def.StateOf(def.Nodes[2], progress, session));
            Assert.IsTrue(def.Nodes.All(n => def.IsVisible(n, progress, session)), "locked nodes are drawn");
            Assert.AreEqual(def.Nodes[0], def.NextOpenNode(progress, session));
        }

        [Test]
        public void Mentor_Grants_Hoverboard_And_Unlocks_Hover_Then_Hover_Unlocks_Gate()
        {
            var def = World1();
            var session = AdventureSessionService.StartNew();
            var progress = new WorldMapProgress();
            Assert.IsFalse(session.Flags.GetBool("has_hoverboard"));

            def.MarkCleared(def.Nodes[0], progress, session);
            Assert.IsTrue(session.Flags.GetBool("has_hoverboard"), "clearing Meet Your Mentor sets has_hoverboard");
            Assert.AreEqual(WorldMapNodeState.Cleared, def.StateOf(def.Nodes[0], progress, session));
            Assert.AreEqual(WorldMapNodeState.Open, def.StateOf(def.Nodes[1], progress, session), "Hover Runs opens after the Mentor");
            Assert.AreEqual(WorldMapNodeState.Locked, def.StateOf(def.Nodes[2], progress, session), "The Gate waits for Hover Runs");

            // The hover chain's onWin sets hoverboard_test_passed and the flow marks the encounter cleared.
            session.Flags.Set("hoverboard_test_passed", new FlagValue { type = FlagType.Bool, boolValue = true });
            session.MarkCleared(_db.FindEncounter(HoverKey).id);
            Assert.AreEqual(WorldMapNodeState.Cleared, def.StateOf(def.Nodes[1], progress, session), "a node with encounters clears when they are cleared");
            Assert.AreEqual(WorldMapNodeState.Open, def.StateOf(def.Nodes[2], progress, session));

            def.MarkCleared(def.Nodes[2], progress, session);
            Assert.AreEqual(WorldMapNodeState.Cleared, def.StateOf(def.Nodes[2], progress, session));
            Assert.IsTrue(session.IsCleared(_db.FindEncounter(NeonRecallContent.GateDroneEncounterKey).id), "a Gate win marks the battle cleared");
            Assert.IsNull(def.NextOpenNode(progress, session));
        }

        [Test]
        public void Gate_Stays_Locked_Without_Its_Forge_Condition_Even_After_Hover_Node()
        {
            var def = World1();
            var session = AdventureSessionService.StartNew();
            var progress = new WorldMapProgress();
            progress.MarkNodeCleared(def.Nodes[0].Id);
            progress.MarkNodeCleared(def.Nodes[1].Id);
            Assert.AreEqual(WorldMapNodeState.Locked, def.StateOf(def.Nodes[2], progress, session), "hoverboard_test_passed is still false");
        }

        [Test]
        public void Condition_Evaluator_Handles_Flag_Ops()
        {
            var session = AdventureSessionService.StartNew();
            var passed = _db.FindFlag("hoverboard_test_passed").id;
            var pads = _db.FindFlag("comm_pads").id;
            string Bool(string op, string v) => "{\"flag\":{\"flagId\":\"" + passed + "\",\"op\":\"" + op + "\",\"value\":" + v + "}}";
            Assert.IsTrue(WorldMapCondition.Evaluate(null, session.Flags));
            Assert.IsFalse(WorldMapCondition.Evaluate(Bool("eq", "true"), session.Flags));
            Assert.IsTrue(WorldMapCondition.Evaluate(Bool("neq", "true"), session.Flags));
            session.Flags.Set(passed, new FlagValue { type = FlagType.Bool, boolValue = true });
            Assert.IsTrue(WorldMapCondition.Evaluate(Bool("eq", "true"), session.Flags));
            session.Comm.AddPads(2);
            var gte = "{\"all\":[" + Bool("eq", "true") + ",{\"flag\":{\"flagId\":\"" + pads + "\",\"op\":\"gte\",\"value\":6}}]}";
            Assert.AreEqual(session.Comm.PadCount >= 6, WorldMapCondition.Evaluate(gte, session.Flags));
        }

        [Test]
        public void Node_Steps_Play_Only_That_Node_Then_Done()
        {
            var def = World1();
            var session = AdventureSessionService.StartNew();
            var flow = new World1Flow(session, def.WorldId, null, def.Nodes[0].Steps);
            flow.Start();
            Assert.AreEqual(World1FlowState.Cutscene, flow.State);
            Assert.IsTrue(flow.CurrentStep.IsMentor);
            flow.CompleteCutscene();
            Assert.AreEqual(World1FlowState.Done, flow.State, "the Mentor node ends after its cutscene (back to the map)");

            var intro = new World1Flow(session, def.WorldId, null, def.IntroSteps());
            intro.Start();
            Assert.AreEqual(def.IntroSceneId, intro.CurrentStep.SceneId);
            intro.CompleteCutscene();
            Assert.AreEqual(World1FlowState.Done, intro.State);
        }

        // ---------------- save round trip ----------------

        [Test]
        public void Thin_Save_Round_Trips_Flags_Cleared_Nodes_Comm_And_World()
        {
            var def = World1();
            var session = AdventureSessionService.StartNew();
            var progress = new WorldMapProgress { currentWorldId = def.WorldId };
            progress.MarkIntroSeen(def.WorldId);
            def.MarkCleared(def.Nodes[0], progress, session);
            var hover = _db.FindEncounter(HoverKey);
            session.Flags.Set("hoverboard_test_passed", new FlagValue { type = FlagType.Bool, boolValue = true });
            session.MarkCleared(hover.id);
            session.Comm.AddPads(4);
            foreach (var set in hover.lockInSetIds)
            {
                session.Comm.GrantSet(set);
                session.Comm.LockInSet(set);
            }
            progress.LastNodeId = def.Nodes[1].Id;
            var pads = session.Comm.UnlockedPadList().OrderBy(p => p).ToArray();
            var lockedSets = session.Comm.LockedSets.OrderBy(s => s).ToArray();

            Assert.IsFalse(WorldMapSave.Exists);
            WorldMapSave.Write(session, progress);
            Assert.IsTrue(WorldMapSave.Exists);

            var data = WorldMapSave.TryRead();
            Assert.IsNotNull(data);
            var restored = new AdventureSession(_db);
            data.ApplyTo(restored);
            var p2 = data.progress;

            Assert.AreEqual(def.WorldId, p2.currentWorldId);
            Assert.IsTrue(p2.HasSeenIntro(def.WorldId));
            CollectionAssert.AreEquivalent(progress.clearedNodes, p2.clearedNodes);
            Assert.AreEqual(def.Nodes[1].Id, p2.LastNodeId);
            Assert.IsTrue(restored.Flags.GetBool("has_hoverboard"));
            Assert.IsTrue(restored.Flags.GetBool("hoverboard_test_passed"));
            Assert.IsTrue(restored.IsCleared(hover.id));
            CollectionAssert.AreEqual(pads, restored.Comm.UnlockedPadList().OrderBy(p => p).ToArray(), "pads survive");
            CollectionAssert.AreEqual(lockedSets, restored.Comm.LockedSets.OrderBy(s => s).ToArray(), "locked shard sets survive");
            foreach (var n in def.Nodes)
            {
                Assert.AreEqual(def.StateOf(n, progress, session), def.StateOf(n, p2, restored), n.Label + " state after load");
            }

            Assert.AreEqual(WorldMapNodeState.Open, def.StateOf(def.Nodes[2], p2, restored), "Continue reopens the map with The Gate open");
        }

        [Test]
        public void Unreadable_Or_Missing_Save_Reads_As_None()
        {
            Assert.IsNull(WorldMapSave.TryRead());
            File.WriteAllText(_savePath, "not json {");
            LogAssertIgnore();
            Assert.IsNull(WorldMapSave.TryRead());
        }

        private static void LogAssertIgnore() => UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;

        // ---------------- first-entry intro rule ----------------

        [Test]
        public void First_Entry_Plays_The_Intro_Later_Entries_Go_Straight_To_The_Map()
        {
            var def = World1();
            var progress = new WorldMapProgress();
            Assert.IsTrue(def.HasIntro);
            Assert.IsTrue(progress.ShouldPlayIntroOnEntry(def), "first entry plays the world intro");
            progress.MarkIntroSeen(def.WorldId);
            Assert.IsFalse(progress.ShouldPlayIntroOnEntry(def), "later entries open the map directly");
        }

        [Test]
        public void Intro_Rule_Is_Per_World_And_Data_Driven()
        {
            var progress = new WorldMapProgress();
            var w1 = World1();
            progress.MarkIntroSeen(w1.WorldId);
            var w2 = new WorldMapDefinition { WorldId = "world-2-id", IntroSceneId = "w2-intro" };
            Assert.IsTrue(progress.ShouldPlayIntroOnEntry(w2), "another world's first entry still plays its own intro");
            var noIntro = new WorldMapDefinition { WorldId = "world-3-id", IntroSceneId = null };
            Assert.IsFalse(progress.ShouldPlayIntroOnEntry(noIntro), "a world with no entry scene opens its map");
        }

        [Test]
        public void Intro_Seen_Survives_The_Save_So_Continue_Skips_It()
        {
            var def = World1();
            var session = AdventureSessionService.StartNew();
            var progress = new WorldMapProgress { currentWorldId = def.WorldId };
            progress.MarkIntroSeen(def.WorldId);
            WorldMapSave.Write(session, progress);
            Assert.IsFalse(WorldMapSave.TryRead().progress.ShouldPlayIntroOnEntry(def));
        }
    }
}
