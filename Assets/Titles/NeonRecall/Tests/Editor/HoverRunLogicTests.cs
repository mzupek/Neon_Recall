using System.Linq;
using AdventureLens.Core.Life;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.MemoryPad;
using NeonRecall.Shell.Framework;
using NUnit.Framework;

namespace NeonRecall.Title.Tests
{
    public class HoverRunLogicTests
    {
        [SetUp]
        public void SetUp()
        {
            World1HoverConfig.UseTestTrack = true;
        }

        [TearDown]
        public void TearDown()
        {
            World1HoverConfig.UseTestTrack = false;
        }

        [Test]
        public void Sequence_Lengths_Are_Two_Three_Four_Five()
        {
            CollectionAssert.AreEqual(new[] { 2, 3, 4, 5 }, World1HoverConfig.SequenceLengths);
            for (int i = 0; i < 4; i++)
            {
                var run = BeginRun(i);
                Assert.AreEqual(World1HoverConfig.SequenceLengths[i], run.Required.Count);
            }
        }

        [Test]
        public void Lane_Switch_Clamps_To_Three_Lanes()
        {
            var run = BeginRun(0);
            Assert.AreEqual(2, run.Lane);
            Assert.IsTrue(run.SteerLeft());
            Assert.AreEqual(1, run.Lane);
            Assert.IsFalse(run.SteerLeft());
            Assert.AreEqual(1, run.Lane);
            Assert.IsTrue(run.SteerRight());
            Assert.IsTrue(run.SteerRight());
            Assert.AreEqual(3, run.Lane);
            Assert.IsFalse(run.SteerRight());
        }

        [Test]
        public void Jump_Clears_Low_Obstacle_Duck_Does_Not()
        {
            Assert.IsTrue(SurviveHazard(HoverEventKind.LowObstacle, HoverSteer.Jump));
            Assert.IsFalse(SurviveHazard(HoverEventKind.LowObstacle, HoverSteer.Duck));
        }

        [Test]
        public void Duck_Clears_High_Obstacle_Jump_Does_Not()
        {
            Assert.IsTrue(SurviveHazard(HoverEventKind.HighObstacle, HoverSteer.Duck));
            Assert.IsFalse(SurviveHazard(HoverEventKind.HighObstacle, HoverSteer.Jump));
        }

        [Test]
        public void Lane_Block_Is_Not_Cleared_By_Jump_Or_Duck()
        {
            Assert.IsFalse(SurviveHazard(HoverEventKind.LaneBlock, HoverSteer.Jump, runIndex: 2));
            Assert.IsFalse(SurviveHazard(HoverEventKind.LaneBlock, HoverSteer.Duck, runIndex: 2));
        }

        [Test]
        public void Shards_Must_Be_Collected_In_Order()
        {
            World1HoverConfig.UseTestTrack = true;
            var life = FullLife();
            var run = new HoverRunModule(0, new[] { 1, 2 });
            run.Begin(new PuzzleContext { Life = life, Rng = new AdventureLens.Core.Puzzles.SeededRng(1) });
            var start = life.Points;
            var guard = 4000;
            while (run.IsRunning && guard-- > 0)
            {
                // Clear hazards, but steer off every shard so none are collected.
                HoverInputCue cue;
                while ((cue = run.NextCue()) != null && run.Distance + 0.25f >= cue.Z)
                {
                    if (cue.Action == HoverSteer.Jump) run.Jump();
                    else if (cue.Action == HoverSteer.Duck) run.Duck();
                    else if (cue.Action == HoverSteer.Left) run.SteerLeft();
                    else if (cue.Action == HoverSteer.Right) run.SteerRight();
                    run.ConsumeCue(cue);
                }

                var nextShard = run.Events.FirstOrDefault(e => !e.Consumed && e.Kind == HoverEventKind.Shard && e.Z >= run.Distance - World1HoverConfig.HitHalfDepth);
                if (nextShard != null && nextShard.Lane == run.Lane && nextShard.Z - run.Distance < 3f)
                {
                    if (run.Lane < run.Lanes) run.SteerRight();
                    else run.SteerLeft();
                }

                run.Tick(0.05f);
            }

            Assert.IsFalse(run.IsWon);
            Assert.AreEqual(0, run.Passed);
            Assert.AreEqual(start, life.Points, "a missed required shard costs no hearts");
        }

        [Test]
        public void Following_The_Test_Track_Collects_Every_Required_Shard()
        {
            for (int i = 0; i < 4; i++)
            {
                var run = BeginRun(i);
                Drive(run);
                Assert.IsTrue(run.IsWon, "run " + (i + 1));
                CollectionAssert.AreEqual(run.Required.ToArray(), run.Collected.ToArray());
                Assert.AreEqual(0, run.Events.Count(e => e.Kind == HoverEventKind.Shard && !run.Required.Contains(e.Symbol)), "no decoy shards");
            }
        }

