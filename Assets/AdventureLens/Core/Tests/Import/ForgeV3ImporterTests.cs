using System.IO;
using System.Linq;
using AdventureLens.Core.Content;
using AdventureLens.Core.Editor.Import;
using AdventureLens.Core.Life;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.Import
{
    /// <summary>
    /// Runs the importer against the real Forge export in Assets/IndieForge/game-neon-recall (read only).
    /// Failure cases change an in-memory copy of that real manifest; nothing is written to the export folder.
    /// </summary>
    public class ForgeV3ImporterTests
    {
        private static string ExportRoot => Path.Combine(Application.dataPath, "IndieForge", "game-neon-recall");
        private static string ManifestPath => Path.Combine(ExportRoot, "manifest.json");

        private ForgeImportResult _last;

        [TearDown]
        public void TearDown()
        {
            if (_last?.Database != null)
            {
                Object.DestroyImmediate(_last.Database);
            }

            _last = null;
        }

        private static JsonNode LoadReal()
        {
            Assume.That(File.Exists(ManifestPath), "real Forge export not found at " + ManifestPath);
            return JsonParser.Parse(File.ReadAllText(ManifestPath));
        }

        private ForgeImportResult Run(JsonNode root, bool verifyFiles = false)
        {
            _last = ForgeV3Importer.Import(root.ToJson(), new ForgeImportOptions
            {
                ExportRoot = ExportRoot,
                VerifyFiles = verifyFiles,
                SourceLabel = "test copy of the real manifest"
            });
            return _last;
        }

        private static JsonNode FindBy(JsonNode array, string field, string value) =>
            array.Items.First(i => i.Get(field) != null && i.Get(field).StringValue == value);

        private static JsonNode Effect(string json) => JsonParser.Parse(json);

        private static void AssertError(ForgeImportResult r, string fragment)
        {
            Assert.IsFalse(r.Ok, "expected the import to fail");
            Assert.IsNull(r.Database, "a failed import must not hand out data");
            Assert.IsTrue(r.Errors.Any(e => e.Contains(fragment)),
                $"expected an error containing \"{fragment}\". Errors:\n{string.Join("\n", r.Errors)}");
        }

        // ---------- the real export ----------

        [Test]
        public void Real_Export_Imports_With_No_Errors_And_Files_Verified()
        {
            var r = Run(LoadReal(), verifyFiles: true);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.Greater(r.FilesChecked, 100);
            Assert.AreEqual(r.Database.header.contentHash, r.ComputedContentHash);
        }

        [Test]
        public void Real_Export_Header_Is_V3()
        {
            var r = Run(LoadReal());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var h = r.Database.header;
            Assert.AreEqual(3, h.schemaVersion);
            Assert.AreEqual(1, h.schemaMinor, "the live export is 3.1 since the bake");
            Assert.AreEqual("game-neon-recall", h.gameId);
            Assert.IsNotNull(r.Database.FindWorld(h.startWorldId));
            StringAssert.StartsWith("sha256:", h.contentHash);
        }

        [Test]
        public void Real_Export_PlayerLife_Maps_Onto_Core_Config()
        {
            var r = Run(LoadReal());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var c = r.Database.playerLife;
            Assert.AreEqual(20, c.pointsPerHeart);
            Assert.AreEqual(5, c.startHearts);
            Assert.AreEqual(10, c.maxHearts);
            Assert.IsTrue(c.halfHearts);
            Assert.IsTrue(c.refillOnEncounterStart);
            Assert.IsTrue(r.Database.newContainerArrivesFull);
            Assert.AreEqual("savedCountPerType", r.Database.revealTokensHeld);

            var life = new PlayerLife(c);
            Assert.AreEqual(5, life.Hearts);
            Assert.AreEqual(100, life.Points);
        }

        [Test]
        public void Real_Export_Gate_Drone_Content_Is_Baked()
        {
            var r = Run(LoadReal());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var db = r.Database;
            var gate = db.FindEncounter("enc-gate-drone");
            Assert.IsNotNull(gate);
            Assert.AreEqual("memory_pad", gate.moduleId);
            Assert.AreEqual("battle", gate.typeId);

            var tuning = db.FindTuningProfile(gate.tuningProfileId);
            Assert.IsNotNull(tuning);
            Assert.IsTrue(tuning.TryGetNumber("missDamage", out var miss));
            Assert.AreEqual(10, miss);

            var win = db.FindTrigger("trg-gate-drone-win-fragment");
            Assert.IsNotNull(win);
            Assert.AreEqual(TriggerKind.OnEncounterWin, win.kind);
            Assert.AreEqual(gate.id, win.sourceRef);
            CollectionAssert.AreEqual(
                new[] { EffectKind.GrantRevealToken, EffectKind.AddHeartContainer },
                win.effects.Select(e => e.kind).ToArray());
            Assert.AreEqual(1, win.effects[1].amount);
            Assert.IsNotNull(db.FindRevealToken(win.effects[0].targetId));
        }

        [Test]
        public void Real_Export_Mentor_Is_At_The_Yard()
        {
            var r = Run(LoadReal());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var talk = r.Database.FindTrigger("tr-mentor-talk");
            Assert.IsNotNull(talk);
            Assert.AreEqual(TriggerKind.OnHotspot, talk.kind);
            var yard = r.Database.regions.First(g => g.hotspots.Any(h => h.id == talk.sourceRef));
            Assert.AreEqual("Yard", yard.name);
        }

        [Test]
        public void Content_Hash_Matches_Forge_Algorithm()
        {
            var root = LoadReal();
            var entries = ForgeContentHash.CollectFiles(root)
                .Where(f => f.InContentHash)
                .Select(f => new System.Collections.Generic.KeyValuePair<string, string>(
                    f.Rel, ForgeContentHash.Sha256File(Path.Combine(ExportRoot, f.Rel)))).ToList();
            if (root.Get("schemaMinor").NumberValue >= 1) entries.AddRange(ForgeContentHash.CollectBlocks(root));
            Assert.AreEqual(root.Get("contentHash").StringValue, ForgeContentHash.Compute(entries));
        }

        [Test]
        public void Locale_Compare_Puts_Underscore_Before_Dash_Before_Dot_Before_Slash_Before_Digits()
        {
            var list = new System.Collections.Generic.List<string> { "a1", "a/", "a.", "a-", "a_", "B", "a" };
            list.Sort(ForgeContentHash.LocaleCompare);
            CollectionAssert.AreEqual(new[] { "a", "a_", "a-", "a.", "a/", "a1", "B" }, list);
        }

        // ---------- header ----------

        [Test]
        public void Unknown_Major_Version_Fails()
        {
            var root = LoadReal();
            root.Set("schemaVersion", JsonNode.NewNumber(4));
            AssertError(Run(root), "schemaVersion 4 is not supported");
        }

        [Test]
        public void Old_V2_Major_Fails()
        {
            var root = LoadReal();
            root.Set("schemaVersion", JsonNode.NewNumber(2));
            AssertError(Run(root), "schemaVersion 2 is not supported");
        }

        [Test]
        public void Newer_Minor_Warns_But_Imports()
        {
            var root = LoadReal();
            // SW1: the importer reads 3.1, so a newer minor is 2. 3.1 rules then apply: give the map's
            // start stage an entry scene (the world start) so only the version warning remains.
            root.Set("schemaMinor", JsonNode.NewNumber(2));
            var world = root.Get("worlds").Items.First();
            var startNode = world.Get("map").Get("startNodeId").StringValue;
            var stageId = world.Get("map").Get("nodes").Items.First(n => n.Get("id").StringValue == startNode).Get("stageId").StringValue;
            root.Get("stages").Items.First(s => s.Get("id").StringValue == stageId)
                .Set("entrySceneId", JsonNode.NewString(root.Get("scenes").Items.First().Get("id").StringValue));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.IsTrue(r.Warnings.Any(w => w.Contains("schemaMinor 2 is newer")));
        }

        [Test]
        public void Missing_Schema_Minor_Fails()
        {
            var root = LoadReal();
            root.Remove("schemaMinor");
            AssertError(Run(root), "$.schemaMinor");
        }

        [Test]
        public void Tampered_Content_Hash_Fails_File_Check()
        {
            var root = LoadReal();
            root.Set("contentHash", JsonNode.NewString("sha256:" + new string('0', 64)));
            AssertError(Run(root, verifyFiles: true), "does not match the files on disk");
        }

        [Test]
        public void Forge_Validation_Stamp_Not_Ok_Fails()
        {
            var root = LoadReal();
            root.Get("validation").Set("ok", JsonNode.NewBool(false));
            AssertError(Run(root), "Forge's own validation failed");
        }

        [Test]
        public void Missing_Start_World_Fails()
        {
            var root = LoadReal();
            root.Get("game").Set("startWorldId", JsonNode.NewString("no-such-world"));
            AssertError(Run(root), "\"no-such-world\" is not in worlds");
        }

        [Test]
        public void Malformed_Json_Fails_With_Line_Number()
        {
            _last = ForgeV3Importer.Import("{\"schemaVersion\": 3,", null);
            AssertError(_last, "JSON parse error at line 1");
        }

        // ---------- player life ----------

        [Test]
        public void Missing_PlayerLife_Fails()
        {
            var root = LoadReal();
            root.Get("settings").Remove("playerLife");
            AssertError(Run(root), "playerLife: missing");
        }

        [Test]
        public void Missing_MaxHearts_Fails_Because_Core_Needs_A_Cap()
        {
            var root = LoadReal();
            root.Get("settings").Get("playerLife").Remove("maxHearts");
            AssertError(Run(root), "Core needs a heart cap");
        }

        [Test]
        public void Unknown_HeartsDisplay_Fails()
        {
            var root = LoadReal();
            root.Get("settings").Get("playerLife").Set("heartsDisplay", JsonNode.NewString("quarter"));
            AssertError(Run(root), "\"quarter\" is not \"half\" or \"whole\"");
        }

        [Test]
        public void Whole_Hearts_Maps_To_HalfHearts_False()
        {
            var root = LoadReal();
            root.Get("settings").Get("playerLife").Set("heartsDisplay", JsonNode.NewString("whole"));
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.IsFalse(r.Database.playerLife.halfHearts);
        }

        [Test]
        public void Start_Above_Max_Fails_Core_Validation()
        {
            var root = LoadReal();
            root.Get("settings").Get("playerLife").Set("startingHearts", JsonNode.NewNumber(11));
            var r = Run(root);
            Assert.IsFalse(r.Ok);
            Assert.IsTrue(r.Errors.Any(e => e.StartsWith("$.settings.playerLife:")), string.Join("\n", r.Errors));
        }

        [Test]
        public void Old_Plan_Field_Names_Are_Not_Accepted()
        {
            var root = LoadReal();
            var pl = root.Get("settings").Get("playerLife");
            var start = pl.Get("startingHearts");
            pl.Remove("startingHearts");
            pl.Set("startHearts", start);
            var r = Run(root);
            AssertError(r, "startingHearts: missing");
            Assert.IsTrue(r.Warnings.Any(w => w.Contains("startHearts: unknown playerLife field")));
        }

        // ---------- reveal tokens ----------

        [Test]
        public void Unsupported_Reveal_Token_Holding_Fails()
        {
            var root = LoadReal();
            root.Get("revealTokenRules").Set("held", JsonNode.NewString("inventoryItem"));
            AssertError(Run(root), "\"inventoryItem\" is not supported");
        }

        // ---------- effects ----------

        private static JsonNode WinFragmentEffects(JsonNode root) =>
            FindBy(root.Get("triggers"), "key", "trg-gate-drone-win-fragment").Get("effects");

        [Test]
        public void Legacy_Do_Effect_Shape_Fails()
        {
            var root = LoadReal();
            WinFragmentEffects(root).Add(Effect("{\"do\":\"addHeartContainer\",\"count\":1}"));
            AssertError(Run(root), "old {\"do\":...}");
        }

        [Test]
        public void Legacy_Type_Effect_Shape_Fails()
        {
            var root = LoadReal();
            WinFragmentEffects(root).Add(Effect("{\"type\":\"setFlag\",\"flagId\":\"x\",\"value\":true}"));
            AssertError(Run(root), "effect has no known key");
        }

        [Test]
        public void Unknown_Effect_Key_Fails()
        {
            var root = LoadReal();
            WinFragmentEffects(root).Add(Effect("{\"giveCoins\":{\"count\":5}}"));
            AssertError(Run(root), "effect has no known key (found giveCoins)");
        }

        [Test]
        public void Two_Keys_In_One_Effect_Fails()
        {
            var root = LoadReal();
            WinFragmentEffects(root).Add(Effect("{\"refillLife\":true,\"note\":\"x\"}"));
            AssertError(Run(root), "more than one key");
        }

        [Test]
        public void Heart_Container_Count_Below_One_Fails()
        {
            var root = LoadReal();
            WinFragmentEffects(root).Add(Effect("{\"addHeartContainer\":{\"count\":0}}"));
            AssertError(Run(root), "must be 1 or more");
        }

        [Test]
        public void Effect_Pointing_At_Missing_Flag_Fails()
        {
            var root = LoadReal();
            WinFragmentEffects(root).Add(Effect("{\"setFlag\":{\"flagId\":\"no-such-flag\",\"value\":true}}"));
            AssertError(Run(root), "\"no-such-flag\" is not in flags");
        }

        [Test]
        public void Refill_Life_On_Lose_Fails()
        {
            var root = LoadReal();
            var gate = FindBy(root.Get("encounters"), "key", "enc-gate-drone");
            var lose = JsonNode.NewArray();
            lose.Add(Effect("{\"refillLife\":true}"));
            gate.Set("onLose", lose);
            AssertError(Run(root), "refillLife is not allowed when an encounter is lost");
        }

        [Test]
        public void Takeover_Effect_Not_Last_Warns()
        {
            var root = LoadReal();
            var effects = WinFragmentEffects(root);
            var rebuilt = JsonNode.NewArray();
            rebuilt.Add(Effect("{\"returnToWorldMap\":true}"));
            foreach (var e in effects.Items)
            {
                rebuilt.Add(e);
            }

            FindBy(root.Get("triggers"), "key", "trg-gate-drone-win-fragment").Set("effects", rebuilt);
            var r = Run(root);
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.IsTrue(r.Warnings.Any(w => w.Contains("screen-takeover")));
        }

        // ---------- triggers and conditions ----------

        [Test]
        public void Old_On_Field_Instead_Of_Kind_Fails()
        {
            var root = LoadReal();
            var t = FindBy(root.Get("triggers"), "key", "tr-mentor-talk");
            var kind = t.Get("kind");
            t.Remove("kind");
            t.Set("on", kind);
            AssertError(Run(root), "Forge v3 uses \"kind\"");
        }

        [Test]
        public void Trigger_Source_Must_Exist()
        {
            var root = LoadReal();
            FindBy(root.Get("triggers"), "key", "tr-mentor-talk").Set("sourceRef", JsonNode.NewString("hs-nowhere"));
            AssertError(Run(root), "hotspot \"hs-nowhere\" does not exist");
        }

        [Test]
        public void Condition_Neq_Fails_Because_Forge_Uses_Ne()
        {
            var root = LoadReal();
            var t = FindBy(root.Get("triggers"), "key", "tr-hover-test");
            var flagId = FindBy(root.Get("flags"), "key", "has_hoverboard").Get("id").StringValue;
            t.Set("condition", JsonParser.Parse("{\"flag\":{\"flagId\":\"" + flagId + "\",\"op\":\"neq\",\"value\":true}}"));
            AssertError(Run(root), "(Forge uses \"ne\")");
        }

        [Test]
        public void Unknown_Condition_Fails()
        {
            var root = LoadReal();
            FindBy(root.Get("triggers"), "key", "tr-hover-test").Set("condition", JsonParser.Parse("{\"hasItem\":{\"itemId\":\"x\"}}"));
            AssertError(Run(root), "\"hasItem\" is not a known condition");
        }

        // ---------- damage ----------

        [Test]
        public void Tuning_Damage_Not_Multiple_Of_10_Fails()
        {
            var root = LoadReal();
            var gate = FindBy(root.Get("tuningProfiles"), "name", "Gate Drone Encounter");
            gate.Get("params").Set("missDamage", JsonNode.NewNumber(15));
            AssertError(Run(root), "damage 15 is not a multiple of 10");
        }

        [Test]
        public void Attack_Row_Damage_Not_Multiple_Of_10_Fails()
        {
            var root = LoadReal();
            var row = root.Get("attackTables")[0].Get("rows")[0];
            row.Set("damage", JsonNode.NewNumber(25));
            AssertError(Run(root), "damage 25 is not a multiple of 10");
        }

        [Test]
        public void Fractional_Damage_Fails()
        {
            var root = LoadReal();
            FindBy(root.Get("tuningProfiles"), "name", "Hero Stats").Get("params").Set("damagePerHit", JsonNode.NewNumber(10.5));
            AssertError(Run(root), "damage must be a whole number");
        }

        // ---------- keep the last good data ----------

        [Test]
        public void Failed_Import_Leaves_Last_Good_Database_Untouched()
        {
            var good = Run(LoadReal());
            Assert.IsTrue(good.Ok, string.Join("\n", good.Errors));
            var target = ScriptableObject.CreateInstance<ContentDatabase>();
            try
            {
                Assert.IsTrue(ForgeImportService.ApplyIfValid(good, target));
                var goodHash = target.header.contentHash;
                Assert.AreEqual(3, target.encounters.Count);

                var broken = LoadReal();
                broken.Get("settings").Get("playerLife").Remove("maxHearts");
                var bad = ForgeV3Importer.Import(broken.ToJson(), new ForgeImportOptions { ExportRoot = ExportRoot, VerifyFiles = false });
                Assert.IsFalse(bad.Ok);
                Assert.IsFalse(ForgeImportService.ApplyIfValid(bad, target));
                Assert.AreEqual(goodHash, target.header.contentHash);
                Assert.AreEqual(3, target.encounters.Count);
                Assert.AreEqual(10, target.playerLife.maxHearts);
            }
            finally
            {
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void Report_Lists_Errors_And_Says_Data_Was_Kept()
        {
            var root = LoadReal();
            root.Set("schemaVersion", JsonNode.NewNumber(4));
            var r = Run(root);
            var report = ForgeImportService.BuildReport(r, "manifest.json", "Assets/X.asset", false);
            StringAssert.Contains("Result: FAILED", report);
            StringAssert.Contains("last good data kept", report);
            StringAssert.Contains("schemaVersion 4", report);
        }

        // ---------- audio and difficulty (Step 3) ----------

        [Test]
        public void Real_Export_Bakes_All_Keypad_Tones_And_Press()
        {
            var r = Run(LoadReal());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            for (var n = 1; n <= 9; n++)
            {
                var tone = r.Database.FindAudioByNameContains($"Keypad Tone 0{n}");
                Assert.IsNotNull(tone, $"Tone 0{n}");
                Assert.AreEqual("sfx", tone.kind);
                StringAssert.StartsWith("library/audio/", tone.file);
            }

            Assert.IsNotNull(r.Database.FindAudioByNameContains("Keypad Press"));
        }

        [Test]
        public void Real_Export_Bakes_Difficulty_Profiles()
        {
            var r = Run(LoadReal());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.AreEqual(1.5, r.Database.FindDifficulty("story").heroHpMultiplier);
            Assert.AreEqual(1.0, r.Database.FindDifficulty("normal").heroHpMultiplier);
            Assert.AreEqual(0.7, r.Database.FindDifficulty("hard").heroHpMultiplier, 1e-9);
        }

        [Test]
        public void Zero_Hero_Hp_Multiplier_Fails()
        {
            var root = LoadReal();
            FindBy(root.Get("difficultyProfiles"), "key", "story").Set("heroHpMultiplier", JsonNode.NewNumber(0));
            AssertError(Run(root), "must be a number above 0");
        }
    }
}
