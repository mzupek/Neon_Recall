using System;
using System.Collections.Generic;
using AdventureLens.Core.Comm;
using AdventureLens.Core.Content;
using AdventureLens.Core.Life;
using AdventureLens.Core.Puzzles.CommBoard;

namespace AdventureLens.Core.Puzzles
{
    /// <summary>
    /// SW10: one encounter, several phases (encounters[].phases[]), run as one module so the runner sees a
    /// single Finished: won after the last phase (onWin fires once), lost the moment any phase is lost.
    /// Every phase shares the encounter's one PlayerLife. Not a lockIn* chain.
    /// </summary>
    public sealed class PhasedModule : IPuzzleModule
    {
        public const string TypeId = "phased";

        private readonly List<IPuzzleModule> _modules;
        private readonly List<EncounterPhaseRecord> _phases;
        private PuzzleContext _ctx;
        private int _misses;
        private int _damage;
        private float _time;
        private bool _finished;
        private bool _perfect = true;

        public string ModuleType => TypeId;
        public int Version => 1;

        public IReadOnlyList<EncounterPhaseRecord> Phases => _phases;
        public IReadOnlyList<IPuzzleModule> Modules => _modules;
        public int PhaseIndex { get; private set; } = -1;
        public IPuzzleModule Current => PhaseIndex >= 0 && PhaseIndex < _modules.Count ? _modules[PhaseIndex] : null;
        public bool IsLastPhase => PhaseIndex == _modules.Count - 1;

        public event Action<PuzzleOutcome> Finished;
        /// <summary>index, module: a phase started (the title swaps its presentation).</summary>
        public event Action<int, IPuzzleModule> PhaseStarted;

        /// <param name="build">Builds phase i's module for the shared life. Called once per phase, up front.</param>
        public PhasedModule(IReadOnlyList<EncounterPhaseRecord> phases, Func<int, EncounterPhaseRecord, IPuzzleModule> build)
        {
            if (phases == null || phases.Count == 0) throw new ArgumentException("a phased encounter needs at least one phase");
            _phases = new List<EncounterPhaseRecord>(phases);
            _modules = new List<IPuzzleModule>();
            for (int i = 0; i < _phases.Count; i++)
            {
                var m = build(i, _phases[i]) ?? throw new InvalidOperationException($"no module for phase {i} ({_phases[i].moduleId})");
                _modules.Add(m);
            }
        }

        public static bool HasPhases(EncounterRecord e) => e?.phases != null && e.phases.Count > 1;

        public void Validate(ModuleParams p, IValidationSink sink) { }

        public void Begin(PuzzleContext ctx)
        {
            _ctx = ctx;
            StartPhase(0);
        }

        private void StartPhase(int i)
        {
            PhaseIndex = i;
            var m = _modules[i];
            m.Finished += OnPhaseFinished;
            PhaseStarted?.Invoke(i, m);
            m.Begin(_ctx);
        }

        private void OnPhaseFinished(PuzzleOutcome o)
        {
            var m = Current;
            if (m != null) m.Finished -= OnPhaseFinished;
            o = o ?? new PuzzleOutcome();
            _misses += o.Misses;
            _damage += o.DamageTaken;
            _time += o.TimeSec;
            _perfect &= o.Perfect;
            if (!o.Won || IsLastPhase)
            {
                Finish(o.Won);
                return;
            }

            StartPhase(PhaseIndex + 1);
        }

        private void Finish(bool won)
        {
            if (_finished) return;
            _finished = true;
            Finished?.Invoke(new PuzzleOutcome { Won = won, Perfect = won && _perfect, Misses = _misses, DamageTaken = _damage, TimeSec = _time });
        }

        public void Tick(float dt) => Current?.Tick(dt);

        public void Abort()
        {
            if (_finished) return;
            _finished = true;
            Current?.Abort();
        }

        /// <summary>
        /// comm_board padSource "unlockedShards": unlocked pads whose shard the player holds; when none are
        /// held yet, every unlocked pad (World 1: the 4 pads unlocked after the hover tutorial).
        /// </summary>
        public static List<int> PadsFor(EncounterPhaseRecord phase, CommState comm)
        {
            var pads = comm != null ? comm.UnlockedPadList() : new List<int> { 1, 2, 3, 4 };
            if (phase?.padSource != "unlockedShards" || comm?.Database == null) return pads;
            var withShards = new List<int>();
            foreach (var i in pads)
            {
                var shard = comm.Database.FindShardOnPad(i);
                if (shard != null && comm.IsShardCollected(shard.id)) withShards.Add(i);
            }

            return withShards.Count > 0 ? withShards : pads;
        }
    }

    /// <summary>
    /// SW10: the drone's HP bar is only a visual of hack progress: full at hack start, 0 at completion,
    /// and a miss never heals it (it follows the best progress seen).
    /// </summary>
    public sealed class DroneHpMeter
    {
        private float _best;

        /// <summary>1 = full, 0 = hacked.</summary>
        public float Fraction => 1f - _best;

        public void Reset() => _best = 0f;

        public float Update(CommBoardModule hack)
        {
            if (hack != null)
            {
                var p = hack.Phase == CommBoardPhase.Won ? 1f : hack.Progress;
                if (p > _best) _best = Math.Min(1f, p);
            }

            return Fraction;
        }
    }
}
