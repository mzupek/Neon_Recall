using System.IO;
using System.Linq;
using AdventureLens.Core.Content;
using AdventureLens.Core.Editor.Import;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.Import
{
    /// <summary>
    /// SW1: export 3.1 importer. Shard data comes from Forge's own scratch 3.1 Phase A pack (Fixtures/,
    /// copied verbatim), grafted into an in-memory copy of the real Neon Recall export. Collections Forge
    /// has not shipped yet (commBoard, noise, phases, themeSlots, attack kinds) are checked with small
    /// in-memory inputs in the shape of Forge's published contract snippet. Nothing is baked from them.
    /// </summary>
    public partial class ForgeV31ImporterTests
    {
        private static string ExportRoot => Path.Combine(Application.dataPath, "IndieForge", "game-neon-recall");
        // The last 3.0 Neon Recall export (Forge-produced, kept verbatim in Fixtures/) is the base these tests graft
        // 3.1 data onto. The live export is 3.1 since the bake, so it already carries shards, comm board and phases.
        private static string ManifestPath => Path.Combine(Application.dataPath, "AdventureLens", "Core", "Tests", "Import", "Fixtures", "neon-recall-3.0", "manifest.json");
        private static string PhaseAPath => Path.Combine(Application.dataPath, "AdventureLens", "Core", "Tests", "Import", "Fixtures", "forge-3.1-phase-a", "manifest.json");

        private ForgeImportResult _last;

        [TearDown]
        public void TearDown()
        {
            if (_last?.Database != null) Object.DestroyImmediate(_last.Database);
            _last = null;
        }

        private static JsonNode LoadReal()
        {
            Assume.That(File.Exists(ManifestPath), "Neon Recall 3.0 export fixture not found at " + ManifestPath);
            return JsonParser.Parse(File.ReadAllText(ManifestPath));
        }

        private static JsonNode LoadPhaseA()
        {
            Assume.That(File.Exists(PhaseAPath), "Forge Phase A pack not found at " + PhaseAPath);
            return JsonParser.Parse(File.ReadAllText(PhaseAPath));
        }

        /// <summary>The real export plus the Phase A pack's flags, shards, sets and trigger.</summary>
        private static JsonNode RealWithPhaseA()
        {
            var root = LoadReal();
            var a = LoadPhaseA();
            foreach (var f in a.Get("flags").Items) root.Get("flags").Add(f);
            foreach (var t in a.Get("triggers").Items) root.Get("triggers").Add(t);
            root.Set("shards", a.Get("shards"));
            root.Set("shardSets", a.Get("shardSets"));
            return root;
        }

        private ForgeImportResult Run(JsonNode root)
        {
            _last = ForgeV3Importer.Import(root.ToJson(), new ForgeImportOptions { ExportRoot = ExportRoot, VerifyFiles = false });
            return _last;
        }

        private static JsonNode J(string json) => JsonParser.Parse(json);

        private static JsonNode Gate(JsonNode root) => root.Get("encounters").Items.First(e => e.Get("key")?.StringValue == "enc-gate-drone");

        private static string FirstId(JsonNode root, string collection) => root.Get(collection).Items.First().Get("id").StringValue;

        private static void AssertError(ForgeImportResult r, string fragment)
        {
            Assert.IsFalse(r.Ok, "expected the import to fail");
            Assert.IsTrue(r.Errors.Any(e => e.Contains(fragment)), $"expected an error containing \"{fragment}\". Errors:\n{string.Join("\n", r.Errors)}");
        }

        /// <summary>A commBoard in the contract snippet's shape, using real audio ids.</summary>
        private static JsonNode CommBoard(JsonNode root, int max = 5, string extraPower = "")
        {
            var audio = FirstId(root, "audioAssets");
            var pads = string.Join(",", Enumerable.Range(1, max).Select(i =>
                $"{{\"index\":{i},\"unlockedByDefault\":{(i <= 4 ? "true" : "false")},\"color\":\"#2EC4B6\",\"toneAudioId\":\"{audio}\"}}"));
            return J($"{{\"startingPadCount\":4,\"maxPadCount\":{max},\"missFeedbackAudio\":{{\"static\":\"{audio}\"}},\"pads\":[{pads}]," +
                     "\"powers\":[{\"id\":\"pw-echo\",\"key\":\"power_pattern_echo\",\"name\":\"Pattern Echo\",\"behavior\":\"echo_replay\",\"chargesPerEncounter\":1" + extraPower + "}]," +
                     "\"patternModes\":[\"normal\",\"reverse\"]}");
        }

        private static void AddCommModule(JsonNode root)
        {
            root.Get("settings").Get("modules").Add(J("{\"id\":\"comm_board\",\"typeIds\":[\"puzzle\"],\"winConditions\":[\"sequence\"]}"));
        }

        // ---------------- header ----------------

        [Test]
        public void Real_3_0_Export_Still_Imports_Clean()
        {
            var r = Run(LoadReal());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.AreEqual(0, r.Database.shards.Count);
            Assert.IsFalse(r.Database.commBoard.present);
            Assert.AreEqual("worldStart", r.Database.FindEncounter("enc-gate-drone").continueReset);
        }

        [Test]
        public void Minor_1_Is_Supported_Without_A_Newer_Minor_Warning()
        {
            var root = LoadReal();
            root.Set("schemaMinor", JsonNode.NewNumber(1));
            var r = Run(root);
            Assert.IsFalse(r.Warnings.Any(w => w.Contains("is newer")), string.Join("\n", r.Warnings));
        }

        [Test]
        public void Minor_1_World_With_Map_Needs_Start_Stage_Entry_Scene()
        {
            var root = LoadReal();
            root.Set("schemaMinor", JsonNode.NewNumber(1));
            AssertError(Run(root), "start node's stage has no entrySceneId");
        }

        [Test]
        public void Minor_1_World_Start_Resolves_Through_Map_When_Stage_Has_Entry_Scene()
        {
            var root = LoadReal();
            root.Set("schemaMinor", JsonNode.NewNumber(1));
            var world = root.Get("worlds").Items.First();
            var startNode = world.Get("map").Get("startNodeId").StringValue;
            var stageId = world.Get("map").Get("nodes").Items.First(n => n.Get("id").StringValue == startNode).Get("stageId").StringValue;
            var scene = FirstId(root, "scenes");
            root.Get("stages").Items.First(s => s.Get("id").StringValue == stageId).Set("entrySceneId", JsonNode.NewString(scene));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var w = r.Database.worlds[0];
            Assert.AreEqual(startNode, w.mapStartNodeId);
            Assert.AreEqual(scene, r.Database.FindStage(stageId).entrySceneId);
        }

        [Test]
        public void Minor_1_Map_Without_Start_Node_Fails()
        {
            var root = LoadReal();
            root.Set("schemaMinor", JsonNode.NewNumber(1));
            var map = root.Get("worlds").Items.First().Get("map");
            var copy = JsonNode.NewObject();
            foreach (var k in map.Keys) if (k != "startNodeId") copy.Set(k, map.Get(k));
            root.Get("worlds").Items.First().Set("map", copy);
            AssertError(Run(root), "startNodeId: missing; required when a world has a map");
        }

        // ---------------- shards (Forge Phase A pack) ----------------

        [Test]
        public void Phase_A_Pack_Alone_Fails_Only_Because_It_Is_Not_A_Title_Export()
        {
            var r = Run(LoadPhaseA());
            // The sample game has no player life and no worlds; nothing about its shards may fail.
            Assert.IsFalse(r.Ok);
            Assert.IsTrue(r.Errors.All(e => e.Contains("playerLife") || e.Contains("startWorldId")), string.Join("\n", r.Errors));
        }

        [Test]
        public void Phase_A_Shards_Sets_And_Lock_In_Trigger_Are_Baked()
        {
            var r = Run(RealWithPhaseA());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var db = r.Database;
            Assert.AreEqual(2, db.shards.Count);
            var alpha = db.FindShard("alpha");
            Assert.AreEqual(1, alpha.padIndex);
            Assert.AreEqual("#2EC4B6", alpha.color);
            Assert.AreEqual("shard_alpha", db.FindFlag(alpha.collectedFlagId).key);
            Assert.AreEqual("locked_shard_alpha", db.FindFlag(alpha.lockedFlagId).key);
            var pair = db.FindShardSet("pair");
            Assert.AreEqual(4, pair.sequenceLength);
            CollectionAssert.AreEqual(new[] { 1, 2, 1, 2 }, pair.sequence);
            CollectionAssert.AreEqual(new[] { pair }, db.FindSetsOfShard(alpha.id));
            var trg = db.FindTrigger("on_pair_lock");
            Assert.AreEqual(TriggerKind.OnShardLockIn, trg.kind);
            Assert.AreEqual(pair.id, trg.sourceRef);
            Assert.IsTrue(trg.once);
        }

        [Test]
        public void Shard_In_Two_Sets_Warns_And_Lists_Both_Sets()
        {
            var root = RealWithPhaseA();
            var shard = root.Get("shards").Items.First().Get("id").StringValue;
            root.Get("shardSets").Add(J($"{{\"id\":\"set-dup\",\"key\":\"dup\",\"shardIds\":[\"{shard}\"],\"sequenceLength\":1,\"major\":false}}"));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.IsTrue(r.Warnings.Any(w => w.Contains("reuse is supported")), string.Join("\n", r.Warnings));
            CollectionAssert.AreEqual(new[] { "pair", "dup" }, r.Database.FindSetsOfShard(shard).Select(x => x.key));
        }

        [Test]
        public void Set_Sequence_Must_Match_Length()
        {
            var root = RealWithPhaseA();
            root.Get("shardSets").Items.First().Set("sequenceLength", JsonNode.NewNumber(3));
            AssertError(Run(root), "it must match sequenceLength (3)");
        }

        [Test]
        public void Missing_Set_Sequence_Is_Derived_From_Pad_Indexes_Cycled()
        {
            var root = RealWithPhaseA();
            var set = root.Get("shardSets").Items.First();
            var copy = JsonNode.NewObject();
            foreach (var k in set.Keys) if (k != "sequence") copy.Set(k, set.Get(k));
            copy.Set("sequenceLength", JsonNode.NewNumber(5));
            var arr = JsonNode.NewArray();
            arr.Add(copy);
            root.Set("shardSets", arr);
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            CollectionAssert.AreEqual(new[] { 1, 2, 1, 2, 1 }, r.Database.shardSets[0].sequence);
        }

        [Test]
        public void Grant_Shard_Effect_Parses_And_Must_Point_At_A_Shard()
        {
            var root = RealWithPhaseA();
            var shard = root.Get("shards").Items.First().Get("id").StringValue;
            var gate = Gate(root);
            var onWin = gate.Get("onWin") ?? JsonNode.NewArray();
            onWin.Add(J($"{{\"grantShard\":{{\"shardId\":\"{shard}\"}}}}"));
            gate.Set("onWin", onWin);
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.IsTrue(r.Database.FindEncounter("enc-gate-drone").onWin.Any(e => e.kind == EffectKind.GrantShard && e.targetId == shard));

            var bad = RealWithPhaseA();
            var g2 = Gate(bad);
            var w2 = g2.Get("onWin") ?? JsonNode.NewArray();
            w2.Add(J("{\"grantShard\":{\"shardId\":\"nope\"}}"));
            g2.Set("onWin", w2);
            AssertError(Run(bad), "\"nope\" is not in shards");
        }

        [Test]
        public void Shard_Lock_In_Trigger_Source_Must_Be_A_Shard_Set()
        {
            var root = RealWithPhaseA();
            root.Get("triggers").Items.Last().Set("sourceRef", JsonNode.NewString("not-a-set"));
            AssertError(Run(root), "\"not-a-set\" is not in shardSets");
        }

        [Test]
        public void Unknown_Trigger_Kind_Still_Fails()
        {
            var root = RealWithPhaseA();
            root.Get("triggers").Items.Last().Set("kind", JsonNode.NewString("onShardWobble"));
            AssertError(Run(root), "is not a known trigger kind");
        }

        // ---------------- commBoard and powers (contract shape) ----------------

        [Test]
        public void Comm_Board_Pads_And_Powers_Are_Baked()
        {
            var root = LoadReal();
            root.Get("settings").Set("commBoard", CommBoard(root));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var cb = r.Database.commBoard;
            Assert.IsTrue(cb.present);
            Assert.AreEqual(4, cb.startingPadCount);
            Assert.AreEqual(5, cb.maxPadCount);
            Assert.AreEqual(5, cb.pads.Count);
            Assert.IsFalse(cb.FindPad(5).unlockedByDefault);
            var echo = r.Database.FindPower("power_pattern_echo");
            Assert.AreEqual(1, echo.chargesPerEncounter);
            Assert.AreEqual("echo_replay", echo.behavior);
            Assert.IsNotEmpty(cb.staticMissAudioId);
        }

        [Test]
        public void Charges_Per_Lock_Fails()
        {
            var root = LoadReal();
            root.Get("settings").Set("commBoard", CommBoard(root, extraPower: ",\"chargesPerLock\":1"));
            AssertError(Run(root), "chargesPerLock");
        }

        [Test]
        public void Pads_Must_Cover_One_To_Max()
        {
            var root = LoadReal();
            var cb = CommBoard(root);
            cb.Set("maxPadCount", JsonNode.NewNumber(6));
            root.Get("settings").Set("commBoard", cb);
            AssertError(Run(root), "pad 6 is missing");
        }

        [Test]
        public void Unknown_Pattern_Mode_Fails()
        {
            var root = LoadReal();
            var cb = CommBoard(root);
            var modes = JsonNode.NewArray();
            modes.Add(JsonNode.NewString("normal"));
            modes.Add(JsonNode.NewString("zigzag"));
            cb.Set("patternModes", modes);
            root.Get("settings").Set("commBoard", cb);
            AssertError(Run(root), "pattern mode \"zigzag\" is not implemented");
        }

        [Test]
        public void Add_Pad_And_Power_Effects_Parse()
        {
            var root = LoadReal();
            root.Get("settings").Set("commBoard", CommBoard(root));
            var gate = Gate(root);
            var onWin = gate.Get("onWin") ?? JsonNode.NewArray();
            onWin.Add(J("{\"addPad\":{\"count\":1}}"));
            onWin.Add(J("{\"unlockPower\":{\"powerId\":\"pw-echo\"}}"));
            onWin.Add(J("{\"addPowerCharges\":{\"powerId\":\"pw-echo\",\"count\":1}}"));
            gate.Set("onWin", onWin);
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var kinds = r.Database.FindEncounter("enc-gate-drone").onWin.Select(e => e.kind).ToList();
            CollectionAssert.IsSubsetOf(new[] { EffectKind.AddPad, EffectKind.UnlockPower, EffectKind.AddPowerCharges }, kinds);
        }

        [Test]
        public void Add_Pad_Over_Max_Fails()
        {
            var root = LoadReal();
            root.Get("settings").Set("commBoard", CommBoard(root));
            var gate = Gate(root);
            var onWin = gate.Get("onWin") ?? JsonNode.NewArray();
            onWin.Add(J("{\"addPad\":{\"padIndex\":9}}"));
            gate.Set("onWin", onWin);
            AssertError(Run(root), "must be from 1 to maxPadCount (5)");
        }

        [Test]
        public void Refill_On_Lock_In_Fails()
        {
            var root = LoadReal();
            root.Get("settings").Get("playerLife").Set("refillOnLockIn", JsonNode.NewBool(true));
            AssertError(Run(root), "refillOnLockIn");
        }

        [Test]
        public void Continue_Policy_Is_Read_By_Play_Mode()
        {
            var root = LoadReal();
            root.Get("settings").Get("playerLife").Set("continuePolicy", J("{\"adventure\":\"unlimited\",\"classic\":\"gameOver\"}"));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.AreEqual("unlimited", r.Database.continuePolicyAdventure);
            // Forge still emits a "classic" policy; it is validated but not baked (Adventure-only).

            var bad = LoadReal();
            bad.Get("settings").Get("playerLife").Set("continuePolicy", J("{\"adventure\":\"threeLives\"}"));
            AssertError(Run(bad), "must be \"unlimited\" or \"gameOver\"");
        }

        // ---------------- encounters ----------------

        [Test]
        public void Miss_Damage_Lint_Matches_Forge()
        {
            var root = LoadReal();
            Gate(root).Set("missDamage", JsonNode.NewNumber(15));
            AssertError(Run(root), "not a multiple of 10");

            var warn = LoadReal();
            Gate(warn).Set("missDamage", JsonNode.NewNumber(30));
            var r = Run(warn);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.IsTrue(r.Warnings.Any(w => w.Contains("missDamage 30 is not 10")), string.Join("\n", r.Warnings));
            Assert.AreEqual(30, r.Database.FindEncounter("enc-gate-drone").missDamage);
        }

        [Test]
        public void Difficulty_Miss_Damage_Is_Baked()
        {
            var root = LoadReal();
            root.Get("difficultyProfiles").Items.First(d => d.Get("key").StringValue == "hard").Set("missDamage", JsonNode.NewNumber(20));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var hard = r.Database.FindDifficulty("hard");
            Assert.IsTrue(hard.hasMissDamage);
            Assert.AreEqual(20, hard.missDamage);
        }

        [Test]
        public void Resume_Current_Lock_Fails()
        {
            var root = LoadReal();
            Gate(root).Set("continueReset", JsonNode.NewString("resumeCurrentLock"));
            AssertError(Run(root), "\"resumeCurrentLock\" was dropped");
        }

        [Test]
        public void Gate_Phases_Are_Baked()
        {
            var root = LoadReal();
            root.Get("settings").Set("commBoard", CommBoard(root));
            AddCommModule(root);
            Gate(root).Set("phases", J("[{\"key\":\"open-the-gate\",\"moduleId\":\"memory_pad\"}," +
                                      "{\"key\":\"hack-the-drone\",\"moduleId\":\"comm_board\",\"padSource\":\"unlockedShards\"," +
                                      "\"pattern\":{\"rounds\":2,\"defaultVariation\":\"normal\",\"defaultSequenceSource\":\"authored\"," +
                                      "\"roundsSpec\":[{\"index\":1,\"sequence\":[1,2,3]},{\"index\":2,\"variation\":\"reverse\",\"sequence\":[4,3,2,1]}]}}]"));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var gate = r.Database.FindEncounter("enc-gate-drone");
            Assert.AreEqual(2, gate.phases.Count);
            Assert.AreEqual("comm_board", gate.phases[1].moduleId);
            Assert.AreEqual("unlockedShards", gate.phases[1].padSource);
            Assert.AreEqual(2, gate.phases[1].pattern.rounds);
            CollectionAssert.AreEqual(new[] { 4, 3, 2, 1 }, gate.phases[1].pattern.roundsSpec[1].sequence);
        }

        [Test]
        public void Empty_Phases_Fails()
        {
            var root = LoadReal();
            Gate(root).Set("phases", JsonNode.NewArray());
            AssertError(Run(root), "phases[] must be a non-empty array");
        }

        [Test]
        public void Comm_Board_Phase_Needs_Pad_Source()
        {
            var root = LoadReal();
            AddCommModule(root);
            Gate(root).Set("phases", J("[{\"key\":\"a\",\"moduleId\":\"memory_pad\"},{\"key\":\"b\",\"moduleId\":\"comm_board\",\"pattern\":{\"rounds\":1}}]"));
            AssertError(Run(root), "a comm_board phase needs padSource");
        }

        [Test]
        public void Phase_Module_Must_Resolve()
        {
            var root = LoadReal();
            Gate(root).Set("phases", J("[{\"key\":\"a\",\"moduleId\":\"memory_pad\"},{\"key\":\"b\",\"moduleId\":\"comm_board\",\"padSource\":\"unlockedShards\"}]"));
            AssertError(Run(root), "\"comm_board\" does not resolve to a module");
        }

        [Test]
        public void Lock_In_Chain_On_The_Gate_Fails()
        {
            var root = RealWithPhaseA();
            var setId = root.Get("shardSets").Items.First().Get("id").StringValue;
            var hoverId = root.Get("encounters").Items.First(e => e.Get("key").StringValue == "enc-hover-test").Get("id").StringValue;
            var gate = Gate(root);
            gate.Set("lockInEncounterId", JsonNode.NewString(hoverId));
            gate.Set("lockInSetIds", J($"[\"{setId}\"]"));
            AssertError(Run(root), "lockIn* is hover-only");
        }

        [Test]
        public void Hover_Granted_Shard_Cannot_Also_Be_Granted_By_Effect()
        {
            var root = RealWithPhaseA();
            var set = root.Get("shardSets").Items.First();
            var shard = set.Get("shardIds").Items.First().StringValue;
            var gateId = Gate(root).Get("id").StringValue;
            var hover = root.Get("encounters").Items.First(e => e.Get("key").StringValue == "enc-hover-test");
            hover.Set("lockInEncounterId", JsonNode.NewString(gateId));
            hover.Set("lockInSetIds", J($"[\"{set.Get("id").StringValue}\"]"));
            hover.Get("onWin").Add(J($"{{\"grantShard\":{{\"shardId\":\"{shard}\"}}}}"));
            AssertError(Run(root), "already granted by a hover run");
        }

        [Test]
        public void Hover_Lock_In_Fields_Are_Baked()
        {
            var root = RealWithPhaseA();
            var setId = root.Get("shardSets").Items.First().Get("id").StringValue;
            var gateId = Gate(root).Get("id").StringValue;
            var hover = root.Get("encounters").Items.First(e => e.Get("key").StringValue == "enc-hover-test");
            hover.Set("lockInEncounterId", JsonNode.NewString(gateId));
            hover.Set("lockInSetIds", J($"[\"{setId}\"]"));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var h = r.Database.FindEncounter("enc-hover-test");
            Assert.AreEqual(gateId, h.lockInEncounterId);
            CollectionAssert.AreEqual(new[] { setId }, h.lockInSetIds);
        }

        [Test]
        public void On_Lose_On_An_Adventure_Encounter_Warns()
        {
            var root = LoadReal();
            var flag = root.Get("flags").Items.First(f => f.Get("type").StringValue == "bool").Get("id").StringValue;
            Gate(root).Set("onLose", J($"[{{\"setFlag\":{{\"flagId\":\"{flag}\",\"value\":true}}}}]"));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.IsTrue(r.Warnings.Any(w => w.Contains("continue screen")), string.Join("\n", r.Warnings));
        }

        // ---------------- attack registry ----------------

        [Test]
        public void Real_Attack_Rows_Bake_Round_Range_And_Params()
        {
            var r = Run(LoadReal());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var table = r.Database.attackTables[0];
            var scan = table.rows.First(x => x.id == "scan_jam");
            Assert.AreEqual(2, scan.minRound);
            Assert.AreEqual("by", scan.parameters[0].key);
            var mp = r.Database.FindModule("memory_pad");
            Assert.IsTrue(mp.hasAttackKinds);
            Assert.AreEqual("float", mp.FindKind("extendPattern").parameters[0].type, "number is read as float");
        }

        private static JsonNode WithNewKinds(JsonNode root)
        {
            var mp = root.Get("settings").Get("modules").Items.First(m => m.Get("id").StringValue == "memory_pad");
            mp.Get("attackKinds").Add(J("{\"key\":\"patternSwap\",\"label\":\"Pattern Swap\",\"params\":[{\"key\":\"afterStep\",\"type\":\"int\",\"min\":0,\"required\":true},{\"key\":\"mode\",\"type\":\"enum\",\"options\":[\"swap\",\"randomizeRemaining\"],\"required\":true}]}"));
            mp.Get("attackKinds").Add(J("{\"key\":\"glitchObscure\",\"label\":\"Glitch\",\"params\":[{\"key\":\"durationSec\",\"type\":\"float\",\"min\":0,\"required\":true},{\"key\":\"target\",\"type\":\"enum\",\"options\":[\"pads\",\"screen\"],\"required\":true},{\"key\":\"afterStep\",\"type\":\"int\",\"min\":0,\"required\":true}]}"));
            return root;
        }

        private static JsonNode Rows(JsonNode root) => root.Get("attackTables").Items.First().Get("rows");

        [Test]
        public void Unregistered_Attack_Kind_Fails()
        {
            var root = LoadReal();
            Rows(root).Add(J("{\"id\":\"swap1\",\"label\":\"Swap\",\"telegraph\":\"\",\"kind\":\"patternSwap\",\"weight\":10,\"params\":{\"afterStep\":1,\"mode\":\"swap\"}}"));
            AssertError(Run(root), "attack kind \"patternSwap\" is not registered");
        }

        [Test]
        public void Registered_New_Kinds_Import_With_Their_Params()
        {
            var root = WithNewKinds(LoadReal());
            Rows(root).Add(J("{\"id\":\"swap1\",\"label\":\"Swap\",\"telegraph\":\"\",\"kind\":\"patternSwap\",\"weight\":10,\"minRound\":2,\"maxRound\":3,\"params\":{\"afterStep\":1,\"mode\":\"randomizeRemaining\"}}"));
            Rows(root).Add(J("{\"id\":\"glitch1\",\"label\":\"Glitch\",\"telegraph\":\"\",\"kind\":\"glitchObscure\",\"weight\":10,\"params\":{\"durationSec\":1.5,\"target\":\"pads\",\"afterStep\":0}}"));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var swap = r.Database.attackTables[0].rows.First(x => x.id == "swap1");
            Assert.AreEqual(3, swap.maxRound);
            Assert.AreEqual("randomizeRemaining", swap.parameters.First(p => p.key == "mode").stringValue);
        }

        [Test]
        public void Attack_Enum_Param_Outside_Options_Fails()
        {
            var root = WithNewKinds(LoadReal());
            Rows(root).Add(J("{\"id\":\"glitch1\",\"label\":\"Glitch\",\"telegraph\":\"\",\"kind\":\"glitchObscure\",\"weight\":10,\"params\":{\"durationSec\":1,\"target\":\"everything\",\"afterStep\":0}}"));
            AssertError(Run(root), "must be one of pads, screen");
        }

        [Test]
        public void Attack_Required_Param_Missing_Fails()
        {
            var root = WithNewKinds(LoadReal());
            Rows(root).Add(J("{\"id\":\"swap1\",\"label\":\"Swap\",\"telegraph\":\"\",\"kind\":\"patternSwap\",\"weight\":10,\"params\":{\"afterStep\":1}}"));
            AssertError(Run(root), "missing; patternSwap needs it");
        }

        // ---------------- noise and theme slots ----------------

        [Test]
        public void Noise_Profiles_And_Theme_Slots_Are_Baked()
        {
            var root = LoadReal();
            var audio = FirstId(root, "audioAssets");
            root.Set("noiseProfiles", J($"[{{\"id\":\"np1\",\"key\":\"noise-world-1\",\"name\":\"World 1 comm noise\",\"progressesOn\":\"round\"," +
                                         $"\"stages\":[{{\"index\":2,\"audioId\":\"{audio}\",\"intensity\":0.6,\"loop\":true}},{{\"index\":1,\"audioId\":\"{audio}\",\"intensity\":0.3,\"loop\":true}}]}}]"));
            root.Set("themeSlots", J("[{\"id\":\"ts1\",\"key\":\"wrist_comm_hud\",\"name\":\"Wrist Comm HUD\"}]"));
            root.Get("worlds").Items.First().Set("noiseProfileId", JsonNode.NewString("np1"));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var np = r.Database.FindNoiseProfile("noise-world-1");
            Assert.AreEqual("round", np.progressesOn);
            Assert.AreEqual(1, np.stages[0].index, "stages are sorted by index");
            Assert.AreEqual("np1", r.Database.worlds[0].noiseProfileId);
            Assert.AreEqual("Wrist Comm HUD", r.Database.FindThemeSlot("wrist_comm_hud").name);
        }

        [Test]
        public void Unknown_Noise_Progression_Warns_And_Imports()
        {
            // progressesOn is extensible like pattern modes; the runtime holds the stage for a game mode.
            var root = LoadReal();
            var audio = FirstId(root, "audioAssets");
            root.Set("noiseProfiles", J($"[{{\"id\":\"np1\",\"progressesOn\":\"heartbeat\",\"stages\":[{{\"index\":1,\"audioId\":\"{audio}\"}}]}}]"));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.IsTrue(r.Warnings.Any(w => w.Contains("\"heartbeat\" is not one of round, miss, lock, encounter")), string.Join("\n", r.Warnings));
        }

        [Test]
        public void Noise_Stage_Using_A_Music_Track_Fails()
        {
            var root = LoadReal();
            var music = root.Get("audioAssets").Items.First(a => a.Get("kind")?.StringValue == "music").Get("id").StringValue;
            root.Set("noiseProfiles", J($"[{{\"id\":\"np1\",\"progressesOn\":\"round\",\"stages\":[{{\"index\":1,\"audioId\":\"{music}\"}}]}}]"));
            AssertError(Run(root), "the noise bed is never the music track");
        }

        [Test]
        public void Noise_Stages_Must_Be_Contiguous_From_One()
        {
            var root = LoadReal();
            var audio = FirstId(root, "audioAssets");
            root.Set("noiseProfiles", J($"[{{\"id\":\"np1\",\"progressesOn\":\"miss\",\"stages\":[{{\"index\":1,\"audioId\":\"{audio}\"}},{{\"index\":3,\"audioId\":\"{audio}\"}}]}}]"));
            AssertError(Run(root), "stage index must be unique and contiguous from 1");
        }

        [Test]
        public void Noise_Stage_Intensity_Defaults_To_One_And_Reads_Label()
        {
            var root = LoadReal();
            var audio = FirstId(root, "audioAssets");
            root.Set("noiseProfiles", J($"[{{\"id\":\"np1\",\"progressesOn\":\"encounter\",\"stages\":[{{\"index\":1,\"audioId\":\"{audio}\",\"label\":\"hiss\",\"visualPresetId\":\"vp\"}}]}}]"));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var st = r.Database.FindNoiseProfile("np1").stages[0];
            Assert.AreEqual(1f, st.intensity);
            Assert.AreEqual("hiss", st.label);
            Assert.AreEqual("vp", st.visualPresetId);
        }

        // ---------------- SW4 static miss feedback ----------------

        [Test]
        public void Comm_Board_Encounter_Without_MissFeedback_Warns_And_Stamps_Static()
        {
            var root = LoadReal();
            AddCommModule(root);
            root.Get("settings").Set("commBoard", CommBoard(root));
            var gate = Gate(root);
            gate.Set("moduleId", JsonNode.NewString("comm_board"));
            gate.Set("pattern", J("{\"rounds\":1,\"defaultSequenceSource\":\"randomized\"}"));
            var r = Run(root);
            Assert.IsTrue(r.Warnings.Any(w => w.Contains("missing on a comm_board encounter; stamped \"static\"")), string.Join("\n", r.Warnings));
            if (r.Database != null) Assert.AreEqual("static", r.Database.FindEncounter("enc-gate-drone").missFeedback);
        }

        [Test]
        public void Static_Miss_Cue_Using_A_Music_Track_Fails()
        {
            var root = LoadReal();
            var music = root.Get("audioAssets").Items.First(a => a.Get("kind")?.StringValue == "music").Get("id").StringValue;
            var cb = CommBoard(root);
            cb.Set("missFeedbackAudio", J($"{{\"static\":\"{music}\"}}"));
            root.Get("settings").Set("commBoard", cb);
            AssertError(Run(root), "the static miss cue is never the music track");
        }
    }
}
