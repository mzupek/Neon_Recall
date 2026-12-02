using System;
using System.Collections.Generic;
using AdventureLens.Core.Life;
using AdventureLens.Core.Puzzles;

namespace NeonRecall.Shell.Framework
{
    public enum HoverPose
    {
        Ride,
        Jump,
        Duck
    }

    public enum HoverEventKind
    {
        Shard,
        LowObstacle,
        HighObstacle,
        LaneBlock
    }

    public enum HoverSteer
    {
        Left,
        Right,
        Jump,
        Duck
    }

    public sealed class HoverTrackEvent
    {
        public float Z;
        public int Lane;
        public HoverEventKind Kind;
        public int Symbol;
        public bool Consumed;
    }

    /// <summary>A suggested overlay press used by the PlayMode walkthrough on the deterministic test track.</summary>
    public sealed class HoverInputCue
    {
        public float Z;
        public HoverSteer Action;
    }

    /// <summary>
    /// Auto-scroll 3-lane World 1 hover runner (3/4-view gameplay). The player does not control speed.
    /// Jump clears low obstacles, Duck clears high ones, lane switches collect shards in order and avoid
    /// lane-blocks. Debris costs 1 heart and starts an invulnerability blink. No decoy shards.
    /// </summary>
    public sealed class HoverRunModule : IPuzzleModule
    {
        public const string TypeId = "hover_test";
        public const int DefaultLanes = World1HoverConfig.MovementLaneCount;

        private IPlayerLife _life;
        private bool _finished;
        private float _poseTime;
        private readonly List<HoverTrackEvent> _events = new List<HoverTrackEvent>();
        private readonly List<HoverInputCue> _cues = new List<HoverInputCue>();
        private readonly List<int> _collected = new List<int>();
        private IReadOnlyList<int> _required = Array.Empty<int>();

        public string ModuleType => TypeId;
        public int Version => 2;

        public int RunIndex { get; private set; }
        public int Checkpoints => _required.Count;
        public int Lanes { get; private set; } = DefaultLanes;
        public int Lane { get; private set; } = 2;
        public HoverPose Pose { get; private set; } = HoverPose.Ride;
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float EndZ { get; private set; }
        public bool IsInvulnerable => InvulnRemaining > 0f;
        public float InvulnRemaining { get; private set; }
        public int Passed => _collected.Count;
        public int Misses { get; private set; }
        public int DebrisHits { get; private set; }

        /// <summary>Kept for older readouts: the next shard's lane, or 0 when none remain.</summary>
        public int TargetLane { get; private set; }

        public bool IsRunning { get; private set; }
        public bool IsWon { get; private set; }
        public IReadOnlyList<int> Collected => _collected;
        public IReadOnlyList<int> Required => _required;
        public IReadOnlyList<HoverTrackEvent> Events => _events;
        public IReadOnlyList<HoverInputCue> InputCues => _cues;
        public IPlayerLife Life => _life;

        public event Action<PuzzleOutcome> Finished;
        public event Action<int, int> CheckpointPassed;
        public event Action DebrisHit;
        public event Action ShardCollected;

        public HoverRunModule(int checkpoints, int lanes = 0)
        {
            _required = MakeFallbackSequence(Math.Max(1, checkpoints));
            if (lanes > 0) Lanes = lanes;
        }

        public HoverRunModule(int runIndexZeroBased, IReadOnlyList<int> required, int lanes = 0)
        {
            RunIndex = Math.Max(0, runIndexZeroBased);
            _required = required != null && required.Count > 0 ? required : MakeFallbackSequence(World1HoverConfig.SequenceLengthForRun(RunIndex));
            if (lanes > 0) Lanes = lanes;
        }

        public void Validate(ModuleParams p, IValidationSink sink)
        {
        }

        public void Begin(PuzzleContext ctx)
        {
            if (Lanes <= 0) Lanes = DefaultLanes;
            _life = ctx?.Life;
            Speed = World1HoverConfig.ScrollSpeedForRun(RunIndex);
            Lane = 2;
            Pose = HoverPose.Ride;
            _poseTime = 0f;
            Distance = 0f;
            InvulnRemaining = 0f;
            Misses = 0;
            DebrisHits = 0;
            _collected.Clear();
            _finished = false;
            IsWon = false;
            IsRunning = true;
            BuildTrack();
            RefreshTargetLane();
        }

