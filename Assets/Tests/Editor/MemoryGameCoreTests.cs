using NUnit.Framework;
using NeonRecall.IndieForge;
using NeonRecall.Shell.Framework;

namespace NeonRecall.Tests.EditMode
{
    public class MemoryGameCoreTests
    {
        private MemoryGameCore CreateCore()
        {
            var cfg = MemoryGameConfig.CreateMattDefaults();
            cfg.usedDefinitionFallback = false;
            return new MemoryGameCore(cfg);
        }

        [Test]
        public void PatternGrows_3_4_5_FromSeed157()
        {
            var core = CreateCore();
            core.StartEncounter();
            CollectionAssert.AreEqual(new[] { 1, 5, 7 }, core.Pattern);

            // Unlock lock 1
            core.FinishWatch();
            Assert.AreEqual(MemoryPressResult.Correct, core.Press(1));
            Assert.AreEqual(MemoryPressResult.Correct, core.Press(5));
            Assert.AreEqual(MemoryPressResult.PatternComplete, core.Press(7));
            Assert.AreEqual(1, core.LocksOpened);
            core.ContinueAfterUnlock();
            Assert.AreEqual(4, core.Pattern.Count);
            Assert.AreEqual(1, core.Pattern[0]);
            Assert.AreEqual(5, core.Pattern[1]);
            Assert.AreEqual(7, core.Pattern[2]);
        }

        [Test]
        public void Miss_ResetsCurrentLock_OpenedPersist()
        {
            var core = CreateCore();
            core.StartEncounter();
            core.FinishWatch();
            core.Press(1);
            core.Press(5);
            core.Press(7);
            core.ContinueAfterUnlock();
            Assert.AreEqual(1, core.LocksOpened);

            core.FinishWatch();
            Assert.AreEqual(MemoryPressResult.Miss, core.Press(9));
            Assert.AreEqual(90, core.HeroHp);
            Assert.AreEqual(1, core.LocksOpened);
            Assert.AreEqual(MemoryPhase.ResolvingMiss, core.Phase);

            core.ContinueAfterMiss();
            Assert.AreEqual(MemoryPhase.Watch, core.Phase);
            Assert.AreEqual(1, core.LocksOpened);
            Assert.AreEqual(4, core.Pattern.Count);
        }

        [Test]
        public void YourTurn_DoesNotAdvanceWithoutPress()
        {
            var core = CreateCore();
            core.StartEncounter();
            core.FinishWatch();
            Assert.IsTrue(core.IsWaitingForInput);
            core.TickIdle(10_000);
            Assert.IsTrue(core.IsWaitingForInput);
            Assert.AreEqual(MemoryPhase.YourTurn, core.Phase);
            Assert.AreEqual(0, core.InputIndex);
        }

        [Test]
        public void ThreeLocks_Wins()
        {
            var core = CreateCore();
            core.StartEncounter();
            for (int lockIndex = 0; lockIndex < 3; lockIndex++)
            {
                Assert.AreEqual(MemoryPhase.Watch, core.Phase);
                core.FinishWatch();
                foreach (var tile in core.Pattern)
                {
                    core.Press(tile);
                }

                if (lockIndex < 2)
                {
                    Assert.AreEqual(MemoryPhase.ResolvingUnlock, core.Phase);
                    core.ContinueAfterUnlock();
                }
            }

            Assert.AreEqual(MemoryPhase.Won, core.Phase);
            Assert.AreEqual(3, core.LocksOpened);
        }

        [Test]
        public void TenMisses_LosesAtZeroHp()
        {
            var core = CreateCore();
            core.StartEncounter();
            for (int i = 0; i < 10; i++)
            {
                if (core.Phase == MemoryPhase.Watch) core.FinishWatch();
                Assert.AreEqual(MemoryPressResult.Miss, core.Press(9));
                if (core.Phase == MemoryPhase.Lost) break;
                core.ContinueAfterMiss();
            }

            Assert.AreEqual(0, core.HeroHp);
            Assert.AreEqual(MemoryPhase.Lost, core.Phase);
        }

        [Test]
        public void AppliedDefinitionConfig_FeedsCore()
        {
            var loader = GameDefinitionLoader.LoadOrThrow();
            Assert.IsFalse(loader.UsedThreeLockFallback);
            var core = new MemoryGameCore(loader.MemoryConfig);
            core.StartEncounter();
            Assert.AreEqual(3, core.Pattern.Count);
            CollectionAssert.AreEqual(new[] { 1, 5, 7 }, core.Pattern);
        }
    }
}
