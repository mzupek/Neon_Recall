using System.Linq;
using AdventureLens.Core.Content;
using AdventureLens.Core.Life;
using NeonRecall.IndieForge;
using NeonRecall.Shell.Framework;
using NUnit.Framework;
using UnityEngine;

namespace NeonRecall.Title.Tests
{
    /// <summary>Step 3: hearts, damage and keypad tones from the baked Forge content (read only).</summary>
    public class NeonRecallStep3Tests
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
            NeonRecallContent.DifficultyKey = NeonRecallContent.DefaultDifficultyKey;
            NeonRecallLifeReport.Clear();
        }

        [Test]
        public void Link_In_Resources_Points_At_Baked_Content()
        {
            var link = Resources.Load<NeonRecallContentLink>(NeonRecallContent.LinkResourcesPath);
            Assert.IsNotNull(link);
            Assert.IsNotNull(link.database);
            Assert.AreEqual("game-neon-recall", link.database.header.gameId);
            Assert.AreEqual(3, link.database.header.schemaVersion);
        }

        [Test]
        public void Normal_Difficulty_Starts_With_Five_Full_Hearts()
        {
            var life = NeonRecallLife.CreateForEncounter(Db, "normal");
            Assert.AreEqual(5, life.Hearts);
            Assert.AreEqual(100, life.Points);
            Assert.AreEqual(20, life.PointsPerHeart);
            Assert.AreEqual(10, life.MaxHearts);
        }

        [Test]
        public void Story_Difficulty_Gives_Seven_And_A_Half_Hearts()
        {
            var life = NeonRecallLife.CreateForEncounter(Db, "story");
            Assert.AreEqual(150, life.Points);
            Assert.AreEqual(8, life.Hearts);
            Assert.AreEqual(HeartState.Full, life.GetHeart(6));
            Assert.AreEqual(HeartState.Half, life.GetHeart(7));
        }

        [Test]
        public void Hard_Difficulty_Gives_Three_And_A_Half_Hearts()
        {
            var life = NeonRecallLife.CreateForEncounter(Db, "hard");
            Assert.AreEqual(70, life.Points);
            Assert.AreEqual(4, life.Hearts);
            Assert.AreEqual(HeartState.Half, life.GetHeart(3));
        }

        [Test]
        public void Miss_Damage_From_Asset_Is_Half_A_Heart()
        {
            var db = Db;
            var miss = NeonRecallLife.MissDamage(db, NeonRecallContent.GateDroneEncounterKey, -1);
            Assert.AreEqual(10, miss);
            Assert.AreEqual(db.playerLife.DamageStep, miss);
            Assert.AreEqual(10, NeonRecallLife.AttackDamage(db, "taser_arc"));
            Assert.AreEqual(20, NeonRecallLife.AttackDamage(db, "alarm_pulse"));
        }

        [Test]
        public void Missing_Content_Uses_Safe_Defaults()
        {
            var life = NeonRecallLife.CreateForEncounter(null, "story");
            Assert.AreEqual(100, life.Points);
            Assert.AreEqual(5, life.Hearts);
            Assert.AreEqual(10, NeonRecallLife.MissDamage(null, NeonRecallContent.GateDroneEncounterKey));
        }

        private static MemoryGameCore StartedCore(IPlayerLife life)
        {
            var config = MemoryGameConfig.CreateMattDefaults();
            config.missDamage = NeonRecallLife.MissDamage(Db, NeonRecallContent.GateDroneEncounterKey);
            var core = new MemoryGameCore(config, life);
            core.StartEncounter();
            core.FinishWatch();
            return core;
        }

        private static int Wrong(MemoryGameCore core)
        {
            var expected = core.Pattern[core.InputIndex];
            return expected == 9 ? 1 : expected + 1;
        }

        [Test]
        public void Core_And_Hero_Share_One_Life_And_A_Miss_Costs_Half_A_Heart_Once()
        {
            var life = NeonRecallLife.CreateForEncounter(Db, "normal");
            var hero = new Combatant("char-hero", life);
            var core = StartedCore(life);

            Assert.AreEqual(MemoryPressResult.Miss, core.Press(Wrong(core)));
            Assert.AreEqual(90, life.Points);
            Assert.AreEqual(90, core.HeroHp);
            Assert.AreEqual(90, hero.Hp);
            Assert.AreEqual(100, hero.MaxHp);
            Assert.AreEqual(HeartState.Half, life.GetHeart(4));
        }

        [Test]
        public void Ten_Misses_Lose_With_Five_Hearts()
        {
            var life = NeonRecallLife.CreateForEncounter(Db, "normal");
            var core = StartedCore(life);
            for (var i = 0; i < 10; i++)
            {
                Assert.AreEqual(MemoryPressResult.Miss, core.Press(Wrong(core)), $"miss {i + 1}");
                if (i < 9)
                {
                    Assert.AreEqual(MemoryPhase.ResolvingMiss, core.Phase);
                    core.ContinueAfterMiss();
                    core.FinishWatch();
                }
            }

            Assert.AreEqual(MemoryPhase.Lost, core.Phase);
            Assert.IsTrue(life.IsDepleted);
        }

        [Test]
        public void Old_Constructor_Still_Uses_Int_Hp()
        {
            var core = new MemoryGameCore(MemoryGameConfig.CreateMattDefaults());
            Assert.IsNull(core.Life);
            Assert.AreEqual(100, core.HeroHp);
        }

        [Test]
        public void Keypad_Tones_And_Press_Come_From_The_Manifest()
        {
            var db = Db;
            for (var n = 1; n <= 9; n++)
            {
                var record = db.FindAudioByNameContains($"Keypad Tone 0{n}");
                Assert.IsNotNull(record, $"Tone 0{n} in baked audioAssets");
                var clip = NeonRecallContent.LoadKeypadTone(n);
                Assert.IsNotNull(clip, $"Tone 0{n} clip at Resources/Audio/Forge/{record.id}");
                Assert.AreEqual(record.id, clip.name);
            }

            Assert.IsNotNull(NeonRecallContent.LoadKeypadPress());
        }

        [Test]
        public void Forge_Export_Loader_Now_Lists_Every_Keypad_Tone()
        {
            NeonRecallContent.ResetCache();
            var loader = ForgeExportLoader.LoadOrThrow();
            for (var n = 1; n <= 9; n++)
            {
                Assert.IsNotNull(loader.FindAudioByNameContains($"Tone 0{n}"), $"Tone 0{n}");
            }
        }

        [Test]
        public void Results_Report_Is_Taken_Once()
        {
            var life = NeonRecallLife.CreateForEncounter(Db, "normal");
            life.Damage(30);
            NeonRecallLifeReport.Record(life);
            Assert.IsTrue(NeonRecallLifeReport.TryTake(out var snap));
            Assert.AreEqual(70, snap.Points);
            Assert.AreEqual(5, snap.Hearts);
            Assert.AreEqual(3.5f, snap.HeartsLeft);
            Assert.AreEqual(HeartState.Half, snap.GetHeart(3));
            Assert.AreEqual(HeartState.Empty, snap.GetHeart(4));
            Assert.IsFalse(NeonRecallLifeReport.TryTake(out _));
        }

        [Test]
        public void Hearts_Display_Follows_The_Life()
        {
            var parent = new GameObject("HeartsTestParent", typeof(RectTransform));
            try
            {
                var life = NeonRecallLife.CreateForEncounter(Db, "normal");
                var view = HeartsDisplay.Create(parent.transform);
                view.Bind(life);
                Assert.AreEqual(5, view.Shown.Count);
                Assert.IsTrue(view.Shown.All(s => s == HeartState.Full));

                life.Damage(10);
                Assert.AreEqual(HeartState.Half, view.Shown[4]);
                life.Damage(10);
                Assert.AreEqual(HeartState.Empty, view.Shown[4]);

                life.AddHeartContainer(1, true);
                Assert.AreEqual(6, view.Shown.Count);
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }
    }
}