        public void Tick(float dt)
        {
            if (!IsRunning || _finished) return;
            dt = Math.Max(0f, dt);
            // Never jump a whole hit window in one step (a hitch or a coarse test
            // tick would otherwise skip shards and hazards).
            var maxStep = World1HoverConfig.HitHalfDepth / Math.Max(0.01f, Speed) * 0.5f;
            while (dt > 0f && IsRunning && !_finished)
            {
                var step = Math.Min(dt, maxStep);
                dt -= step;
                Distance += Speed * step;
                if (InvulnRemaining > 0f) InvulnRemaining = Math.Max(0f, InvulnRemaining - step);
                if (Pose != HoverPose.Ride)
                {
                    _poseTime -= step;
                    if (_poseTime <= 0f) Pose = HoverPose.Ride;
                }

                ResolveHits();
                if (_finished) return;
                if (Distance >= EndZ && _collected.Count >= _required.Count)
                {
                    Finish(true);
                    return;
                }
                if (Distance >= EndZ)
                {
                    // A required shard was missed (passed the rider). Not a heart cost; the run fails.
                    Finish(false);
                    return;
                }
            }
        }

        public bool SteerLeft() => Steer(-1);
        public bool SteerRight() => Steer(1);

        public bool Jump()
        {
            if (!IsRunning || _finished) return false;
            Pose = HoverPose.Jump;
            _poseTime = World1HoverConfig.JumpSec;
            return true;
        }

        public bool Duck()
        {
            if (!IsRunning || _finished) return false;
            Pose = HoverPose.Duck;
            _poseTime = World1HoverConfig.DuckSec;
            return true;
        }

        /// <summary>Editor/debug leftover: treat a 1-based lane press as a steer toward that lane.</summary>
        public bool PressLane(int lane)
        {
            if (!IsRunning || _finished) return false;
            if (lane < 1 || lane > Lanes || lane == Lane) return false;
            return lane < Lane ? SteerLeft() : SteerRight();
        }

        public void Abort()
        {
            IsRunning = false;
            _finished = true;
        }

        public HoverTrackEvent NextEventNear(float ahead)
        {
            HoverTrackEvent best = null;
            var min = float.MaxValue;
            for (int i = 0; i < _events.Count; i++)
            {
                var e = _events[i];
                if (e.Consumed) continue;
                var dz = e.Z - Distance;
                if (dz < -World1HoverConfig.HitHalfDepth || dz > ahead) continue;
                if (dz < min) { min = dz; best = e; }
            }

            return best;
        }

        public HoverInputCue NextCue()
        {
            for (int i = 0; i < _cues.Count; i++)
            {
                if (_cues[i].Z - Distance > -0.25f) return _cues[i];
            }

            return null;
        }

        public void ConsumeCue(HoverInputCue cue)
        {
            if (cue != null) _cues.Remove(cue);
        }

        private bool Steer(int delta)
        {
            if (!IsRunning || _finished) return false;
            var next = Lane + delta;
            if (next < 1 || next > Lanes) return false;
            Lane = next;
            return true;
        }

        private void ResolveHits()
        {
            var half = World1HoverConfig.HitHalfDepth;
            for (int i = 0; i < _events.Count; i++)
            {
                var e = _events[i];
                if (e.Consumed) continue;
                var dz = e.Z - Distance;
                if (dz > half) continue;
                if (dz < -half)
                {
                    if (e.Kind == HoverEventKind.Shard) e.Consumed = true; // missed
                    continue;
                }

                if (e.Lane != Lane) continue;

                if (e.Kind == HoverEventKind.Shard)
                {
                    TryCollect(e);
                    continue;
                }

                if (Cleared(e))
                {
                    e.Consumed = true;
                    continue;
                }

                HitDebris(e);
            }
        }

        private bool Cleared(HoverTrackEvent e)
        {
            switch (e.Kind)
            {
                case HoverEventKind.LowObstacle: return Pose == HoverPose.Jump;
                case HoverEventKind.HighObstacle: return Pose == HoverPose.Duck;
                default: return false; // lane-block cannot be jumped or ducked
            }
        }

        private void TryCollect(HoverTrackEvent e)
        {
            var next = _collected.Count < _required.Count ? _required[_collected.Count] : -1;
            if (e.Symbol != next) return; // only the next required shard collects (World 1 has no decoys)
            e.Consumed = true;
            _collected.Add(e.Symbol);
            CheckpointPassed?.Invoke(_collected.Count, _required.Count);
            ShardCollected?.Invoke();
            RefreshTargetLane();
        }

        private void HitDebris(HoverTrackEvent e)
        {
            e.Consumed = true;
            if (IsInvulnerable) return;
            DebrisHits++;
            Misses++;
            if (_life != null)
            {
                // Always one heart, even if the baked pointsPerHeart is not 20.
                var dmg = _life.PointsPerHeart > 0 ? _life.PointsPerHeart : World1HoverConfig.DebrisDamage;
                _life.Damage(dmg);
            }

            InvulnRemaining = World1HoverConfig.InvulnSec;
            DebrisHit?.Invoke();
            if (_life != null && _life.IsDepleted) Finish(false);
        }

        /// <summary>EditMode: replace the track so invuln can expire in open space, or two obstacles can overlap.</summary>
        public void SetEventsForTests(System.Collections.Generic.IEnumerable<HoverTrackEvent> events, float endZ)
        {
            _events.Clear();
            _cues.Clear();
            if (events != null)
            {
                foreach (var e in events) _events.Add(e);
            }

            EndZ = endZ;
            RefreshTargetLane();
        }

