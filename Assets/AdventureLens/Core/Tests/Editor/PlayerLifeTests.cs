using System;
using AdventureLens.Core.Life;
using AdventureLens.Core.Meters;
using NUnit.Framework;

namespace AdventureLens.Core.Tests.EditMode
{
    public class PlayerLifeTests
    {
        private static PlayerLife NewDefault() => new PlayerLife(PlayerLifeConfig.CreateDefault());

        [Test]
        public void Default_StartsWithFiveFullHeartsAndOneHundredPoints()
        {
            var life = NewDefault();
            Assert.AreEqual(20, life.PointsPerHeart);
            Assert.AreEqual(5, life.Hearts);
            Assert.AreEqual(10, life.MaxHearts);
            Assert.AreEqual(100, life.Points);
            Assert.AreEqual(100, life.MaxPoints);
            for (int i = 0; i < 5; i++) Assert.AreEqual(HeartState.Full, life.GetHeart(i));
        }

        [Test]
        public void OneTenPointMiss_ShowsFourFullAndOneHalf()
        {
            var life = NewDefault();
            Assert.AreEqual(10, life.Damage(10));
            Assert.AreEqual(90, life.Points);
            for (int i = 0; i < 4; i++) Assert.AreEqual(HeartState.Full, life.GetHeart(i));
            Assert.AreEqual(HeartState.Half, life.GetHeart(4));
        }

        [Test]
        public void TenMisses_ReachZero_AndDepletedFiresOnce()
        {
            var life = NewDefault();
            int depleted = 0;
            life.Depleted += _ => depleted++;

            for (int i = 0; i < 10; i++) life.Damage(10);
            Assert.AreEqual(0, life.Points);
            Assert.IsTrue(life.IsDepleted);
            Assert.AreEqual(1, depleted);

            Assert.AreEqual(0, life.Damage(10));
            Assert.AreEqual(1, depleted);
            for (int i = 0; i < 5; i++) Assert.AreEqual(HeartState.Empty, life.GetHeart(i));
        }

        [Test]
        public void Damage_NeverGoesBelowZero()
        {
            var life = NewDefault();
            Assert.AreEqual(100, life.Damage(250));
            Assert.AreEqual(0, life.Points);
        }

        [Test]
        public void NegativeDamage_Throws()
        {
            var life = NewDefault();
            Assert.Throws<ArgumentOutOfRangeException>(() => life.Damage(-10));
        }

        [Test]
        public void Refill_RestoresToMax()
        {
            var life = NewDefault();
            life.Damage(70);
            life.Refill();
            Assert.AreEqual(100, life.Points);
        }

        [Test]
        public void RefillPoints_IsCappedAtMax()
        {
            var life = NewDefault();
            life.Damage(30);
            Assert.AreEqual(30, life.RefillPoints(50));
            Assert.AreEqual(100, life.Points);
        }

        [Test]
        public void OnEncounterStart_RefillsWhenConfigured()
        {
            var life = NewDefault();
            life.Damage(40);
            life.OnEncounterStart();
            Assert.AreEqual(100, life.Points);
        }

        [Test]
        public void OnEncounterStart_DoesNotRefillWhenTurnedOff()
        {
            var config = PlayerLifeConfig.CreateDefault();
            config.refillOnEncounterStart = false;
            var life = new PlayerLife(config);
            life.Damage(40);
            life.OnEncounterStart();
            Assert.AreEqual(60, life.Points);
        }

        [Test]
        public void AddHeartContainer_ArrivesFull()
        {
            var life = NewDefault();
            life.Damage(30);
            Assert.AreEqual(1, life.AddHeartContainer());
            Assert.AreEqual(6, life.Hearts);
            Assert.AreEqual(120, life.MaxPoints);
            Assert.AreEqual(90, life.Points);
        }

        [Test]
        public void AddHeartContainer_CanArriveEmpty()
        {
            var life = NewDefault();
            life.AddHeartContainer(1, fill: false);
            Assert.AreEqual(6, life.Hearts);
            Assert.AreEqual(100, life.Points);
            Assert.AreEqual(HeartState.Empty, life.GetHeart(5));
        }

        [Test]
        public void AddHeartContainer_IsCappedAtTen()
        {
            var life = NewDefault();
            Assert.AreEqual(5, life.AddHeartContainer(10));
            Assert.AreEqual(10, life.Hearts);
            Assert.AreEqual(200, life.Points);
            Assert.AreEqual(0, life.AddHeartContainer());
        }

        [Test]
        public void Changed_FiresOnDamage()
        {
            var life = NewDefault();
            int changed = 0;
            life.Changed += _ => changed++;
            life.Damage(10);
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void HalfHeartsOff_PartialHeartShowsEmpty()
        {
            var config = PlayerLifeConfig.CreateDefault();
            config.halfHearts = false;
            var life = new PlayerLife(config);
            life.Damage(10);
            Assert.AreEqual(HeartState.Empty, life.GetHeart(4));
            Assert.AreEqual(20, config.DamageStep);
        }

        [Test]
        public void GetHeart_OutOfRange_Throws()
        {
            var life = NewDefault();
            Assert.Throws<ArgumentOutOfRangeException>(() => life.GetHeart(5));
            Assert.Throws<ArgumentOutOfRangeException>(() => life.GetHeart(-1));
        }

        [TestCase(0, 5, 10, true)]
        [TestCase(20, 0, 10, true)]
        [TestCase(20, 11, 10, true)]
        [TestCase(20, 1, 0, true)]
        [TestCase(15, 5, 10, true)]
        public void InvalidConfig_IsRejected(int pointsPerHeart, int startHearts, int maxHearts, bool halfHearts)
        {
            var config = new PlayerLifeConfig
            {
                pointsPerHeart = pointsPerHeart,
                startHearts = startHearts,
                maxHearts = maxHearts,
                halfHearts = halfHearts
            };
            Assert.IsFalse(config.IsValid);
            Assert.Greater(config.Validate().Count, 0);
            Assert.Throws<ArgumentException>(() => new PlayerLife(config));
        }

        [Test]
        public void DefaultConfig_IsValid()
        {
            Assert.IsTrue(PlayerLifeConfig.CreateDefault().IsValid);
        }

        [TestCase(10, true)]
        [TestCase(20, true)]
        [TestCase(0, true)]
        [TestCase(15, false)]
        [TestCase(-10, false)]
        public void DamageAlignment_MatchesHalfHearts(int points, bool expected)
        {
            Assert.AreEqual(expected, PlayerLifeConfig.CreateDefault().IsDamageAligned(points));
        }

        [Test]
        public void SegmentMeter_RejectsBadArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SegmentMeter(0, 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SegmentMeter(10, 0, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SegmentMeter(10, 6, 5));
        }
    }
}
