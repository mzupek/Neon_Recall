using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Life;

namespace AdventureLens.Core.Puzzles
{
    /// <summary>
    /// One puzzle type (memory_pad, later safe_tile_grid, dice_roll ...). Modules never own life,
    /// music or scene changes: they damage <see cref="PuzzleContext.Life"/> and report a
    /// <see cref="PuzzleOutcome"/> to the encounter runner.
    /// </summary>
    public interface IPuzzleModule
    {
        /// <summary>Forge moduleId, e.g. "memory_pad".</summary>
        string ModuleType { get; }

        /// <summary>Module version the params were written for.</summary>
        int Version { get; }

        /// <summary>Called by the importer, so a typo in the brief fails at import, not mid-battle.</summary>
        void Validate(ModuleParams p, IValidationSink sink);

        /// <summary>Starts play. Called once by the runner when it enters Play.</summary>
        void Begin(PuzzleContext ctx);

        /// <summary>Driven by the runner. No coroutine timelines; play advances only on input and the module's own rules.</summary>
        void Tick(float dt);

        /// <summary>Raised once, when the module is won or lost.</summary>
        event Action<PuzzleOutcome> Finished;

        /// <summary>Stops play without an outcome (pause and quit).</summary>
        void Abort();
    }

    /// <summary>What a module reports when it finishes.</summary>
    public sealed class PuzzleOutcome
    {
        public bool Won;
        public bool Perfect;
        public int Misses;
        public float TimeSec;
        public int DamageTaken;
    }

    /// <summary>Everything a module gets from the runner.</summary>
    public sealed class PuzzleContext
    {
        public ModuleParams Params = new ModuleParams();
        public DifficultyProfileRecord Difficulty;
        public IRng Rng = new SeededRng(1);
        public IPlayerLife Life;
        public string EncounterId;
    }

    /// <summary>Receives import or validation problems with a JSON-ish path.</summary>
    public interface IValidationSink
    {
        void Error(string path, string message);
        void Warn(string path, string message);
    }

    /// <summary>Collects validation messages in lists (tests and runtime checks).</summary>
    public sealed class ValidationList : IValidationSink
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();

        public bool Ok => Errors.Count == 0;

        public void Error(string path, string message) => Errors.Add(path + ": " + message);

