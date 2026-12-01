using System;
using System.Collections.Generic;
using AdventureLens.Core.Life;
using NeonRecall.IndieForge;

namespace NeonRecall.Shell.Framework
{
    public enum MemoryPhase
    {
        Idle,
        Watch,
        YourTurn,
        ResolvingMiss,
        ResolvingUnlock,
        Won,
        Lost
    }

    public enum MemoryPressResult
    {
        Ignored,
        Correct,
        PatternComplete,
        Miss
    }

    /// <summary>
    /// Pure C# Gate Drone / memory-pad rules. No MonoBehaviour, no scene refs.
    /// YOUR TURN never advances on its own — callers must Press().
    /// </summary>
    public sealed class MemoryGameCore
    {
        private readonly MemoryGameConfig _config;
        private readonly IPlayerLife _life;
        private readonly List<int> _pattern = new List<int>();
        private readonly List<int> _extensionPool = new List<int> { 3, 9, 2, 8, 4, 6 };

        public MemoryPhase Phase { get; private set; } = MemoryPhase.Idle;
        public int HeroHp { get; private set; }
        public int LocksOpened { get; private set; }
        public int InputIndex { get; private set; }
        public IReadOnlyList<int> Pattern => _pattern;
        public bool IsWaitingForInput => Phase == MemoryPhase.YourTurn;
        public MemoryGameConfig Config => _config;

        /// <summary>The shared hero life when one was given (Step 3); null keeps the old int HP.</summary>
        public IPlayerLife Life => _life;

        public event Action<MemoryPhase> PhaseChanged;
        public event Action<IReadOnlyList<int>, int> WatchStarted; // pattern, lockIndex
        public event Action OnYourTurn;
        public event Action<int, int> CorrectPress; // tile, index
        public event Action<int, int, int> Missed; // expected, actual, hpAfter
        public event Action<int, int> LockOpened; // opened, total
        public event Action Won;
        public event Action Lost;

        public MemoryGameCore(MemoryGameConfig config = null)
            : this(config, null)
        {
        }

        /// <summary>Misses damage <paramref name="life"/>; HeroHp mirrors its points.</summary>
        public MemoryGameCore(MemoryGameConfig config, IPlayerLife life)
        {
            _config = config ?? MemoryGameConfig.CreateMattDefaults();
            _life = life;
            HeroHp = _life != null ? _life.Points : _config.heroMaxHp;
        }

        public void StartEncounter()
        {
            HeroHp = _life != null ? _life.Points : _config.heroMaxHp;
            LocksOpened = 0;
            InputIndex = 0;
            BuildPatternForCurrentLock();
            SetPhase(MemoryPhase.Watch);
            WatchStarted?.Invoke(_pattern, LocksOpened);
        }

        /// <summary>Call when Watch playback visuals finish. Enters YOUR TURN with no timeout.</summary>
        public void FinishWatch()
        {
            if (Phase != MemoryPhase.Watch && Phase != MemoryPhase.ResolvingMiss && Phase != MemoryPhase.ResolvingUnlock)
            {
                // Allow FinishWatch only from Watch; after miss/unlock callers re-enter Watch first.
            }

            if (Phase != MemoryPhase.Watch) return;

            InputIndex = 0;
            SetPhase(MemoryPhase.YourTurn);
            OnYourTurn?.Invoke();
        }

        public MemoryPressResult Press(int button)
        {
            if (Phase != MemoryPhase.YourTurn) return MemoryPressResult.Ignored;
            if (InputIndex < 0 || InputIndex >= _pattern.Count) return MemoryPressResult.Ignored;

            int expected = _pattern[InputIndex];
            if (button != expected)
            {
                ApplyMiss(expected, button);
                return MemoryPressResult.Miss;
            }

            CorrectPress?.Invoke(button, InputIndex);
            InputIndex++;
            if (InputIndex >= _pattern.Count)
            {
                ApplyUnlock();
                return MemoryPressResult.PatternComplete;
            }

            return MemoryPressResult.Correct;
        }

        /// <summary>After miss presentation, replay the same pattern (opened locks unchanged).</summary>
        public void ContinueAfterMiss()
        {
            if (Phase == MemoryPhase.Lost) return;
            if (Phase != MemoryPhase.ResolvingMiss) return;
            InputIndex = 0;
            SetPhase(MemoryPhase.Watch);
            WatchStarted?.Invoke(_pattern, LocksOpened);
        }

        /// <summary>After unlock presentation, start next lock Watch or stay Won.</summary>
        public void ContinueAfterUnlock()
        {
            if (Phase == MemoryPhase.Won) return;
            if (Phase != MemoryPhase.ResolvingUnlock) return;
            BuildPatternForCurrentLock();
            SetPhase(MemoryPhase.Watch);
            WatchStarted?.Invoke(_pattern, LocksOpened);
        }

        /// <summary>Test helper: simulate N frames while YourTurn — phase must not change.</summary>
        public void TickIdle(int frames)
        {
            var before = Phase;
            // Intentionally empty — YOUR TURN has no timer-driven progress.
            for (int i = 0; i < frames; i++) { }
            if (before == MemoryPhase.YourTurn && Phase != MemoryPhase.YourTurn)
            {
                throw new InvalidOperationException("YOUR TURN advanced without Press()");
            }
        }

        private void ApplyMiss(int expected, int actual)
        {
            if (_life != null)
            {
                _life.Damage(Math.Max(0, _config.missDamage));
                HeroHp = _life.Points;
            }
            else
            {
                HeroHp = Math.Max(0, HeroHp - Math.Max(0, _config.missDamage));
            }
            if (_config.missResetsCurrentLock)
            {
                InputIndex = 0;
            }

            Missed?.Invoke(expected, actual, HeroHp);
            if (HeroHp <= 0)
            {
                SetPhase(MemoryPhase.Lost);
                Lost?.Invoke();
                return;
            }

            SetPhase(MemoryPhase.ResolvingMiss);
        }

        private void ApplyUnlock()
        {
            // Opened locks persist by only incrementing; never decrement.
            LocksOpened = Math.Min(_config.lockCount, LocksOpened + 1);
            LockOpened?.Invoke(LocksOpened, _config.lockCount);
            if (LocksOpened >= _config.lockCount)
            {
                SetPhase(MemoryPhase.Won);
                Won?.Invoke();
                return;
            }

            SetPhase(MemoryPhase.ResolvingUnlock);
        }

        private void BuildPatternForCurrentLock()
        {
            int length = _config.PatternLengthForLock(LocksOpened);
            _pattern.Clear();
            var seed = _config.startPattern ?? Array.Empty<int>();
            for (int i = 0; i < length; i++)
            {
                if (i < seed.Length) _pattern.Add(seed[i]);
                else _pattern.Add(_extensionPool[(i - seed.Length) % _extensionPool.Count]);
            }

            InputIndex = 0;
        }

        private void SetPhase(MemoryPhase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }
    }
}
