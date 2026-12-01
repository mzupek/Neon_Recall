using AdventureLens.Core.Content;
using AdventureLens.Core.Flow;
using NeonRecall.IndieForge;
using NeonRecall.Shell.Framework;
using NUnit.Framework;
using UnityEngine;

namespace NeonRecall.Title.Tests
{
    /// <summary>Step 4: Gate Drone rules from the baked content, the manifest art list, and the continue rules (read only).</summary>
    public class NeonRecallStep4Tests
    {
        private static ContentDatabase Db
        {
            get
            {
                NeonRecallContent.ResetCache();
                var db = NeonRecallContent.Database;
                Assert.IsNotNull(db, "baked NeonRecallContent.asset not reachable through Resources/NeonRecallContentLink");
                return db;
            }
        }

        [TearDown]
        public void TearDown()
        {
            NeonRecallContent.SetOverrideForTests(null);
            AdventureSessionService.ResetForTests();
        }

        [Test]
        public void Baked_Gate_Rules_Match_The_Old_Definition_Json()
        {
            var baked = EncounterConfig.FromContent(Db, NeonRecallContent.GateDroneEncounterKey, out var problem);
            Assert.IsNotNull(baked, problem);
            var old = GameDefinitionLoader.LoadOrThrow().MemoryConfig;
            Assert.AreEqual(old.lockCount, baked.Memory.lockCount);
            CollectionAssert.AreEqual(old.patternLengths, baked.Memory.patternLengths);
            CollectionAssert.AreEqual(old.startPattern, baked.Memory.startPattern);
            Assert.AreEqual(old.missDamage, baked.Memory.missDamage);
            Assert.AreEqual(old.missResetsCurrentLock, baked.Memory.missResetsCurrentLock);
            Assert.AreEqual(old.openedLocksPersist, baked.Memory.openedLocksPersist);
            Assert.IsFalse(baked.Memory.usedDefinitionFallback);
            Assert.AreEqual("enc-gate-drone", baked.EncounterId);
            Assert.AreEqual("memory_pad", baked.ModuleId);
        }

        [Test]
        public void Load_Uses_The_Bake_Not_Definition_Json()
        {
            var config = EncounterConfig.Load();
            Assert.IsNotNull(config.Record, "Gate Drone config must come from the ContentDatabase");
            Assert.IsNull(config.Source, "definition.json was not read");
        }

        [Test]
        public void Content_Baked_Before_Step4_Reports_Why()
        {
            var copy = ScriptableObject.CreateInstance<ContentDatabase>();
            try
            {
                copy.CopyFrom(Db);
                copy.FindEncounter(NeonRecallContent.GateDroneEncounterKey).moduleParamsBaked = false;
                Assert.IsNull(EncounterConfig.FromContent(copy, NeonRecallContent.GateDroneEncounterKey, out var problem));
                StringAssert.Contains("no baked module params", problem);
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        [Test]
        public void Manifest_Art_List_Supplies_The_Lock_Strip_Housing()
        {
            var loader = ForgeExportLoader.LoadOrThrow();
            var housing = loader.FindAssetByNameContains("Lock Strip Housing");
            Assert.IsNotNull(housing, "Lock Strip Housing comes from manifest visualAssets");
            StringAssert.StartsWith("library/visuals/", housing.image);
            Assert.DoesNotThrow(() => loader.LoadAssetImage(housing.id));
            Assert.IsNotNull(loader.FindAssetByNameContains("Power Fault Warning"));

            var indicator = loader.FindAssetByNameContains("Lock Indicator");
            Assert.IsNotNull(indicator);
            StringAssert.StartsWith("library/visuals/", indicator.states[0].file, "manifest visualAssets is the art source");
        }

        [Test]
        public void Continue_From_Gate_Resolves_World_One_Start()
        {
            var db = Db;
            AdventureSessionService.StartNew();
            var target = AdventureSessionService.ContinueToWorldStart(NeonRecallContent.GateDroneEncounterKey);
            Assert.AreEqual(db.FindWorld("world-1").id, target.WorldId);
            Assert.IsTrue(target.HasScene, "export 3.1 authors the World Start entry scene");
            Assert.IsTrue(AdventureSessionService.Current.IsWorldStartReplay);
            Assert.AreEqual(ContinuePolicy.ContinueToWorldStart, AdventureSessionService.Current.Policy);
        }
    }
}