        [Test]
        public void Debris_Costs_One_Heart_And_Starts_Invulnerability()
        {
            var life = FullLife();
            var start = life.Points;
            var run = new HoverRunModule(0, new[] { 1, 2 });
            run.Begin(new PuzzleContext { Life = life, Rng = new AdventureLens.Core.Puzzles.SeededRng(1) });
            // Sit in lane 2 and tick into the first low obstacle without jumping.
            var hazard = run.Events.First(e => e.Kind == HoverEventKind.LowObstacle);
            while (run.IsRunning && run.Distance < hazard.Z + World1HoverConfig.HitHalfDepth)
            {
                run.Lane.ToString();
                if (run.Lane != hazard.Lane)
                {
                    if (run.Lane < hazard.Lane) run.SteerRight();
                    else run.SteerLeft();
                }

                run.Tick(0.05f);
            }

            Assert.AreEqual(1, run.DebrisHits);
            Assert.AreEqual(start - World1HoverConfig.DebrisDamage, life.Points);
            Assert.IsTrue(run.IsInvulnerable);
            var mid = life.Points;
            run.Tick(0.1f);
            Assert.AreEqual(mid, life.Points, "invuln swallows a follow-up tick");
        }

        [Test]
        public void Zero_Hearts_Loses_The_Run()
        {
            var life = FullLife();
            while (!life.IsDepleted) life.Damage(World1HoverConfig.DebrisDamage);
            var run = new HoverRunModule(0, new[] { 1, 2 });
            run.Begin(new PuzzleContext { Life = life, Rng = new AdventureLens.Core.Puzzles.SeededRng(1) });
            var hazard = run.Events.First(e => e.Kind != HoverEventKind.Shard);
            while (run.Lane != hazard.Lane)
            {
                if (run.Lane < hazard.Lane) run.SteerRight();
                else run.SteerLeft();
            }

            var guard = 4000;
            while (run.IsRunning && guard-- > 0) run.Tick(0.05f);
            Assert.IsFalse(run.IsWon);
            Assert.IsFalse(run.IsRunning);
            Assert.IsTrue(life.IsDepleted);
        }

        [Test]
        public void Memory_Pad_Pattern_Echo_Replays_Current_Pattern()
        {
            var settings = MemoryPadSettings.CreateDefaults();
            settings.lockCount = 1;
            settings.patternLengths = new[] { 3 };
            settings.startPattern = new[] { 1, 2, 3 };
            var module = new MemoryPadModule();
            module.Configure(settings, FullLife());
            module.Begin(new PuzzleContext { Rng = new AdventureLens.Core.Puzzles.SeededRng(1) });
            module.FinishWatch();
            module.Press(module.Pattern[0]);
            Assert.AreEqual(MemoryPadPhase.YourTurn, module.Phase);
            Assert.AreEqual(1, module.InputIndex);
            Assert.IsTrue(module.ReplayWatch());
            Assert.AreEqual(MemoryPadPhase.Watch, module.Phase);
            Assert.AreEqual(0, module.InputIndex);
        }

        private static HoverRunModule BeginRun(int runIndex)
        {
            var required = World1HoverConfig.RequiredSymbolsForRun(runIndex, null);
            var run = new HoverRunModule(runIndex, required);
            run.Begin(new PuzzleContext { Life = FullLife(), Rng = new AdventureLens.Core.Puzzles.SeededRng(1) });
            return run;
        }

        private static void Drive(HoverRunModule run)
        {
            var guard = 4000;
            while (run.IsRunning && guard-- > 0)
            {
                HoverInputCue cue;
                while ((cue = run.NextCue()) != null && run.Distance + 0.25f >= cue.Z)
                {
                    switch (cue.Action)
                    {
                        case HoverSteer.Left: run.SteerLeft(); break;
                        case HoverSteer.Right: run.SteerRight(); break;
                        case HoverSteer.Jump: run.Jump(); break;
                        case HoverSteer.Duck: run.Duck(); break;
                    }
                    run.ConsumeCue(cue);
                }

                run.Tick(0.05f);
            }
        }

        private static bool SurviveHazard(HoverEventKind kind, HoverSteer pose, int runIndex = 0)
        {
            World1HoverConfig.UseTestTrack = false;
            var life = FullLife();
            var required = World1HoverConfig.RequiredSymbolsForRun(runIndex, null);
            var run = new HoverRunModule(runIndex, required);
            run.Begin(new PuzzleContext { Life = life, Rng = new AdventureLens.Core.Puzzles.SeededRng(1) });
            var hazard = run.Events.First(e => e.Kind == kind);
            while (run.Lane != hazard.Lane)
            {
                if (run.Lane < hazard.Lane) run.SteerRight();
                else run.SteerLeft();
            }

            var startHits = run.DebrisHits;
            while (run.IsRunning && run.Distance + 2.4f < hazard.Z) run.Tick(0.05f);
            if (pose == HoverSteer.Jump) run.Jump();
            else if (pose == HoverSteer.Duck) run.Duck();
            while (run.IsRunning && run.Distance < hazard.Z + World1HoverConfig.HitHalfDepth + 0.2f) run.Tick(0.05f);
            World1HoverConfig.UseTestTrack = true;
            return run.DebrisHits == startHits;
        }

        private static PlayerLife FullLife()
        {
            return new PlayerLife(new PlayerLifeConfig
            {
                pointsPerHeart = 20,
                startHearts = 5,
                maxHearts = 5,
                refillOnEncounterStart = true
            });
        }
    }
}
