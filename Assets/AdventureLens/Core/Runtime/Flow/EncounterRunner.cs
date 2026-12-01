using System;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;
using AdventureLens.Core.Life;
using AdventureLens.Core.Puzzles;

namespace AdventureLens.Core.Flow
{
    public enum EncounterRunnerState
    {
        Idle,
        Brief,
        Intro,
        Ready,
        Play,
        Resolve,
        Outro,
        Effects,
        Return,
        Aborted
    }

    /// <summary>Where the runner sends the player when it is done.</summary>
    public enum EncounterExit
    {
        None,

        /// <summary>Won: Results.</summary>
        Results,

        /// <summary>Lost in Adventure: continue screen (Continue to world start, or Quit to map).</summary>
        ContinueScreen,

        /// <summary>Lost with continuePolicy gameOver: game over.</summary>
        GameOver,

        /// <summary>Paused and quit: back to where the encounter started; no effects fired.</summary>
        Aborted,

        /// <summary>World-start replay of an encounter already won: not refought, no effects fired.</summary>
        Skipped
    }

    /// <summary>The encounter's result (extends the title's EncounterResult; data in, result out).</summary>
    public sealed class EncounterOutcome
    {
        public string EncounterId;
        public bool Won;
        public bool Perfect;
        public int Misses;
        public float TimeSec;
        public int DamageTaken;
        public EncounterExit Exit;
        public EffectRunReport Effects = new EffectRunReport();
    }

    /// <summary>
    /// One runner drives every encounter: Brief, Intro, Ready, Play, Resolve, Outro, Effects, Return.
    /// Player input drives it: the title calls IntroDone, ReadyDone and OutroDone when the player taps
    /// through, and the module reports Finished. Nothing here runs on a timer.
    /// Life refills on Brief; the encounter's own onWin or onLose list runs in Effects (triggers such as
    /// onEncounterWin follow in Step 6). Abort fires no win or lose effects.
    /// </summary>
    public sealed class EncounterRunner
    {
        private readonly AdventureSession _session;
        private readonly Func<IPlayerLife> _createLife;
        private PuzzleOutcome _puzzleOutcome;

        public EncounterRunnerState State { get; private set; } = EncounterRunnerState.Idle;
        public EncounterRecord Encounter { get; private set; }
        public IPuzzleModule Module { get; private set; }
        public PuzzleContext Context { get; private set; }
        public IPlayerLife Life { get; private set; }
        public EncounterOutcome Outcome { get; private set; }
        public AdventureSession Session => _session;

        public event Action<EncounterRunnerState> StateChanged;

        /// <summary>Raised once when the runner reaches Return or Aborted.</summary>
        public event Action<EncounterOutcome> Completed;

        /// <param name="session">Flags, cleared encounters and play mode.</param>
        /// <param name="createLife">Builds the encounter's life at Brief (refilled to the start value).</param>
        public EncounterRunner(AdventureSession session, Func<IPlayerLife> createLife)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _createLife = createLife ?? throw new ArgumentNullException(nameof(createLife));
        }

        /// <summary>
        /// Brief: find the encounter, refill life, build and configure its module.
        /// Returns false when a world-start replay skips an encounter already won.
        /// </summary>
        /// <param name="buildModule">Optional: builds the module for the fresh life (the title may configure it); otherwise the registry builds one.</param>
        public bool Begin(string encounterIdOrKey, Func<IPlayerLife, IPuzzleModule> buildModule = null, int seed = 1)
        {
            if (State != EncounterRunnerState.Idle)
            {
                throw new InvalidOperationException($"Runner already started ({State})");
            }

            Encounter = _session.Content?.FindEncounter(encounterIdOrKey);
            var id = Encounter?.id ?? encounterIdOrKey;
            Outcome = new EncounterOutcome { EncounterId = id };
            SetState(EncounterRunnerState.Brief);

            if (_session.ShouldSkipOnReplay(id))
            {
                _session.EndReplayWindow();
                Outcome.Won = true;
                Outcome.Exit = EncounterExit.Skipped;
                SetState(EncounterRunnerState.Return);
                Completed?.Invoke(Outcome);
                return false;
            }

            _session.EndReplayWindow();
            // Hearts and every comm power refill at encounter start (so also after a continue), never per lock-in.
            Life = _createLife();
            _session.Comm?.RefillPowers();
            Module = buildModule != null ? buildModule(Life) : PuzzleModuleRegistry.Create(Encounter?.moduleId);
            if (Module == null)
            {
                throw new InvalidOperationException($"No puzzle module for encounter \"{id}\"");
            }

            Context = new PuzzleContext
            {
                EncounterId = id,
                Life = Life,
                Params = new ModuleParams(Encounter?.moduleParams),
                Rng = new SeededRng(seed)
            };
            Module.Finished += OnModuleFinished;
            SetState(EncounterRunnerState.Intro);
            return true;
        }

