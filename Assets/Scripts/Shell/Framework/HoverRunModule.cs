using System;
using AdventureLens.Core.Puzzles;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// PLACEHOLDER hover_test runtime (the Forge module has no Unity runtime yet). One run per lock-in set:
    /// the set's sequenceLength is the number of checkpoints, the tuning profile's "lanes" the lane count.
    /// Each checkpoint lights a lane; pressing it passes the checkpoint. A wrong lane is only counted
    /// (debris damage is not applied yet), so a run cannot be lost.
    /// </summary>
    public sealed class HoverRunModule : IPuzzleModule
    {
        public const string TypeId = "hover_test";
        public const int DefaultLanes = 3;

        private IRng _rng;
        private bool _finished;

        public string ModuleType => TypeId;
        public int Version => 1;

        public int Checkpoints { get; }
        public int Lanes { get; private set; }
        public int Passed { get; private set; }
        public int Misses { get; private set; }

        /// <summary>1-based lane to press, 0 when not running.</summary>
        public int TargetLane { get; private set; }

        public bool IsRunning { get; private set; }
        public bool IsWon { get; private set; }

        public event Action<PuzzleOutcome> Finished;
        public event Action<int, int> CheckpointPassed; // passed, total

        public HoverRunModule(int checkpoints, int lanes = 0)
        {
            Checkpoints = Math.Max(1, checkpoints);
            Lanes = lanes;
        }

        public void Validate(ModuleParams p, IValidationSink sink)
        {
        }

        public void Begin(PuzzleContext ctx)
        {
            if (Lanes <= 0)
            {
                Lanes = ctx?.Params != null && ctx.Params.TryGetInt("lanes", out var lanes) && lanes > 0 ? lanes : DefaultLanes;
            }

            _rng = ctx?.Rng ?? new SeededRng(1);
            Passed = 0;
            Misses = 0;
            IsRunning = true;
            NextTarget();
        }

        public void Tick(float dt)
        {
        }

        /// <summary>Press a lane (1-based). True when it passed a checkpoint.</summary>
        public bool PressLane(int lane)
        {
            if (!IsRunning || _finished) return false;
            if (lane != TargetLane)
            {
                Misses++;
                return false;
            }

            Passed++;
            CheckpointPassed?.Invoke(Passed, Checkpoints);
            if (Passed >= Checkpoints)
            {
                IsRunning = false;
                IsWon = true;
                TargetLane = 0;
                _finished = true;
                Finished?.Invoke(new PuzzleOutcome { Won = true, Perfect = Misses == 0, Misses = Misses });
                return true;
            }

            NextTarget();
            return true;
        }

        public void Abort()
        {
            IsRunning = false;
            _finished = true;
        }

        private void NextTarget()
        {
            var prev = TargetLane;
            var next = _rng.Range(1, Lanes + 1);
            if (Lanes > 1 && next == prev) next = next % Lanes + 1;
            TargetLane = next;
        }
    }
}
