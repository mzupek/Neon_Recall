using System;
using System.Collections.Generic;
using NeonRecall.IndieForge;

namespace NeonRecall.Shell.Framework
{
    public sealed class EncounterConfig
    {
        public string EncounterId = "enc-gate-drone";
        public string TypeId = "battle";
        public string ModuleId = "memory_pad";
        public string EnemyId = "char-gate-drone";
        public string HeroId = "char-hero";
        public string PresentationRef;
        public MemoryGameConfig Memory;
        public GameDefinitionEncounter Source;

        public static EncounterConfig FromDefinition(GameDefinitionLoader loader)
        {
            var enc = loader.GetOrSynthesizeGateDroneEncounter();
            return new EncounterConfig
            {
                EncounterId = enc.id,
                TypeId = string.IsNullOrEmpty(enc.typeId) ? "battle" : enc.typeId,
                ModuleId = string.IsNullOrEmpty(enc.moduleId) ? "memory_pad" : enc.moduleId,
                EnemyId = enc.enemyId,
                HeroId = enc.heroId,
                PresentationRef = enc.presentationRef,
                Memory = loader.MemoryConfig,
                Source = enc
            };
        }
    }

    public sealed class RewardBundle
    {
        public readonly List<string> ItemIds = new List<string>();
        public readonly List<string> Flags = new List<string>();
        public readonly List<string> Unlocks = new List<string>();
        public int Score;
    }

    public sealed class EncounterResult
    {
        public bool Won;
        public RewardBundle Rewards = new RewardBundle();
        public string NextRouteHint = "Results";
    }

    public interface IEncounterContext
    {
        ShellBattleHost Host { get; }
        ShellHud Hud { get; }
        PadInput Pad { get; }
        IEncounterPresenter Presenter { get; }
    }

    public interface IEncounter
    {
        string EncounterId { get; }
        string TypeId { get; }
        void Begin(EncounterConfig config, IEncounterContext ctx);
        event Action<EncounterResult> Completed;
        void Tick();
        void OnPadPressed(int button);
        void End();
    }

    public interface IEncounterFactory
    {
        string TypeId { get; }
        IEncounter Create();
    }

    public static class EncounterRegistry
    {
        private static readonly Dictionary<string, IEncounterFactory> Factories =
            new Dictionary<string, IEncounterFactory>(StringComparer.OrdinalIgnoreCase);

        static EncounterRegistry()
        {
            Register(new GateDroneEncounterFactory());
            Register(new StubEncounterFactory("puzzle"));
            Register(new StubEncounterFactory("minigame"));
            Register(new StubEncounterFactory("map_node"));
            Register(new StubEncounterFactory("story"));
        }

        public static void Register(IEncounterFactory factory)
        {
            if (factory == null || string.IsNullOrEmpty(factory.TypeId)) return;
            Factories[factory.TypeId] = factory;
        }

        public static IEncounter Create(string typeId)
        {
            if (string.IsNullOrEmpty(typeId)) typeId = "battle";
            if (Factories.TryGetValue(typeId, out var factory)) return factory.Create();
            // Battle defaults to Gate Drone for MVP.
            if (Factories.TryGetValue("battle", out var battle)) return battle.Create();
            throw new InvalidOperationException($"No encounter factory for typeId={typeId}");
        }

        public static void ResetForTests()
        {
            Factories.Clear();
            Register(new GateDroneEncounterFactory());
            Register(new StubEncounterFactory("puzzle"));
            Register(new StubEncounterFactory("minigame"));
            Register(new StubEncounterFactory("map_node"));
            Register(new StubEncounterFactory("story"));
        }
    }

    public sealed class GateDroneEncounterFactory : IEncounterFactory
    {
        public string TypeId => "battle";
        public IEncounter Create() => new GateDroneEncounter();
    }

    /// <summary>M2 stubs — log and no-op complete.</summary>
    public sealed class StubEncounterFactory : IEncounterFactory
    {
        public string TypeId { get; }
        public StubEncounterFactory(string typeId) => TypeId = typeId;
        public IEncounter Create() => new StubEncounter(TypeId);
    }

    public sealed class StubEncounter : IEncounter
    {
        public string EncounterId { get; private set; }
        public string TypeId { get; }
        public event Action<EncounterResult> Completed;

        public StubEncounter(string typeId)
        {
            TypeId = typeId;
            EncounterId = "stub-" + typeId;
        }

        public void Begin(EncounterConfig config, IEncounterContext ctx)
        {
            EncounterId = config?.EncounterId ?? EncounterId;
            UnityEngine.Debug.LogWarning($"[StubEncounter] type={TypeId} id={EncounterId} not implemented (M2+)");
        }

        public void Tick() { }
        public void OnPadPressed(int button) { }
        public void End() { }
    }
}