        /// <summary>The VS card and intro comic were tapped through.</summary>
        public void IntroDone()
        {
            Require(EncounterRunnerState.Intro);
            SetState(EncounterRunnerState.Ready);
        }

        /// <summary>READY, SET, HACK finished; the module starts.</summary>
        public void ReadyDone()
        {
            Require(EncounterRunnerState.Ready);
            SetState(EncounterRunnerState.Play);
            Module.Begin(Context);
        }

        public void Tick(float dt)
        {
            if (State == EncounterRunnerState.Play) Module?.Tick(dt);
        }

        /// <summary>The win or lose card (and its cue) was tapped through: run effects and return.</summary>
        public void OutroDone()
        {
            Require(EncounterRunnerState.Outro);
            SetState(EncounterRunnerState.Effects);

            // The encounter's own list first, all through the same queue. Trigger kinds follow in Step 6.
            var runner = new EffectRunner(_session.Flags, _session.Comm);
            Outcome.Effects = runner.Run(Outcome.Won ? Encounter?.onWin : Encounter?.onLose);
            if (Outcome.Won)
            {
                _session.MarkCleared(Outcome.EncounterId);
                Outcome.Exit = EncounterExit.Results;
            }
            else
            {
                Outcome.Exit = _session.Policy == ContinuePolicy.GameOver ? EncounterExit.GameOver : EncounterExit.ContinueScreen;
            }

            SetState(EncounterRunnerState.Return);
            Completed?.Invoke(Outcome);
        }

        /// <summary>Pause and quit: calls the module's Abort and fires no win or lose effects.</summary>
        public void Abort()
        {
            if (State == EncounterRunnerState.Return || State == EncounterRunnerState.Aborted || State == EncounterRunnerState.Idle)
            {
                return;
            }

            Module?.Abort();
            if (Outcome != null) Outcome.Exit = EncounterExit.Aborted;
            SetState(EncounterRunnerState.Aborted);
            Completed?.Invoke(Outcome);
        }

        private void OnModuleFinished(PuzzleOutcome outcome)
        {
            if (State != EncounterRunnerState.Play) return;
            _puzzleOutcome = outcome ?? new PuzzleOutcome();
            SetState(EncounterRunnerState.Resolve);
            // Lose when life reaches 0 or the module reports a loss.
            Outcome.Won = _puzzleOutcome.Won && (Life == null || !Life.IsDepleted);
            Outcome.Perfect = Outcome.Won && _puzzleOutcome.Perfect;
            Outcome.Misses = _puzzleOutcome.Misses;
            Outcome.TimeSec = _puzzleOutcome.TimeSec;
            Outcome.DamageTaken = _puzzleOutcome.DamageTaken;
            SetState(EncounterRunnerState.Outro);
        }

        private void Require(EncounterRunnerState expected)
        {
            if (State != expected)
            {
                throw new InvalidOperationException($"Runner is in {State}, expected {expected}");
            }
        }

        private void SetState(EncounterRunnerState s)
        {
            State = s;
            StateChanged?.Invoke(s);
        }
    }
}
