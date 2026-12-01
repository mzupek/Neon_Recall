using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Life;

namespace AdventureLens.Core.Puzzles.CommBoard
{
    public enum CommBoardPhase
    {
        Idle,
        Watch,
        YourTurn,
        ResolvingMiss,
        ResolvingRound,
        Won,
        Lost
    }

    public enum CommPressResult
    {
        Ignored,
        Correct,
        RoundComplete,
        Miss
    }

    /// <summary>What a comm_board needs besides its params: the pattern, the pads, and the set's sequence.</summary>
    public sealed class CommBoardSetup
    {
        public CommBoardSettings Settings = CommBoardSettings.CreateDefaults();
        /// <summary>Encounter.pattern or a phase's pattern. Null = randomized rounds from sequenceLengths.</summary>
        public CommPatternRecord Pattern;
        /// <summary>Unlocked pads, 1-based. Null = 1..Settings.padCount.</summary>
        public IReadOnlyList<int> Pads;
        /// <summary>Lock-in set sequence (hover handoff); wins over roundsSpec for authored rounds.</summary>
        public IReadOnlyList<int> BaseSequence;
    }

    /// <summary>
    /// comm_board: a Simon board with no enemy and no HP bar. Each round plays a sequence, then the player
    /// taps it back (normal) or backwards (reverse). Play advances only on taps and the title's
    /// FinishWatch/Continue calls; there is no timer and no mid-sequence attempt cap unless retryAttempts is set.
    /// A miss spends player life (missDamage) through the shared PlayerLife and asks the title for static feedback.
    /// </summary>
    public sealed class CommBoardModule : IPuzzleModule
    {
        public const string TypeId = "comm_board";
        public const int ModuleVersion = 1;

        private CommBoardSetup _setup;
        private List<CommRound> _rounds = new List<CommRound>();
        private IPlayerLife _life;
        private bool _finished;
        private bool _aborted;
        private float _time;
        private int _misses;
        private int _roundMisses;
        private int _damageTaken;

        public string ModuleType => TypeId;
        public int Version => ModuleVersion;

        public CommBoardPhase Phase { get; private set; } = CommBoardPhase.Idle;
        public int RoundIndex { get; private set; }
        public int InputIndex { get; private set; }
        public int Misses => _misses;
        public IReadOnlyList<CommRound> Rounds => _rounds;
        public CommRound CurrentRound => RoundIndex >= 0 && RoundIndex < _rounds.Count ? _rounds[RoundIndex] : null;
        public int RoundsCompleted { get; private set; }
        public int TotalRounds => _rounds.Count;
        public IReadOnlyList<int> Pads => _setup?.Pads;
        public CommBoardSettings Settings => _setup?.Settings;
        public IPlayerLife Life => _life;
        public bool IsWaitingForInput => Phase == CommBoardPhase.YourTurn;

        /// <summary>Hack progress, 0 at start and 1 when the last round is tapped back (drives a drone HP visual).</summary>
        public float Progress
        {
            get
            {
                var total = 0;
                foreach (var r in _rounds) total += r.Expected.Count;
                if (total == 0) return 0f;
                var done = 0;
                for (var i = 0; i < RoundsCompleted && i < _rounds.Count; i++) done += _rounds[i].Expected.Count;
                return Math.Min(1f, done / (float)total);
            }
        }

        public event Action<PuzzleOutcome> Finished;
        public event Action<CommBoardPhase> PhaseChanged;
        /// <summary>playback pads, round index (0-based), variation.</summary>
        public event Action<IReadOnlyList<int>, int, string> WatchStarted;
        public event Action OnYourTurn;
        public event Action<int, int> CorrectPress; // pad, index
        /// <summary>expected, actual, life points after. The title plays settings.missFeedback (static).</summary>
        public event Action<int, int, int> Missed;
        public event Action<int, int> RoundCompleted; // completed, total
        public event Action Won;
        /// <summary>Pattern Echo replayed this round (0-based index).</summary>
        public event Action<int> EchoUsed;
        public event Action Lost;

        public CommBoardModule()
        {
        }

        public CommBoardModule(CommBoardSetup setup, IPlayerLife life)
        {
            Configure(setup, life);
        }

        public void Configure(CommBoardSetup setup, IPlayerLife life)
        {
            _setup = setup ?? new CommBoardSetup();
            _setup.Settings = _setup.Settings ?? CommBoardSettings.CreateDefaults();
            if (_setup.Pads == null || _setup.Pads.Count == 0)
            {
                var pads = new List<int>();
                for (var i = 1; i <= _setup.Settings.padCount; i++) pads.Add(i);
                _setup.Pads = pads;
            }

            _life = life;
        }

        public void Validate(ModuleParams p, IValidationSink sink) => CommBoardSettings.FromParams(p, sink);

