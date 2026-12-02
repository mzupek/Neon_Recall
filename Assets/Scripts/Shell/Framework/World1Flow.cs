using System;
using System.Collections.Generic;
using AdventureLens.Core.Comm;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;
using AdventureLens.Core.Flow;
using AdventureLens.Core.Life;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.CommBoard;
using NeonRecall.Title;

namespace NeonRecall.Shell.Framework
{
    public enum World1FlowState
    {
        Idle,
        Cutscene,
        HoverRun,
        LockIn,
        LockInOutro,
        GateApproach,
        BattleRequested,
        Lost,
        Done
    }

    /// <summary>
    /// World 1 as plain logic (no Unity objects), so EditMode tests drive the same code the scene runs.
    /// Play order is <see cref="World1Sequence"/>: Intro, Mentor, hover runs 1-4 with lock-ins, Gate
    /// approach, then the Gate. Hearts are shared across the hover encounter (not refilled per lock-in).
    /// </summary>
    public sealed class World1Flow
    {
        private readonly AdventureSession _session;
        private readonly ContentDatabase _db;
        private readonly string _difficultyKey;
        private readonly List<string> _log = new List<string>();
        private EncounterRecord _hover;
        private IPlayerLife _hoverLife;
        private int _seed = 1;

        /// <param name="steps">A subset to play (one map node, or the world intro). Null = the whole World 1 sequence.</param>
        public World1Flow(AdventureSession session, string worldIdOrKey = null, string difficultyKey = null, IReadOnlyList<World1Step> steps = null)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _db = session.Content;
            _difficultyKey = difficultyKey ?? NeonRecallContent.DifficultyKey;
            var world = _db?.FindWorld(worldIdOrKey) ?? _db?.FindWorld(_db?.header?.startWorldId);
            WorldId = world?.id ?? worldIdOrKey;
            Steps = steps ?? World1Sequence.Build(_db, WorldId);
            IsReplay = session.IsWorldStartReplay;
        }

        public string WorldId { get; }
        public bool IsReplay { get; }
        public AdventureSession Session => _session;
        public IReadOnlyList<World1Step> Steps { get; }
        public int StepIndex { get; private set; } = -1;
        public World1Step CurrentStep => StepIndex >= 0 && StepIndex < Steps.Count ? Steps[StepIndex] : null;
        public World1FlowState State { get; private set; } = World1FlowState.Idle;

        /// <summary>Everything played or skipped, in order ("Cutscene:id", "HoverRun:set", "LockIn:set", "Skipped:enc", "Battle:enc").</summary>
        public IReadOnlyList<string> Log => _log;

        public HoverLockInChain Chain { get; private set; }
        public ShardSetRecord CurrentSet => Chain?.CurrentSet;
        public HoverRunModule HoverRun { get; private set; }
        public EncounterRunner LockInRunner { get; private set; }
        public CommBoardModule LockIn { get; private set; }
        public LockInReport LastLockIn { get; private set; }
        public IPlayerLife HoverLife => _hoverLife;
        public bool ApproachShardCollected { get; private set; }

        /// <summary>Pads the last lock-in unlocked (the set's unlocksOn pads and its onLockIn addPad effects).</summary>
        public IReadOnlyList<int> LastPadsUnlocked { get; private set; } = new List<int>();

        /// <summary>The encounter whose loss stopped the flow (State == Lost).</summary>
        public string LostEncounterKey { get; private set; }

        public event Action<World1FlowState> StateChanged;

        public void Start()
        {
            if (State != World1FlowState.Idle) throw new InvalidOperationException("World 1 flow already started");
            StepIndex = -1;
            Advance();
        }

        /// <summary>The cutscene's last shot (and any mentor line slots) was tapped through.</summary>
        public void CompleteCutscene()
        {
            Require(World1FlowState.Cutscene);
            Advance();
        }

        /// <summary>The Gate approach beat finished (the exploration shard is optional).</summary>
        public void CompleteGateApproach()
        {
            Require(World1FlowState.GateApproach);
            Advance();
        }

        public void CollectApproachShard()
        {
            if (State != World1FlowState.GateApproach) return;
            ApproachShardCollected = true;
            _log.Add("ApproachShard");
        }

        /// <summary>The lock-in's win or lose card was tapped through.</summary>
        public void CompleteLockInOutro()
        {
            Require(World1FlowState.LockInOutro);
            LockInRunner.OutroDone();
            var outcome = LockInRunner.Outcome;
            if (!outcome.Won)
            {
                Lose(LockInRunner.Encounter?.key ?? outcome.EncounterId);
                return;
            }

            var before = new HashSet<int>(_session.Comm.UnlockedPadList());
            LastLockIn = Chain.LockInWon();
            var gained = new List<int>();
            foreach (var pad in _session.Comm.UnlockedPadList())
            {
                if (!before.Contains(pad)) gained.Add(pad);
            }

            gained.Sort();
            LastPadsUnlocked = gained;
            if (Chain.IsComplete)
            {
                CompleteHover();
                Advance();
            }
            else
            {
                StartHoverRun();
            }
        }

