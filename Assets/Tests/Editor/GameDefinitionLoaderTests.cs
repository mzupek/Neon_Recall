using System.IO;
using NUnit.Framework;
using NeonRecall.IndieForge;
using UnityEngine;

namespace NeonRecall.Tests.EditMode
{
    public class GameDefinitionLoaderTests
    {
        [Test]
        public void AppliedDefinition_MapsThreeLockConfig_WithoutFallback()
        {
            string path = GameDefinitionLoader.DefaultDefinitionPath;
            Assert.IsTrue(File.Exists(path), $"Expected definition at {path}");

            var loader = GameDefinitionLoader.LoadOrThrow(path);

            Assert.IsFalse(loader.UsedThreeLockFallback, "Applied Forge patch should map without fallback");
            Assert.IsFalse(loader.MemoryConfig.usedDefinitionFallback);
            Assert.AreEqual(3, loader.MemoryConfig.lockCount);
            CollectionAssert.AreEqual(new[] { 3, 4, 5 }, loader.MemoryConfig.patternLengths);
            CollectionAssert.AreEqual(new[] { 1, 5, 7 }, loader.MemoryConfig.startPattern);
            Assert.AreEqual(10, loader.MemoryConfig.missDamage);
            Assert.AreEqual(100, loader.MemoryConfig.heroMaxHp);
            Assert.IsTrue(loader.MemoryConfig.missResetsCurrentLock);
            Assert.IsTrue(loader.MemoryConfig.openedLocksPersist);
        }

        [Test]
        public void SampleThreeLockJson_MapsIntoMemoryConfig()
        {
            const string json = @"{
  ""gameId"": ""game-neon-recall"",
  ""tuningProfiles"": [
    { ""name"": ""Hero Stats"", ""params"": { ""hp"": 100, ""maxHP"": 100 } },
    {
      ""name"": ""Gate Drone Encounter"",
      ""params"": {
        ""locks"": 3,
        ""rounds"": 3,
        ""patternLengthLock1"": 3,
        ""patternLengthLock2"": 4,
        ""patternLengthLock3"": 5,
        ""startPattern"": ""1-5-7"",
        ""missDamage"": 10,
        ""missResetsCurrentLock"": true,
        ""openedLocksPersist"": true
      }
    }
  ]
}";
            var loader = GameDefinitionLoader.LoadFromJson(json);
            Assert.IsFalse(loader.UsedThreeLockFallback);
            Assert.AreEqual(3, loader.MemoryConfig.lockCount);
            CollectionAssert.AreEqual(new[] { 3, 4, 5 }, loader.MemoryConfig.patternLengths);
            CollectionAssert.AreEqual(new[] { 1, 5, 7 }, loader.MemoryConfig.startPattern);
        }

        [Test]
        public void LegacyEnemyHpShape_UsesFallbackAndWarns()
        {
            const string json = @"{
  ""gameId"": ""game-neon-recall"",
  ""tuningProfiles"": [
    { ""name"": ""Hero Stats"", ""params"": { ""hp"": 100, ""maxHP"": 100, ""damagePerHit"": 10 } },
    {
      ""name"": ""Gate Drone Encounter"",
      ""params"": {
        ""enemyHP"": 20,
        ""patternLength"": 4,
        ""rounds"": 10,
        ""targetDurationSec"": 75
      }
    }
  ]
}";
            var loader = GameDefinitionLoader.LoadFromJson(json);
            Assert.IsTrue(loader.UsedThreeLockFallback);
            Assert.IsTrue(loader.MemoryConfig.usedDefinitionFallback);
            Assert.AreEqual(3, loader.MemoryConfig.lockCount);
            CollectionAssert.AreEqual(new[] { 3, 4, 5 }, loader.MemoryConfig.patternLengths);
            CollectionAssert.AreEqual(new[] { 1, 5, 7 }, loader.MemoryConfig.startPattern);
            Assert.AreEqual(10, loader.MemoryConfig.missDamage);
            Assert.AreEqual(100, loader.MemoryConfig.heroMaxHp);
        }

        [Test]
        public void GetOrSynthesizeGateDroneEncounter_ReturnsBattleMemoryPad()
        {
            var loader = GameDefinitionLoader.LoadOrThrow();
            var enc = loader.GetOrSynthesizeGateDroneEncounter();
            Assert.AreEqual("battle", enc.typeId);
            Assert.AreEqual("memory_pad", enc.moduleId);
            Assert.AreEqual("enc-gate-drone", enc.id);
        }
    }
}