        public void Begin(PuzzleContext ctx)
        {
            if (_setup == null)
            {
                var problems = new ValidationList();
                var settings = CommBoardSettings.FromParams(ctx?.Params, problems);
                if (!problems.Ok) throw new InvalidOperationException("comm_board params are invalid: " + string.Join("; ", problems.Errors));
                Configure(new CommBoardSetup { Settings = settings }, ctx?.Life);
            }
            else if (_life == null && ctx?.Life != null)
            {
                _life = ctx.Life;
            }

            _rounds = CommPattern.Build(_setup.Pattern, _setup.BaseSequence, _setup.Pads, _setup.Settings, ctx?.Rng ?? new SeededRng(1));
            _finished = false;
            _aborted = false;
            _time = 0f;
            _misses = 0;
            _roundMisses = 0;
            _damageTaken = 0;
            RoundIndex = 0;
            RoundsCompleted = 0;
            InputIndex = 0;
            StartWatch();
        }

        public void Tick(float dt)
        {
            if (Phase != CommBoardPhase.Idle && !_finished && !_aborted) _time += Math.Max(0f, dt);
        }

        public void Abort()
        {
            if (_finished) return;
            _aborted = true;
            SetPhase(CommBoardPhase.Idle);
        }

        /// <summary>The title finished showing the playback. YOUR TURN has no timeout.</summary>
        public void FinishWatch()
        {
            if (Phase != CommBoardPhase.Watch) return;
            InputIndex = 0;
            SetPhase(CommBoardPhase.YourTurn);
            OnYourTurn?.Invoke();
        }

        public CommPressResult Press(int pad)
        {
            if (_aborted || Phase != CommBoardPhase.YourTurn) return CommPressResult.Ignored;
            var round = CurrentRound;
            if (round == null || InputIndex >= round.Expected.Count) return CommPressResult.Ignored;
            if (!ContainsPad(pad)) return CommPressResult.Ignored; // locked or missing pad: not a miss

            var expected = round.Expected[InputIndex];
            if (pad != expected)
            {
                ApplyMiss(expected, pad);
                return CommPressResult.Miss;
            }

            CorrectPress?.Invoke(pad, InputIndex);
            InputIndex++;
            if (InputIndex >= round.Expected.Count)
            {
                CompleteRound();
                return CommPressResult.RoundComplete;
            }

            return CommPressResult.Correct;
        }

        /// <summary>
        /// Pattern Echo (SW7): during YOUR TURN, play the current round again from its first step.
        /// Partial input is discarded; no miss, no damage, the attempt count is untouched.
        /// The caller spends the charge (CommState.TryEcho).
        /// </summary>
        public bool ReplayWatch()
        {
            if (_aborted || Phase != CommBoardPhase.YourTurn) return false;
            EchoUsed?.Invoke(RoundIndex);
            StartWatch();
            return true;
        }

        /// <summary>After the miss feedback: the same round plays again from its first step.</summary>
        public void ContinueAfterMiss()
        {
            if (Phase != CommBoardPhase.ResolvingMiss) return;
            StartWatch();
        }

        /// <summary>After the round-complete beat: the next round's playback.</summary>
        public void ContinueAfterRound()
        {
            if (Phase != CommBoardPhase.ResolvingRound) return;
            RoundIndex++;
            _roundMisses = 0;
            StartWatch();
        }

        private bool ContainsPad(int pad)
        {
            var pads = _setup.Pads;
            for (var i = 0; i < pads.Count; i++)
            {
                if (pads[i] == pad) return true;
            }

            return false;
        }

        private void StartWatch()
        {
            InputIndex = 0;
            SetPhase(CommBoardPhase.Watch);
            var round = CurrentRound;
            WatchStarted?.Invoke(round.Playback, RoundIndex, round.Variation);
        }

        private void ApplyMiss(int expected, int actual)
        {
            _misses++;
            _roundMisses++;
            var s = _setup.Settings;
            if (s.missSpendsLife && _life != null)
            {
                _damageTaken += _life.Damage(Math.Max(0, s.missDamage));
            }

            InputIndex = 0;
            Missed?.Invoke(expected, actual, _life?.Points ?? 0);
            var outOfTries = s.retryAttempts > 0 && _roundMisses >= s.retryAttempts;
            if ((_life != null && _life.IsDepleted) || outOfTries)
            {
                SetPhase(CommBoardPhase.Lost);
                Lost?.Invoke();
                RaiseFinished(false);
                return;
            }

            SetPhase(CommBoardPhase.ResolvingMiss);
        }

        private void CompleteRound()
        {
            RoundsCompleted = Math.Min(_rounds.Count, RoundsCompleted + 1);
            RoundCompleted?.Invoke(RoundsCompleted, _rounds.Count);
            if (RoundsCompleted >= _rounds.Count)
            {
                SetPhase(CommBoardPhase.Won);
                Won?.Invoke();
                RaiseFinished(true);
                return;
            }

            SetPhase(CommBoardPhase.ResolvingRound);
        }

        private void RaiseFinished(bool won)
        {
            if (_finished) return;
            _finished = true;
            Finished?.Invoke(new PuzzleOutcome
            {
                Won = won,
                Perfect = won && _misses == 0,
                Misses = _misses,
                TimeSec = _time,
                DamageTaken = _damageTaken
            });
        }

        private void SetPhase(CommBoardPhase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }
    }
}
