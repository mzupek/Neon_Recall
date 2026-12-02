using System;
using System.Collections.Generic;
using AdventureLens.Core.Life;

namespace AdventureLens.Core.Puzzles.MemoryPad
{
    public enum MemoryPadPhase
    {
        Idle,
        Watch,
        YourTurn,
        ResolvingMiss,
        ResolvingUnlock,
        Won,
        Lost
    }

    public enum MemoryPadPressResult
    {
        Ignored,
        Correct,
        PatternComplete,
        Miss
    }

    /// <summary>
    /// memory_pad (Gate Drone Simon Says), extracted from Neon Recall's MemoryGameCore.
    /// Pure C#: no MonoBehaviour and no scene refs. YOUR TURN never advances on its own; callers Press().
    /// A miss damages the shared PlayerLife; opened locks stay open.
    /// </summary>
    public sealed class MemoryPadModule : IPuzzleModule
    {
        public const string TypeId = "memory_pad";
        public const int ModuleVersion = 1;

        private readonly List<int> _pattern = new List<int>();
        private readonly List<int> _extensionPool = new List<int> { 3, 9, 2, 8, 4, 6 };
        private MemoryPadSettings _settings;
        private IPlayerLife _life;
        private bool _finished;
        private bool _aborted;
        private float _time;
        private int _misses;
        private int _damageTaken;

        public string ModuleType => TypeId;
        public int Version => ModuleVersion;

        public MemoryPadPhase Phase { get; private set; } = MemoryPadPhase.Idle;
        public int HeroHp { get; private set; }
        public int LocksOpened { get; private set; }
        public int InputIndex { get; private set; }
        public int Misses => _misses;
        public IReadOnlyList<int> Pattern => _pattern;
        public bool IsWaitingForInput => Phase == MemoryPadPhase.YourTurn;
        public MemoryPadSettings Settings => _settings;
        public IPlayerLife Life => _life;
        public bool IsAborted => _aborted;

        public event Action<PuzzleOutcome> Finished;
        public event Action<MemoryPadPhase> PhaseChanged;
        public event Action<IReadOnlyList<int>, int> WatchStarted; // pattern, lockIndex
        public event Action OnYourTurn;
        public event Action<int, int> CorrectPress; // tile, index
        public event Action<int, int, int> Missed; // expected, actual, hpAfter
        public event Action<int, int> LockOpened; // opened, total
        public event Action Won;
        public event Action Lost;

        public MemoryPadModule()
        {
        }

        /// <summary>Pre-configured rules (skips reading ctx.Params at Begin).</summary>
        public MemoryPadModule(MemoryPadSettings settings, IPlayerLife life)
        {
            Configure(settings, life);
        }

        public void Configure(MemoryPadSettings settings, IPlayerLife life)
        {
            _settings = settings ?? MemoryPadSettings.CreateDefaults();
            _life = life;
            HeroHp = _life != null ? _life.Points : _settings.heroMaxHp;
        }

        public void Validate(ModuleParams p, IValidationSink sink)
        {
            MemoryPadSettings.FromParams(p, sink);
        }

        public void Begin(PuzzleContext ctx)
        {
            if (_settings == null)
            {
                var problems = new ValidationList();
                var settings = MemoryPadSettings.FromParams(ctx?.Params, problems);
                if (!problems.Ok)
                {
                    throw new InvalidOperationException("memory_pad params are invalid: " + string.Join("; ", problems.Errors));
                }

                Configure(settings, ctx?.Life);
            }
            else if (ctx?.Life != null && _life == null)
            {
                Configure(_settings, ctx.Life);
            }

            _finished = false;
            _aborted = false;
            _time = 0f;
            _misses = 0;
            _damageTaken = 0;
            HeroHp = _life != null ? _life.Points : _settings.heroMaxHp;
            LocksOpened = 0;
            InputIndex = 0;
            BuildPatternForCurrentLock();
            SetPhase(MemoryPadPhase.Watch);
            WatchStarted?.Invoke(_pattern, LocksOpened);
        }

        public void Tick(float dt)
        {
            if (Phase != MemoryPadPhase.Idle && !_finished && !_aborted)
            {
                _time += Math.Max(0f, dt);
            }
        }

        public void Abort()
        {
            if (_finished) return;
            _aborted = true;
            SetPhase(MemoryPadPhase.Idle);
        }

        /// <summary>Call when Watch playback visuals finish. Enters YOUR TURN with no timeout.</summary>
        public void FinishWatch()
        {
            if (Phase != MemoryPadPhase.Watch) return;
            InputIndex = 0;
            SetPhase(MemoryPadPhase.YourTurn);
            OnYourTurn?.Invoke();
        }