        private void Finish(bool won)
        {
            if (_finished) return;
            _finished = true;
            IsRunning = false;
            IsWon = won;
            TargetLane = 0;
            Finished?.Invoke(new PuzzleOutcome { Won = won, Perfect = won && DebrisHits == 0, Misses = Misses });
        }

        private void RefreshTargetLane()
        {
            if (_collected.Count >= _required.Count)
            {
                TargetLane = 0;
                return;
            }

            var need = _required[_collected.Count];
            for (int i = 0; i < _events.Count; i++)
            {
                var e = _events[i];
                if (!e.Consumed && e.Kind == HoverEventKind.Shard && e.Symbol == need)
                {
                    TargetLane = e.Lane;
                    return;
                }
            }

            TargetLane = 0;
        }

        private void BuildTrack()
        {
            _events.Clear();
            _cues.Clear();
            if (World1HoverConfig.UseTestTrack) BuildTestTrack();
            else BuildDefaultTrack();
        }

        /// <summary>Short, scripted, one-verb-at-a-time track for EditMode and PlayMode.</summary>
        private void BuildTestTrack()
        {
            float z = 8f;
            int lane = 2;
            const float gap = 7f;
            for (int i = 0; i < _required.Count; i++)
            {
                // One teaching hazard before most shards (run 1: jump then duck across the two shards).
                var hazardKind = i % 2 == 0 ? HoverEventKind.LowObstacle : HoverEventKind.HighObstacle;
                if (i == 2) hazardKind = HoverEventKind.LaneBlock;
                var hazardLane = lane;
                _events.Add(new HoverTrackEvent { Z = z, Lane = hazardLane, Kind = hazardKind });
                if (hazardKind == HoverEventKind.LowObstacle) _cues.Add(new HoverInputCue { Z = z - 4f, Action = HoverSteer.Jump });
                else if (hazardKind == HoverEventKind.HighObstacle) _cues.Add(new HoverInputCue { Z = z - 4f, Action = HoverSteer.Duck });
                else
                {
                    var escape = hazardLane >= Lanes ? -1 : 1;
                    _cues.Add(new HoverInputCue { Z = z - 4f, Action = escape < 0 ? HoverSteer.Left : HoverSteer.Right });
                    lane = Math.Max(1, Math.Min(Lanes, lane + escape));
                }

                z += gap;
                var shardLane = (i % Lanes) + 1;
                while (shardLane == hazardLane && hazardKind == HoverEventKind.LaneBlock)
                {
                    shardLane = shardLane % Lanes + 1;
                }

                AddSteerCues(ref lane, shardLane, z - 5f);
                _events.Add(new HoverTrackEvent { Z = z, Lane = shardLane, Kind = HoverEventKind.Shard, Symbol = _required[i] });
                lane = shardLane;
                z += gap;
            }

            EndZ = z + 3f;
        }

        private void BuildDefaultTrack()
        {
            float z = 12f;
            int lane = 2;
            int dens = RunIndex; // 0..3
            for (int i = 0; i < _required.Count; i++)
            {
                if (i > 0 || dens == 0)
                {
                    var kind = (i + dens) % 3 == 2 ? HoverEventKind.LaneBlock
                        : (i % 2 == 0 ? HoverEventKind.LowObstacle : HoverEventKind.HighObstacle);
                    _events.Add(new HoverTrackEvent { Z = z, Lane = lane, Kind = kind });
                    if (kind == HoverEventKind.LaneBlock) lane = lane >= Lanes ? 1 : lane + 1;
                    z += 7f - dens * 0.4f;
                }

                var shardLane = ((lane - 1 + (i % 2 == 0 ? 1 : -1) + Lanes) % Lanes) + 1;
                _events.Add(new HoverTrackEvent { Z = z, Lane = shardLane, Kind = HoverEventKind.Shard, Symbol = _required[i] });
                lane = shardLane;
                z += 9f - dens * 0.5f;
            }

            EndZ = z + 6f;
        }

        private void AddSteerCues(ref int fromLane, int toLane, float atZ)
        {
            float z = atZ;
            while (fromLane < toLane)
            {
                _cues.Add(new HoverInputCue { Z = z, Action = HoverSteer.Right });
                fromLane++;
                z += 0.6f;
            }

            while (fromLane > toLane)
            {
                _cues.Add(new HoverInputCue { Z = z, Action = HoverSteer.Left });
                fromLane--;
                z += 0.6f;
            }
        }

        private static int[] MakeFallbackSequence(int n)
        {
            var a = new int[Math.Max(1, n)];
            for (int i = 0; i < a.Length; i++) a[i] = (i % World1HoverConfig.StartingSymbolCount) + 1;
            return a;
        }
    }
}
