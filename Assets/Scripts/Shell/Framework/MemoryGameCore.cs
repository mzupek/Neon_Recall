using System;
using System.Collections.Generic;
using AdventureLens.Core.Life;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.MemoryPad;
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
    /// Neon Recall's view of the Core memory_pad module (Step 4: the rules now live in
    /// AdventureLens.Core.Puzzles.MemoryPad.MemoryPadModule). Same API and behavior as before.
    /// YOUR TURN never advances on its own; callers must Press().
    /// </summary>
    public sealed class MemoryGameCore
    {
        private readonly MemoryGameConfig _config;
        private readonly MemoryPadModule _module;
        private readonly PuzzleContext _ctx;

        public MemoryPhase Phase => (MemoryPhase)(int)_module.Phase;
        public int HeroHp => _module.HeroHp;
        public int LocksOpened => _module.LocksOpened;
        public int InputIndex => _module.InputIndex;
        public IReadOnlyList<int> Pattern => _module.Pattern;
        public bool IsWaitingForInput => _module.IsWaitingForInput;
        public MemoryGameConfig Config => _config;

        /// <summary>The Core module this wraps (the encounter runner owns it on the Gate Drone path).</summary>
        public MemoryPadModule Module => _module;

        /// <summary>The shared hero life when one was given (Step 3); null keeps the old int HP.</summary>
        public IPlayerLife Life => _module.Life;

        public event Action<MemoryPhase> PhaseChanged;
        public event Action<IReadOnlyList<int>, int> WatchStarted; // pattern, lockIndex
        public event Action OnYourTurn;
        public event Action<int, int> CorrectPress; // tile, index
        public event Action<int, int, int> Missed; // expected, actual, hpAfter
        public event Action<int, int> LockOpened; // opened, total
        public event Action Won;
        public event Action Lost;

        public MemoryGameCore(MemoryGameConfig config = null)
            : this(config, (IPlayerLife)null)
        {
        }

        /// <summary>Misses damage <paramref name="life"/>; HeroHp mirrors its points.</summary>
        public MemoryGameCore(MemoryGameConfig config, IPlayerLife life)
            : this(config ?? MemoryGameConfig.CreateMattDefaults(), new MemoryPadModule(ToSettings(config ?? MemoryGameConfig.CreateMattDefaults()), life))
        {
        }

        /// <summary>Wraps a module the encounter runner owns (it calls Begin when it enters Play).</summary>
        public MemoryGameCore(MemoryGameConfig config, MemoryPadModule module)
        {
            _config = config ?? MemoryGameConfig.CreateMattDefaults();
            _module = module ?? throw new ArgumentNullException(nameof(module));
            _ctx = new PuzzleContext { Life = _module.Life };
            _module.PhaseChanged += p => PhaseChanged?.Invoke((MemoryPhase)(int)p);
            _module.WatchStarted += (pattern, lockIndex) => WatchStarted?.Invoke(pattern, lockIndex);
            _module.OnYourTurn += () => OnYourTurn?.Invoke();
            _module.CorrectPress += (tile, index) => CorrectPress?.Invoke(tile, index);
            _module.Missed += (expected, actual, hp) => Missed?.Invoke(expected, actual, hp);
            _module.LockOpened += (opened, total) => LockOpened?.Invoke(opened, total);
            _module.Won += () => Won?.Invoke();
            _module.Lost += () => Lost?.Invoke();
        }

        /// <summary>Starts play without a runner (tests and tools). The runner calls Module.Begin instead.</summary>
        public void StartEncounter() => _module.Begin(_ctx);

        /// <summary>Call when Watch playback visuals finish. Enters YOUR TURN with no timeout.</summary>
        public void FinishWatch() => _module.FinishWatch();

        /// <summary>Pattern Echo: replay the current lock's pattern from Watch.</summary>
        public bool ReplayWatch() => _module.ReplayWatch();

        public MemoryPressResult Press(int button) => (MemoryPressResult)(int)_module.Press(button);

        /// <summary>After miss presentation, replay the same pattern (opened locks unchanged).</summary>
        public void ContinueAfterMiss() => _module.ContinueAfterMiss();

        /// <summary>After unlock presentation, start next lock Watch or stay Won.</summary>
        public void ContinueAfterUnlock() => _module.ContinueAfterUnlock();

        /// <summary>Test helper: simulate N frames while YourTurn — phase must not change.</summary>
        public void TickIdle(int frames)
        {
            var before = Phase;
            for (int i = 0; i < frames; i++)
            {
                _module.Tick(0f);
            }

            if (before == MemoryPhase.YourTurn && Phase != MemoryPhase.YourTurn)
            {
                throw new InvalidOperationException("YOUR TURN advanced without Press()");
            }
        }

        public static MemoryPadSettings ToSettings(MemoryGameConfig c)
        {
            c = c ?? MemoryGameConfig.CreateMattDefaults();
            return new MemoryPadSettings
            {
                heroMaxHp = c.heroMaxHp,
                missDamage = c.missDamage,
                lockCount = c.lockCount,
                patternLengths = c.patternLengths != null ? (int[])c.patternLengths.Clone() : null,
                startPattern = c.startPattern != null ? (int[])c.startPattern.Clone() : null,
                missResetsCurrentLock = c.missResetsCurrentLock,
                openedLocksPersist = c.openedLocksPersist
            };
        }

        public static MemoryGameConfig FromSettings(MemoryPadSettings s, string sourceNotes, bool usedFallback)
        {
            s = s ?? MemoryPadSettings.CreateDefaults();
            return new MemoryGameConfig
            {
                heroMaxHp = s.heroMaxHp,
                missDamage = s.missDamage,
                lockCount = s.lockCount,
                patternLengths = s.patternLengths != null ? (int[])s.patternLengths.Clone() : new[] { 3, 4, 5 },
                startPattern = s.startPattern != null ? (int[])s.startPattern.Clone() : new[] { 1, 5, 7 },
                missResetsCurrentLock = s.missResetsCurrentLock,
                openedLocksPersist = s.openedLocksPersist,
                usedDefinitionFallback = usedFallback,
                sourceNotes = sourceNotes
            };
        }
    }
}
