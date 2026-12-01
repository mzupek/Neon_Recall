using System.IO;
using System.Linq;
using AdventureLens.Core.Editor.Import;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.MemoryPad;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.Import
{
    /// <summary>Step 4 definition bake: encounter module params from the real Forge export, checked by memory_pad.</summary>
    public class ForgeV3ModuleBakeTests
    {
        private static string ExportRoot => Path.Combine(Application.dataPath, "IndieForge", "game-neon-recall");
        private static string ManifestPath => Path.Combine(ExportRoot, "manifest.json");

        private ForgeImportResult _last;

        [TearDown]
        public void TearDown()
        {
            if (_last?.Database != null) Object.DestroyImmediate(_last.Database);
            _last = null;
        }

        private static JsonNode LoadReal()
        {
            Assume.That(File.Exists(ManifestPath), "real Forge export not found at " + ManifestPath);
            return JsonParser.Parse(File.ReadAllText(ManifestPath));
        }

        private ForgeImportResult Run(JsonNode root)
        {
            _last = ForgeV3Importer.Import(root.ToJson(), new ForgeImportOptions { ExportRoot = ExportRoot, VerifyFiles = false });
            return _last;
        }

        private static JsonNode GateTuning(JsonNode root) =>
            root.Get("tuningProfiles").Items.First(t => t.Get("name") != null && t.Get("name").StringValue == "Gate Drone Encounter").Get("params");

        [Test]
        public void Real_Export_Bakes_Gate_Drone_Rules_Onto_The_Encounter()
        {
            var r = Run(LoadReal());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.IsFalse(r.Warnings.Any(w => w.Contains("memory_pad")), string.Join("\n", r.Warnings));
            var gate = r.Database.FindEncounter("enc-gate-drone");
            Assert.IsNotNull(gate);
            Assert.IsTrue(gate.moduleParamsBaked);
            var check = new ValidationList();
            var s = MemoryPadSettings.FromParams(new ModuleParams(gate.moduleParams), check);
            Assert.IsTrue(check.Ok, string.Join("\n", check.Errors));
            Assert.AreEqual(3, s.lockCount);
            CollectionAssert.AreEqual(new[] { 3, 4, 5 }, s.patternLengths);
            CollectionAssert.AreEqual(new[] { 1, 5, 7 }, s.startPattern);
            Assert.AreEqual(10, s.missDamage);
            Assert.IsTrue(s.missResetsCurrentLock);
            Assert.IsTrue(s.openedLocksPersist);
        }

        [Test]
        public void Encounter_Whose_Module_Has_No_Unity_Runtime_Is_Baked_Unchecked()
        {
            var r = Run(LoadReal());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var hover = r.Database.FindEncounter("enc-hover-test");
            Assert.IsNotNull(hover);
            Assert.IsFalse(hover.moduleParamsBaked);
        }

        [Test]
        public void Missing_Pattern_Length_Fails_At_Import()
        {
            var root = LoadReal();
            GateTuning(root).Remove("patternLengthLock2");
            var r = Run(root);
            Assert.IsFalse(r.Ok);
            Assert.IsNull(r.Database, "a failed import keeps the last good data");
            Assert.IsTrue(r.Errors.Any(e => e.Contains("patternLengthLock2") && e.Contains("Gate Drone Encounter")), string.Join("\n", r.Errors));
        }

        [Test]
        public void Bad_Start_Pattern_Fails_At_Import()
        {
            var root = LoadReal();
            GateTuning(root).Set("startPattern", JsonNode.NewString("1-five-7"));
            var r = Run(root);
            Assert.IsFalse(r.Ok);
            Assert.IsTrue(r.Errors.Any(e => e.Contains("startPattern")), string.Join("\n", r.Errors));
        }

        [Test]
        public void Zero_Locks_Fails_At_Import()
        {
            var root = LoadReal();
            GateTuning(root).Set("locks", JsonNode.NewNumber(0));
            var r = Run(root);
            Assert.IsFalse(r.Ok);
            Assert.IsTrue(r.Errors.Any(e => e.Contains(".locks")), string.Join("\n", r.Errors));
        }
    }
}
