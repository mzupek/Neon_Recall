using System.Collections.Generic;
using System.IO;
using System.Linq;
using AdventureLens.Core.Editor.Import;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.Import
{
    /// <summary>
    /// Forge 3.1 contentHash (EXPORT.md "contentHash (v3.1)", exportV3.ts at Forge 66ea5f6): packaged-file lines
    /// plus "block:&lt;name&gt;" canonical-JSON lines. The fixture is Forge's own 3.1 sample (Fixtures/forge-3.1-contenthash,
    /// copied verbatim from IndieForgeAI 1e94514). Expected strings below were produced by Node's JSON.stringify/localeCompare.
    /// </summary>
    public class ForgeContentHash31Tests
    {
        private const string ForgeHash = "sha256:19a56287e56cac496db2e0fbf4d86fca69aeef8a90d8fe0f9fe3d62d5cc1cbab";

        private static string FixtureRoot => Path.Combine(Application.dataPath, "AdventureLens", "Core", "Tests", "Import", "Fixtures", "forge-3.1-contenthash");
        private static string FixtureManifest => Path.Combine(FixtureRoot, "manifest.json");

        private ForgeImportResult _last;

        [TearDown]
        public void TearDown()
        {
            if (_last?.Database != null) Object.DestroyImmediate(_last.Database);
            _last = null;
        }

        private static JsonNode LoadFixture()
        {
            Assume.That(File.Exists(FixtureManifest), "Forge 3.1 sample not found at " + FixtureManifest);
            return JsonParser.Parse(File.ReadAllText(FixtureManifest));
        }

        private ForgeImportResult Import(JsonNode root)
        {
            _last = ForgeV3Importer.Import(root.ToJson(), new ForgeImportOptions { ExportRoot = FixtureRoot, VerifyFiles = true });
            return _last;
        }

        private static List<KeyValuePair<string, string>> FileLines(JsonNode root) =>
            ForgeContentHash.CollectFiles(root).Where(f => f.InContentHash)
                .Select(f => new KeyValuePair<string, string>(f.Rel, ForgeContentHash.Sha256File(Path.Combine(FixtureRoot, f.Rel)))).ToList();

        private static string Hash(string json) =>
            ForgeContentHash.Sha256Hex(System.Text.Encoding.UTF8.GetBytes(ForgeContentHash.CanonicalJson(JsonParser.Parse(json))));

        private static string[] BlockNames(string json) => ForgeContentHash.CollectBlocks(JsonParser.Parse(json)).Select(b => b.Key).ToArray();

        // ---------------- Forge sample ----------------

        [Test]
        public void Forge_3_1_Sample_Hash_Matches_Forge()
        {
            var root = LoadFixture();
            Assert.AreEqual(ForgeHash, root.Get("contentHash").StringValue);
            var blocks = ForgeContentHash.CollectBlocks(root);
            CollectionAssert.AreEquivalent(new[]
            {
                "block:shards", "block:shardSets", "block:settings.commBoard", "block:powers", "block:noiseProfiles",
                "block:themeSlots", "block:playModes", "block:encounterPhases", "block:attackKinds", "block:entryScenes"
            }, blocks.Select(b => b.Key));
            // Per-block digests from Forge's algorithm in Node.
            var byName = blocks.ToDictionary(b => b.Key, b => b.Value);
            Assert.AreEqual("81aa269a87f86dd4b61bae9745cc4bd50b68cc7eabb0d96625f1d0d16c46ed19", byName["block:shards"]);
            Assert.AreEqual("ade4f998b1f00ee58690ab5a040cd311c06a070a8be28d26b7c8365a1db536bc", byName["block:settings.commBoard"]);
            Assert.AreEqual("f652ffbf0ae59f7e63a7dcbd286f1bcf11d08659ba3e4c9049ae5f93bc8e09a7", byName["block:entryScenes"]);

            var lines = FileLines(root);
            Assert.AreEqual(2, lines.Count, "two packaged audio files");
            lines.AddRange(blocks);
            Assert.AreEqual(ForgeHash, ForgeContentHash.Compute(lines));
        }

        [Test]
        public void Forge_3_1_Sample_Imports_With_No_Content_Hash_Warning_Or_Error()
        {
            var r = Import(LoadFixture());
            Assert.AreEqual(ForgeHash, r.ComputedContentHash);
            Assert.IsFalse(r.Errors.Any(e => e.Contains("contentHash") || e.Contains("sha256")), string.Join("\n", r.Errors));
            Assert.IsFalse(r.Warnings.Any(w => w.Contains("contentHash")), string.Join("\n", r.Warnings));
        }

        [Test]
        public void Changing_One_Block_Value_Is_A_Content_Hash_Error()
        {
            var root = LoadFixture();
            root.Get("shards").Items.First().Set("color", JsonNode.NewString("#000000"));
            var r = Import(root);
            Assert.AreNotEqual(ForgeHash, r.ComputedContentHash);
            Assert.IsFalse(r.Ok);
            Assert.IsTrue(r.Errors.Any(e => e.Contains("$.contentHash") && e.Contains("JSON blocks")), string.Join("\n", r.Errors));
        }

        [Test]
        public void Changing_A_Phase_Or_Entry_Scene_Changes_The_Hash()
        {
            var a = LoadFixture();
            a.Get("encounters").Items.First(e => e.Get("phases") != null).Get("phases").Items.First().Set("id", JsonNode.NewString("renamed"));
            var b = LoadFixture();
            b.Get("stages").Items.First(s => s.Get("entrySceneId") != null).Set("entrySceneId", JsonNode.NewString("other-scene"));
            var original = ForgeContentHash.CollectBlocks(LoadFixture()).ToDictionary(x => x.Key, x => x.Value);
            Assert.AreNotEqual(original["block:encounterPhases"], ForgeContentHash.CollectBlocks(a).First(x => x.Key == "block:encounterPhases").Value);
            Assert.AreNotEqual(original["block:entryScenes"], ForgeContentHash.CollectBlocks(b).First(x => x.Key == "block:entryScenes").Value);
        }

        [Test]
        public void Schema_Minor_0_Keeps_The_Files_Only_Hash()
        {
            var root = LoadFixture();
            root.Set("schemaMinor", JsonNode.NewNumber(0));
            var r = Import(root);
            Assert.AreEqual(ForgeContentHash.Compute(FileLines(root)), r.ComputedContentHash, "minor 0: packaged files only");
            Assert.IsTrue(r.Errors.Any(e => e.Contains("$.contentHash") && e.Contains("does not match the files on disk")), string.Join("\n", r.Errors));
        }

        // ---------------- canonical JSON ----------------

        [Test]
        public void Canonical_Json_Sorts_Keys_Like_Js_And_Keeps_Nulls_And_Escapes()
        {
            const string input = "{\"b\":1,\"a\":\"\u00e9\\u0001\\n\\\"\\\\\\t/\u2028x\",\"B\":null,\"_x\":2,\"a-b\":3,\"a_b\":4,\"A\":5,\"10\":6,\"9\":7," +
                                 "\"nested\":{\"z\":[3,{\"y\":1,\"X\":0.5}],\"e\":[]}}";
            const string expected = "{\"9\":7,\"10\":6,\"_x\":2,\"a\":\"\u00e9\\u0001\\n\\\"\\\\\\t/\u2028x\",\"A\":5,\"a_b\":4,\"a-b\":3,\"b\":1,\"B\":null," +
                                    "\"nested\":{\"e\":[],\"z\":[3,{\"X\":0.5,\"y\":1}]}}";
            Assert.AreEqual(expected, ForgeContentHash.CanonicalJson(JsonParser.Parse(input)));
        }

        [Test]
        public void Canonical_Json_Sorts_CamelCase_Keys_By_LocaleCompare_Not_Ordinal()
        {
            Assert.AreEqual("{\"lockedFlagId\":1,\"lockInSceneId\":2,\"shardId\":3,\"shardIds\":4}",
                ForgeContentHash.CanonicalJson(JsonParser.Parse("{\"shardIds\":4,\"lockInSceneId\":2,\"shardId\":3,\"lockedFlagId\":1}")));
        }

        [Test]
        public void Canonical_Json_Ignores_Whitespace_And_Key_Order()
        {
            Assert.AreEqual(Hash("{\"a\":[1,2],\"b\":{\"c\":null}}"), Hash("{ \"b\" : { \"c\" : null },\n  \"a\" : [ 1, 2 ] }"));
            Assert.AreNotEqual(Hash("{\"a\":[1,2]}"), Hash("{\"a\":[2,1]}"), "array order is kept");
        }

        [TestCase("1", "1")]
        [TestCase("1.0", "1")]
        [TestCase("0.5", "0.5")]
        [TestCase("-0", "0")]
        [TestCase("100", "100")]
        [TestCase("1e21", "1e+21")]
        [TestCase("1e20", "100000000000000000000")]
        [TestCase("123456789012345678901", "123456789012345680000")]
        [TestCase("1e-7", "1e-7")]
        [TestCase("1.5e-7", "1.5e-7")]
        [TestCase("0.000001", "0.000001")]
        [TestCase("0.30000000000000004", "0.30000000000000004")]
        [TestCase("-2.5", "-2.5")]
        [TestCase("1.5e300", "1.5e+300")]
        [TestCase("5e-324", "5e-324")]
        [TestCase("4.35", "4.35")]
        [TestCase("0.3333333333333333", "0.3333333333333333")]
        [TestCase("9007199254740994", "9007199254740994")]
        public void Numbers_Use_Js_Formatting(string json, string expected)
        {
            Assert.AreEqual("[" + expected + "]", ForgeContentHash.CanonicalJson(JsonParser.Parse("[" + json + "]")));
        }

        // ---------------- block presence ----------------

        [Test]
        public void Empty_Array_Or_Object_Still_Emits_A_Line()
        {
            CollectionAssert.AreEquivalent(new[] { "block:shards", "block:themeSlots", "block:settings.commBoard", "block:playModes" },
                BlockNames("{\"shards\":[],\"themeSlots\":[],\"settings\":{\"commBoard\":{},\"playModes\":[]}}"));
            Assert.AreEqual(Hash("[]"), ForgeContentHash.CollectBlocks(JsonParser.Parse("{\"shards\":[]}")).Single().Value);
        }

        [Test]
        public void Absent_Or_Null_Blocks_Are_Omitted()
        {
            CollectionAssert.IsEmpty(BlockNames("{}"));
            CollectionAssert.IsEmpty(BlockNames("{\"shards\":null,\"settings\":{\"commBoard\":null,\"modules\":[{\"id\":\"m\"}]}," +
                                                "\"encounters\":[{\"id\":\"e\"}],\"worlds\":[{\"id\":\"w\",\"entrySceneId\":\"\"}],\"stages\":[{\"id\":\"s\"}]}"));
            CollectionAssert.AreEqual(new[] { "block:settings.commBoard" }, BlockNames("{\"settings\":{\"commBoard\":{\"startingPadCount\":4}}}"), "no powers line without powers");
        }

        [Test]
        public void Adding_Storyboard_Callouts_Does_Not_Change_Content_Hash()
        {
            var root = LoadFixture();
            var beforeLines = FileLines(root);
            beforeLines.AddRange(ForgeContentHash.CollectBlocks(root));
            Assert.AreEqual(ForgeHash, ForgeContentHash.Compute(beforeLines));
            var blockNames = BlockNames(root.ToJson());
            CollectionAssert.DoesNotContain(blockNames, "block:storyboards");
            CollectionAssert.DoesNotContain(blockNames, "block:callouts");

            var anchor = JsonNode.NewObject();
            anchor.Set("x", JsonNode.NewNumber(0.5));
            anchor.Set("y", JsonNode.NewNumber(0.2));
            var callout = JsonNode.NewObject();
            callout.Set("id", JsonNode.NewString("c1"));
            callout.Set("kind", JsonNode.NewString("bubble"));
            callout.Set("text", JsonNode.NewString("Callout one"));
            callout.Set("order", JsonNode.NewNumber(0));
            callout.Set("anchor", anchor);
            var callouts = JsonNode.NewArray();
            callouts.Add(callout);
            var shot = JsonNode.NewObject();
            shot.Set("id", JsonNode.NewString("shot-fixture"));
            shot.Set("name", JsonNode.NewString("Screen 1"));
            shot.Set("callouts", callouts);
            var shots = JsonNode.NewArray();
            shots.Add(shot);
            var board = JsonNode.NewObject();
            board.Set("id", JsonNode.NewString("sb-fixture"));
            board.Set("shots", shots);
            var storyboards = JsonNode.NewArray();
            storyboards.Add(board);
            root.Set("storyboards", storyboards);

            var afterLines = FileLines(root);
            afterLines.AddRange(ForgeContentHash.CollectBlocks(root));
            Assert.AreEqual(ForgeHash, ForgeContentHash.Compute(afterLines), "callouts are not a contentHash block");
            CollectionAssert.AreEquivalent(blockNames, BlockNames(root.ToJson()));
        }

        [Test]
        public void Map_Blocks_Take_Only_Items_With_The_Field()
        {
            var phases = ForgeContentHash.CollectBlocks(JsonParser.Parse(
                "{\"encounters\":[{\"id\":\"e2\",\"phases\":[{\"id\":\"p\"}]},{\"id\":\"e1\"},{\"id\":\"e0\",\"phases\":null}]}")).Single();
            Assert.AreEqual("block:encounterPhases", phases.Key);
            Assert.AreEqual(Hash("{\"e0\":null,\"e2\":[{\"id\":\"p\"}]}"), phases.Value, "phases: null is present (not undefined) in JS");

            var scenes = ForgeContentHash.CollectBlocks(JsonParser.Parse(
                "{\"worlds\":[{\"id\":\"w1\"}],\"stages\":[{\"id\":\"s1\",\"entrySceneId\":\"sc\"}]}")).Single();
            Assert.AreEqual("block:entryScenes", scenes.Key);
            Assert.AreEqual(Hash("{\"worlds\":{},\"stages\":{\"s1\":\"sc\"}}"), scenes.Value);
        }
    }
}
