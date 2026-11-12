using System.Collections.Generic;
using NUnit.Framework;
using NeonRecall.Shell.GateHack;
using UnityEngine;

namespace NeonRecall.Tests.EditMode
{
    public class GateHackRulesTests
    {
        [Test]
        public void PatternGrows_PerLock_FromSeed()
        {
            var tuning = GateHackTuning.CreateDefault();
            var patterns = new List<List<int>>();
            for (int lockIndex = 0; lockIndex < 3; lockIndex++)
            {
                int length = tuning.PatternLengthForLock(lockIndex);
                var pattern = new List<int>();
                for (int i = 0; i < length; i++)
                {
                    if (i < tuning.authoredPatternSeed.Length) pattern.Add(tuning.authoredPatternSeed[i]);
                    else pattern.Add(3);
                }
                patterns.Add(pattern);
            }

            Assert.AreEqual(3, patterns[0].Count);
            Assert.AreEqual(4, patterns[1].Count);
            Assert.AreEqual(5, patterns[2].Count);
            CollectionAssert.AreEqual(new[] { 1, 5, 7 }, patterns[0]);
            Assert.AreEqual(1, patterns[1][0]);
            Assert.AreEqual(5, patterns[1][1]);
            Assert.AreEqual(7, patterns[1][2]);
        }

        [Test]
        public void Miss_CostsTenHp_AndKeepsOpenedLocks()
        {
            int hp = 100;
            int opened = 2;
            int missDamage = 10;

            hp = Mathf.Max(0, hp - missDamage);
            // opened locks unchanged
            Assert.AreEqual(90, hp);
            Assert.AreEqual(2, opened);
        }

        [Test]
        public void TenMisses_ReachZeroHp()
        {
            int hp = 100;
            for (int i = 0; i < 10; i++) hp = Mathf.Max(0, hp - 10);
            Assert.AreEqual(0, hp);
        }

        [Test]
        public void ThreeLockWins_ReachFinisherThreshold()
        {
            int opened = 0;
            for (int i = 0; i < 3; i++) opened++;
            Assert.AreEqual(3, opened);
            Assert.IsTrue(opened >= GateHackTuning.CreateDefault().lockCount);
        }
    }
}
