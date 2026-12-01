using System;
using System.Collections.Generic;
using AdventureLens.Core.Comm;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;
using AdventureLens.Core.Flow;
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
        BattleRequested,
        Lost,
        Done
    }

    /// <summary>
    /// World 1 as plain logic (no Unity objects), so EditMode tests drive the same code the scene runs.
    /// Walks <see cref="World1Sequence"/>: cutscenes wait for a tap; a hover chain plays one hover run and one
    /// comm lock-in (enc lockInEncounterId) per remaining lock-in set, each lock-in unlocking its pad through
    /// the set's own onLockIn; then the battle step hands off to the Adventure_Puzzle scene.
    /// A world-start replay (after a continue) skips encounters already cleared.
    /// </summary>
    public sealed class World1Flow
    {
        private readonly AdventureSession _session;
        private readonly ContentDatabase _db;
        private readonly string _difficultyKey;
        private readonly List<string> _log = new List<string>();
        private EncounterRecord _hover;
        private int _seed = 1;

        public World1Flow(AdventureSession session, string worldIdOrKey = null, string difficultyKey = null)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _db = session.Content;
            _difficultyKey = difficultyKey ?? NeonRecallContent.DifficultyKey;
            var world = _db?.FindWorld(worldIdOrKey) ?? _db?.FindWorld(_db?.header?.startWorldId);
            WorldId = world?.id ?? worldIdOrKey;
            Steps = World1Sequence.Build(_db, WorldId);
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

        /// <summary>The cutscene's last shot was tapped through.</summary>
        public void CompleteCutscene()
        {
            Require(World1FlowState.Cutscene);
            Advance();
        }

        /// <summary>The lock-in's win or lose card was tapped through.</summary>
        public void CompleteLockInOutro()
        {
            Require(World1FlowState.LockInOutro);
            LockInRunner.OutroDone();
            var outcome = LockInRunner.Outcome;
            if (!outcome.Won)
            {
                LostEncounterKey = LockInRunner.Encounter?.key ?? outcome.EncounterId;
                _log.Add("Lost:" + LostEncounterKey);
                SetState(World1FlowState.Lost);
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
                        Chain = new HoverLockInChain(_session.Comm, _hover);
                        if (Chain.IsComplete)
                        {
                            CompleteHover();
                            continue;
                        }

                        StartHoverRun();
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
            var checkpoints = set != null && set.sequenceLength > 0 ? set.sequenceLength : (set?.sequence?.Count ?? 1);
            HoverRun = new HoverRunModule(checkpoints);
            HoverRun.Finished += _ => OnHoverRunFinished();
            LockIn = null;
            LockInRunner = null;
            _log.Add("HoverRun:" + Chain.CurrentSetId);
            // Begin first: it sets the lane count and the first lit lane. The state change makes the screen draw
            // the lanes, so it must see lanes 1..3, never the pre-Begin lane 0.
            HoverRun.Begin(new PuzzleContext
            {
                EncounterId = _hover?.id,
                Params = new ModuleParams(_hover?.moduleParams),
                Rng = new SeededRng(_seed++)
            });
            SetState(World1FlowState.HoverRun);
        }

        private void OnHoverRunFinished()
        {
            Chain.RunWon();
            BeginLockIn();
        }

        private void BeginLockIn()
        {
            var lockIn = _db.FindEncounter(Chain.LockInEncounterId);
            if (lockIn == null) throw new InvalidOperationException($"Lock-in encounter \"{Chain.LockInEncounterId}\" is not in the baked content");
            var set = Chain.CurrentSet;
            var difficulty = _db.FindDifficulty(_difficultyKey);
            LockInRunner = new EncounterRunner(_session, () => NeonRecallLife.CreateForEncounter(_db, _difficultyKey));
            LockInRunner.StateChanged += s =>
            {
                if (s == EncounterRunnerState.Outro) SetState(World1FlowState.LockInOutro);
            };
            _log.Add("LockIn:" + Chain.CurrentSetId);
            LockInRunner.Begin(lockIn.id, life =>
            {
                var setup = CommBoardSetupFactory.FromEncounter(lockIn, null, difficulty, _session.Comm.UnlockedPadList(), set?.sequence);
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