        public void Warn(string path, string message) => Warnings.Add(path + ": " + message);
    }

    /// <summary>Repeatable randomness, seeded per encounter so runs repeat in tests.</summary>
    public interface IRng
    {
        /// <summary>Whole number in [minInclusive, maxExclusive).</summary>
        int Range(int minInclusive, int maxExclusive);
    }

    public sealed class SeededRng : IRng
    {
        private readonly Random _random;

        public SeededRng(int seed) => _random = new Random(seed);

        public int Range(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);
    }

    /// <summary>
    /// Flat number, bool and string params for a module, baked from the encounter's Forge tuning profile.
    /// </summary>
    public sealed class ModuleParams
    {
        private readonly Dictionary<string, TuningParam> _byKey = new Dictionary<string, TuningParam>(StringComparer.Ordinal);

        public ModuleParams()
        {
        }

        public ModuleParams(IEnumerable<TuningParam> source)
        {
            if (source == null)
            {
                return;
            }

            foreach (var p in source)
            {
                if (p != null && !string.IsNullOrEmpty(p.key))
                {
                    _byKey[p.key] = p;
                }
            }
        }

        public IEnumerable<string> Keys => _byKey.Keys;

        public int Count => _byKey.Count;

        public bool Has(string key) => key != null && _byKey.ContainsKey(key);

        public TuningParam Get(string key) => key != null && _byKey.TryGetValue(key, out var p) ? p : null;

        public ModuleParams Set(string key, double number)
        {
            _byKey[key] = new TuningParam { key = key, kind = TuningParamKind.Number, numberValue = number };
            return this;
        }

        public ModuleParams Set(string key, bool value)
        {
            _byKey[key] = new TuningParam { key = key, kind = TuningParamKind.Bool, boolValue = value };
            return this;
        }

        public ModuleParams Set(string key, string value)
        {
            _byKey[key] = new TuningParam { key = key, kind = TuningParamKind.String, stringValue = value };
            return this;
        }

        public ModuleParams SetList(string key, params int[] values)
        {
            var p = new TuningParam { key = key, kind = TuningParamKind.NumberList };
            foreach (var v in values) p.numberList.Add(v);
            _byKey[key] = p;
            return this;
        }

        /// <summary>A whole-number list param (NumberList with whole values).</summary>
        public bool TryGetIntList(string key, out int[] values)
        {
            var p = Get(key);
            values = null;
            if (p == null || p.kind != TuningParamKind.NumberList || p.numberList == null) return false;
            var list = new int[p.numberList.Count];
            for (var i = 0; i < list.Length; i++)
            {
                var n = p.numberList[i];
                if (Math.Abs(n - Math.Round(n)) > 1e-9) return false;
                list[i] = (int)Math.Round(n);
            }

            values = list;
            return true;
        }

        public bool TryGetNumber(string key, out double value)
        {
            var p = Get(key);
            if (p != null && p.kind == TuningParamKind.Number)
            {
                value = p.numberValue;
                return true;
            }

            value = 0;
            return false;
        }

        public bool TryGetInt(string key, out int value)
        {
            if (TryGetNumber(key, out var n) && Math.Abs(n - Math.Round(n)) < 1e-9)
            {
                value = (int)Math.Round(n);
                return true;
            }

            value = 0;
            return false;
        }

        public bool TryGetBool(string key, out bool value)
        {
            var p = Get(key);
            if (p != null && p.kind == TuningParamKind.Bool)
            {
                value = p.boolValue;
                return true;
            }

            value = false;
            return false;
        }

        public bool TryGetString(string key, out string value)
        {
            var p = Get(key);
            if (p != null && p.kind == TuningParamKind.String)
            {
                value = p.stringValue;
                return true;
            }

            value = null;
            return false;
        }

        public List<TuningParam> ToList() => new List<TuningParam>(_byKey.Values);
    }

    /// <summary>Module types Core knows how to build and validate.</summary>
    public static class PuzzleModuleRegistry
    {
        private static readonly Dictionary<string, Func<IPuzzleModule>> Factories =
            new Dictionary<string, Func<IPuzzleModule>>(StringComparer.Ordinal);

        static PuzzleModuleRegistry()
        {
            RegisterDefaults();
        }

        public static void Register(string moduleType, Func<IPuzzleModule> factory)
        {
            if (string.IsNullOrEmpty(moduleType) || factory == null)
            {
                return;
            }

            Factories[moduleType] = factory;
        }

        public static bool IsRegistered(string moduleType) => moduleType != null && Factories.ContainsKey(moduleType);

        public static bool TryCreate(string moduleType, out IPuzzleModule module)
        {
            if (moduleType != null && Factories.TryGetValue(moduleType, out var f))
            {
                module = f();
                return module != null;
            }

            module = null;
            return false;
        }

        /// <summary>Unknown module types fail loudly. There is no silent stub.</summary>
        public static IPuzzleModule Create(string moduleType)
        {
            if (TryCreate(moduleType, out var module))
            {
                return module;
            }

            throw new InvalidOperationException($"No puzzle module registered for \"{moduleType}\"");
        }

        public static void ResetForTests()
        {
            Factories.Clear();
            RegisterDefaults();
        }

        private static void RegisterDefaults()
        {
            Register(MemoryPad.MemoryPadModule.TypeId, () => new MemoryPad.MemoryPadModule());
            Register(CommBoard.CommBoardModule.TypeId, () => new CommBoard.CommBoardModule());
        }
    }
}
