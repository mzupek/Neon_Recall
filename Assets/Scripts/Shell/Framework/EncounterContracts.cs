using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.MemoryPad;
using NeonRecall.IndieForge;
using NeonRecall.Title;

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

        /// <summary>The baked Forge encounter, when the config came from the ContentDatabase.</summary>
        public EncounterRecord Record;

        /// <summary>
        /// Step 4: the Gate Drone's rules from the baked Forge content (encounter moduleParams, checked by
        /// memory_pad at import). Player builds use only this. In the editor, if the bake is missing, the old
        /// definition.json reader is the fallback; otherwise the safe 3-lock defaults are used, loudly.
        /// </summary>
        public static EncounterConfig Load(string encounterKey = NeonRecallContent.GateDroneEncounterKey)
        {
            var db = NeonRecallContent.Database;
            var baked = FromContent(db, encounterKey, out var problem);
            if (baked != null)
            {
                return baked;
            }

#if UNITY_EDITOR
            try
            {
                UnityEngine.Debug.LogWarning($"[EncounterConfig] {problem}. Editor fallback: reading definition.json. Re-run Adventure Lens > Import Forge Export.");
                return FromDefinition(GameDefinitionLoader.LoadOrThrow());
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[EncounterConfig] definition.json fallback failed ({ex.Message})");
            }
#endif
            UnityEngine.Debug.LogError($"[EncounterConfig] {problem}. Using safe 3-lock defaults.");
            return new EncounterConfig { EncounterId = encounterKey, Memory = MemoryGameConfig.CreateMattDefaults() };
        }

        /// <summary>Builds the config from a baked encounter, or returns null with the reason.</summary>
        public static EncounterConfig FromContent(ContentDatabase db, string encounterKey, out string problem)
        {
            problem = null;
            if (db == null)
            {
                problem = "baked Forge content is missing";
                return null;
            }

            var rec = db.FindEncounter(encounterKey);
            if (rec == null)
            {
                problem = $"encounter \"{encounterKey}\" is not in the baked content";
                return null;
            }

            if (!rec.moduleParamsBaked)
            {
                problem = $"encounter \"{encounterKey}\" has no baked module params (content baked before Step 4)";
                return null;
            }

            var check = new ValidationList();
            var settings = MemoryPadSettings.FromParams(new ModuleParams(rec.moduleParams), check);
            if (!check.Ok)
            {
                problem = $"encounter \"{encounterKey}\" params are invalid: {string.Join("; ", check.Errors)}";
                return null;
            }

            return new EncounterConfig
            {
                EncounterId = string.IsNullOrEmpty(rec.key) ? rec.id : rec.key,
                TypeId = string.IsNullOrEmpty(rec.typeId) ? "battle" : rec.typeId,
                ModuleId = string.IsNullOrEmpty(rec.moduleId) ? MemoryPadModule.TypeId : rec.moduleId,
                Memory = MemoryGameCore.FromSettings(settings, "baked Forge content " + db.header?.contentHash, false),
                Record = rec
            };
        }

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