        /// <summary>Pattern Echo: replay the current lock's pattern from Watch (no miss, no damage).</summary>
        public bool ReplayWatch()
        {
            if (Phase != MemoryPadPhase.YourTurn) return false;
            InputIndex = 0;
            SetPhase(MemoryPadPhase.Watch);
            WatchStarted?.Invoke(_pattern, LocksOpened);
            return true;
        }

        public MemoryPadPressResult Press(int button)
        {
            if (_aborted || Phase != MemoryPadPhase.YourTurn) return MemoryPadPressResult.Ignored;
            if (InputIndex < 0 || InputIndex >= _pattern.Count) return MemoryPadPressResult.Ignored;

            var expected = _pattern[InputIndex];
            if (button != expected)
            {
                ApplyMiss(expected, button);
                return MemoryPadPressResult.Miss;
            }

            CorrectPress?.Invoke(button, InputIndex);
            InputIndex++;
            if (InputIndex >= _pattern.Count)
            {
                ApplyUnlock();
                return MemoryPadPressResult.PatternComplete;
            }

            return MemoryPadPressResult.Correct;
        }

        /// <summary>
        /// SW10 drone attack (extendPattern / patternSwap): replace this lock's pattern before its playback.
        /// Only during Watch. A miss replays the attacked pattern.
        /// </summary>
        public bool ReplacePattern(IReadOnlyList<int> pattern)
        {
            if (Phase != MemoryPadPhase.Watch || pattern == null || pattern.Count == 0) return false;
            _pattern.Clear();
            _pattern.AddRange(pattern);
            return true;
        }

        /// <summary>SW10 damage attack: the drone hits player life. 0 life loses like a miss would.</summary>
        public int ApplyAttackDamage(int amount)
        {
            if (_finished || _aborted || amount <= 0 || Phase == MemoryPadPhase.Idle) return 0;
            int dealt;
            if (_life != null)
            {
                dealt = _life.Damage(amount);
                HeroHp = _life.Points;
            }
            else
            {
                var before = HeroHp;
                HeroHp = Math.Max(0, HeroHp - amount);
                dealt = before - HeroHp;
            }

            _damageTaken += dealt;
            if (HeroHp <= 0)
            {
                SetPhase(MemoryPadPhase.Lost);
                Lost?.Invoke();
                RaiseFinished(false);
            }

            return dealt;
        }

        /// <summary>After miss presentation, replay the same pattern (opened locks unchanged).</summary>
        public void ContinueAfterMiss()
        {
            if (Phase != MemoryPadPhase.ResolvingMiss) return;
            InputIndex = 0;
            SetPhase(MemoryPadPhase.Watch);
            WatchStarted?.Invoke(_pattern, LocksOpened);
        }

        /// <summary>After unlock presentation, start the next lock's Watch.</summary>
        public void ContinueAfterUnlock()
        {
            if (Phase != MemoryPadPhase.ResolvingUnlock) return;
            BuildPatternForCurrentLock();
            SetPhase(MemoryPadPhase.Watch);
            WatchStarted?.Invoke(_pattern, LocksOpened);
        }

        private void ApplyMiss(int expected, int actual)
        {
            var dmg = Math.Max(0, _settings.missDamage);
            _misses++;
            if (_life != null)
            {
                _damageTaken += _life.Damage(dmg);
                HeroHp = _life.Points;
            }
            else
            {
                var before = HeroHp;
                HeroHp = Math.Max(0, HeroHp - dmg);
                _damageTaken += before - HeroHp;
            }

            if (_settings.missResetsCurrentLock)
            {
                InputIndex = 0;
            }

            Missed?.Invoke(expected, actual, HeroHp);
            if (HeroHp <= 0)
            {
                SetPhase(MemoryPadPhase.Lost);
                Lost?.Invoke();
                RaiseFinished(false);
                return;
            }

            SetPhase(MemoryPadPhase.ResolvingMiss);
        }

        private void ApplyUnlock()
        {
            // Opened locks persist by only incrementing; never decrement.
            LocksOpened = Math.Min(_settings.lockCount, LocksOpened + 1);
            LockOpened?.Invoke(LocksOpened, _settings.lockCount);
            if (LocksOpened >= _settings.lockCount)
            {
                SetPhase(MemoryPadPhase.Won);
                Won?.Invoke();
                RaiseFinished(true);
                return;
            }

            SetPhase(MemoryPadPhase.ResolvingUnlock);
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

        private void BuildPatternForCurrentLock()
        {
            var length = _settings.PatternLengthForLock(LocksOpened);
            _pattern.Clear();
            var seed = _settings.startPattern ?? Array.Empty<int>();
            for (var i = 0; i < length; i++)
            {
                if (i < seed.Length) _pattern.Add(seed[i]);
                else _pattern.Add(_extensionPool[(i - seed.Length) % _extensionPool.Count]);
            }

            InputIndex = 0;
        }

        private void SetPhase(MemoryPadPhase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }
    }
}