        private void Advance()
        {
            Chain = null;
            HoverRun = null;
            LockIn = null;
            LockInRunner = null;
            while (++StepIndex < Steps.Count)
            {
                var step = Steps[StepIndex];
                switch (step.Kind)
                {
                    case World1StepKind.Cutscene:
                        _log.Add("Cutscene:" + step.SceneId);
                        SetState(World1FlowState.Cutscene);
                        return;

                    case World1StepKind.HoverChain:
                        if (IsReplay && _session.IsCleared(step.EncounterId))
                        {
                            _log.Add("Skipped:" + step.EncounterId);
                            continue;
                        }

                        // A hover chain is an encounter being played: a later battle is no longer skipped on replay.
                        _session.EndReplayWindow();
                        _hover = _db.FindEncounter(step.EncounterId);
                        _hoverLife = NeonRecallLife.CreateForEncounter(_db, _difficultyKey);
                        Chain = new HoverLockInChain(_session.Comm, _hover);
                        if (Chain.IsComplete)
                        {
                            CompleteHover();
                            continue;
                        }

                        StartHoverRun();
                        return;

                    case World1StepKind.GateApproach:
                        _log.Add("GateApproach");
                        ApproachShardCollected = false;
                        SetState(World1FlowState.GateApproach);
                        return;

                    case World1StepKind.Battle:
                        _log.Add("Battle:" + step.EncounterId);
                        SetState(World1FlowState.BattleRequested);
                        return;
                }
            }

            SetState(World1FlowState.Done);
        }

        private void StartHoverRun()
        {
            var set = Chain.CurrentSet;
            var runIndex = CurrentRunIndex();
            var required = World1HoverConfig.RequiredSymbolsForRun(runIndex, set?.sequence);
            HoverRun = new HoverRunModule(runIndex, required);
            HoverRun.Finished += _ => OnHoverRunFinished();
            LockIn = null;
            LockInRunner = null;
            _log.Add("HoverRun:" + Chain.CurrentSetId);
            HoverRun.Begin(new PuzzleContext
            {
                EncounterId = _hover?.id,
                Life = _hoverLife,
                Params = new ModuleParams(_hover?.moduleParams),
                Rng = new SeededRng(_seed++)
            });
            SetState(World1FlowState.HoverRun);
        }

        private int CurrentRunIndex()
        {
            var all = Chain?.Hover?.lockInSetIds;
            var id = Chain?.CurrentSetId;
            if (all == null || id == null) return 0;
            var i = all.IndexOf(id);
            return i >= 0 ? i : 0;
        }

        private void OnHoverRunFinished()
        {
            if (HoverRun == null || !HoverRun.IsWon)
            {
                Lose(_hover?.key ?? _hover?.id);
                return;
            }

            Chain.RunWon();
            BeginLockIn();
        }

        private void BeginLockIn()
        {
            var lockIn = _db.FindEncounter(Chain.LockInEncounterId);
            if (lockIn == null) throw new InvalidOperationException($"Lock-in encounter \"{Chain.LockInEncounterId}\" is not in the baked content");
            var difficulty = _db.FindDifficulty(_difficultyKey);
            var collected = new List<int>(HoverRun.Collected);
            // Same life for every lock-in in this hover encounter; do not refill mid-chain.
            LockInRunner = new EncounterRunner(_session, () => _hoverLife);
            LockInRunner.StateChanged += s =>
            {
                if (s == EncounterRunnerState.Outro) SetState(World1FlowState.LockInOutro);
            };
            _log.Add("LockIn:" + Chain.CurrentSetId);
            LockInRunner.Begin(lockIn.id, life =>
            {
                var setup = CommBoardSetupFactory.FromEncounter(lockIn, null, difficulty, _session.Comm.UnlockedPadList(), collected);
                setup.Pattern = null;
                setup.BaseSequence = collected;
                if (setup.Settings == null) setup.Settings = CommBoardSettings.CreateDefaults();
                setup.Settings.sequenceLengths = new[] { Math.Max(1, collected.Count) };
                setup.Settings.missSpendsLife = false;
                setup.Settings.retryAttempts = 1;
                LockIn = new CommBoardModule(setup, life);
                return LockIn;
            }, _seed++);
            SetState(World1FlowState.LockIn);
            LockInRunner.IntroDone();
            LockInRunner.ReadyDone();
        }

        private void CompleteHover()
        {
            if (_hover == null) return;
            new EffectRunner(_session.Flags, _session.Comm).Run(_hover.onWin);
            _session.MarkCleared(_hover.id);
            _log.Add("Cleared:" + _hover.id);
        }

        private void Lose(string key)
        {
            LostEncounterKey = key;
            _log.Add("Lost:" + LostEncounterKey);
            SetState(World1FlowState.Lost);
        }

        private void Require(World1FlowState s)
        {
            if (State != s) throw new InvalidOperationException($"World 1 flow is {State}, expected {s}");
        }

        private void SetState(World1FlowState s)
        {
            State = s;
            StateChanged?.Invoke(s);
        }
    }
}
