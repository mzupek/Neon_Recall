using System.Linq;
using UnityEngine;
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

        [Test]
        public void Overlapping_Obstacle_Across_Many_Ticks_Costs_Exactly_One_Heart()
        {
            var life = FullLife();
            var startPoints = life.Points;
            var startHearts = CountFull(life);
            var run = new HoverRunModule(0, new[] { 1, 2 });
            run.Begin(new PuzzleContext { Life = life, Rng = new SeededRng(1) });
            run.SetEventsForTests(new[]
            {
                new HoverTrackEvent { Z = 8f, Lane = 2, Kind = HoverEventKind.LaneBlock }
            }, endZ: 80f);

            const float step = 0.005f;
            var ticks = 0;
            while (run.IsRunning && run.Distance < 20f && ticks++ < 20000)
            {
                run.Tick(step);
            }

            Assert.AreEqual(1, run.DebrisHits, "one obstacle must only register once");
            Assert.AreEqual(startPoints - life.PointsPerHeart, life.Points);
            Assert.AreEqual(startHearts - 1, CountFull(life));
            Assert.IsFalse(life.IsDepleted);
        }

        [Test]
        public void Invulnerability_Expires_And_A_Later_Obstacle_Costs_One_More_Heart()
        {
            var life = FullLife();
            var run = new HoverRunModule(0, new[] { 1, 2 });
            run.Begin(new PuzzleContext { Life = life, Rng = new SeededRng(1) });
            // Second obstacle is far enough that invuln (1.25s) expires in open space first.
            var later = 8f + run.Speed * (World1HoverConfig.InvulnSec + 1.0f);
            run.SetEventsForTests(new[]
            {
                new HoverTrackEvent { Z = 8f, Lane = 2, Kind = HoverEventKind.LaneBlock },
                new HoverTrackEvent { Z = later, Lane = 2, Kind = HoverEventKind.LaneBlock }
            }, endZ: later + 20f);

            while (run.IsRunning && run.DebrisHits < 1) run.Tick(0.01f);
            Assert.AreEqual(1, run.DebrisHits);
            Assert.IsTrue(run.IsInvulnerable);
            var afterFirst = life.Points;

            var waited = 0f;
            while (run.IsInvulnerable && waited < World1HoverConfig.InvulnSec + 0.5f)
            {
                var step = 0.02f;
                run.Tick(step);
                waited += step;
            }

            Assert.IsFalse(run.IsInvulnerable, "invuln must expire after " + World1HoverConfig.InvulnSec + "s");
            Assert.AreEqual(afterFirst, life.Points, "no extra damage while invulnerable or in the gap");

            while (run.IsRunning && run.Distance < later + World1HoverConfig.HitHalfDepth + 0.5f) run.Tick(0.01f);
            Assert.AreEqual(2, run.DebrisHits);
            Assert.AreEqual(afterFirst - life.PointsPerHeart, life.Points);
        }

        [Test]
        public void Two_Stacked_Obstacles_During_Invuln_Still_Cost_One_Heart()
        {
            var life = FullLife();
            var run = new HoverRunModule(0, new[] { 1, 2 });
            run.Begin(new PuzzleContext { Life = life, Rng = new SeededRng(1) });
            run.SetEventsForTests(new[]
            {
                new HoverTrackEvent { Z = 8f, Lane = 2, Kind = HoverEventKind.LowObstacle },
                new HoverTrackEvent { Z = 8.4f, Lane = 2, Kind = HoverEventKind.HighObstacle }
            }, endZ: 40f);

            while (run.IsRunning && run.Distance < 16f) run.Tick(0.005f);
            Assert.AreEqual(1, run.DebrisHits);
            Assert.AreEqual(FullLife().Points - life.PointsPerHeart, life.Points);
        }

        [Test]
        public void Lane_World_X_Matches_Obstacle_Spawn_X()
        {
            Assert.AreEqual(-World1HoverConfig.LaneWidth, World1HoverConfig.LaneWorldX(1), 0.0001f);
            Assert.AreEqual(0f, World1HoverConfig.LaneWorldX(2), 0.0001f);
            Assert.AreEqual(World1HoverConfig.LaneWidth, World1HoverConfig.LaneWorldX(3), 0.0001f);

            var canvas = new GameObject("HoverLaneXCanvas", typeof(Canvas));
            var safe = new GameObject("Safe", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(canvas.transform, false);
            HoverRunView view = null;
            try
            {
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                view = HoverRunView.Create(safe, font, _ => { });
                var run = new HoverRunModule(0, new[] { 1, 2, 3 });
                run.Begin(new PuzzleContext { Life = FullLife(), Rng = new SeededRng(1) });
                run.SetEventsForTests(new[]
                {
                    new HoverTrackEvent { Z = 10f, Lane = 1, Kind = HoverEventKind.LowObstacle },
                    new HoverTrackEvent { Z = 14f, Lane = 2, Kind = HoverEventKind.Shard, Symbol = 1 },
                    new HoverTrackEvent { Z = 18f, Lane = 3, Kind = HoverEventKind.HighObstacle }
                }, endZ: 40f);
                view.Bind(run);
                run.Tick(0.02f);
                view.Tick(0.02f);

                Assert.AreEqual(3, view.SpawnedEvents.Count);
                for (int i = 0; i < run.Events.Count; i++)
                {
                    var e = run.Events[i];
                    var pos = view.SpawnedEvents[i].transform.localPosition;
                    Assert.AreEqual(World1HoverConfig.LaneWorldX(e.Lane), pos.x, 0.0001f, "event " + i + " lane " + e.Lane);
                    Assert.AreEqual(e.Z - run.Distance, pos.z, 0.05f);
                }
            }
            finally
            {
                if (view != null) Object.DestroyImmediate(view.gameObject);
                Object.DestroyImmediate(canvas);
            }
        }

        private static int CountFull(PlayerLife life)
        {
            int n = 0;
            for (int i = 0; i < life.Hearts; i++)
            {
                if (life.GetHeart(i) == HeartState.Full) n++;
            }

            return n;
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
