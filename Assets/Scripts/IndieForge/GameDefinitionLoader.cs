using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace NeonRecall.IndieForge
{
    /// <summary>
    /// Loads Indie Forge Game Definition JSON and maps tuning into MemoryGameConfig.
    /// Never writes Forge data. Falls back to Matt's 3-lock rules when lock params are missing.
    /// </summary>
    public sealed class GameDefinitionLoader
    {
        public const string DefaultGameId = "game-neon-recall";
        public const string DefinitionFileName = "definition.json";

        public static string DefaultDefinitionPath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "IndieForge", DefaultGameId, DefinitionFileName));

        public GameDefinition Definition { get; private set; }
        public string LoadedPath { get; private set; }
        public MemoryGameConfig MemoryConfig { get; private set; }
        public bool UsedThreeLockFallback { get; private set; }

        public static GameDefinitionLoader LoadOrThrow(string path = null)
        {
            var loader = new GameDefinitionLoader();
            loader.Load(path ?? DefaultDefinitionPath);
            return loader;
        }

        public static GameDefinitionLoader LoadFromJson(string json)
        {
            var loader = new GameDefinitionLoader();
            loader.LoadJson(json);
            return loader;
        }

        public void Load(string path)
        {
            LoadedPath = Path.GetFullPath(path);
            if (!File.Exists(LoadedPath))
            {
                throw new FileNotFoundException($"Game definition missing: {LoadedPath}");
            }

            LoadJson(File.ReadAllText(LoadedPath));
            Debug.Log($"[GameDefinitionLoader] Loaded {LoadedPath} gameId={Definition.gameId} stage={Definition.stage}");
        }

        public void LoadJson(string json)
        {
            Definition = JsonConvert.DeserializeObject<GameDefinition>(json)
                         ?? throw new InvalidDataException("definition.json deserialized null");
            MemoryConfig = MapMemoryConfig(Definition, out bool fallback);
            UsedThreeLockFallback = fallback;
            if (fallback)
            {
                Debug.LogWarning(
                    "[GameDefinitionLoader] Gate Drone 3-lock tuning params missing from definition. " +
                    "Using Matt safe defaults (3 locks, pattern lengths 3/4/5, start 1-5-7, missDamage 10, hero HP 100). " +
                    "Re-export definition.json after Forge has locks/patternLengthLock* — no code change required.");
            }
            else
            {
                Debug.Log(
                    $"[GameDefinitionLoader] Memory config from definition: locks={MemoryConfig.lockCount} " +
                    $"lengths=[{string.Join(",", MemoryConfig.patternLengths)}] " +
                    $"start=[{string.Join("-", MemoryConfig.startPattern)}] " +
                    $"miss={MemoryConfig.missDamage} hp={MemoryConfig.heroMaxHp}");
            }
        }

        /// <summary>
        /// Resolves the Gate Drone encounter from definition.encounters when present;
        /// otherwise synthesizes one from Gate Drone tuning (MVP until Forge authors encounters[]).
        /// </summary>
        public GameDefinitionEncounter GetOrSynthesizeGateDroneEncounter()
        {
            if (Definition?.encounters != null)
            {
                var authored = Definition.encounters.Find(e =>
                {
                    if (e == null) return false;
                    if (!string.IsNullOrEmpty(e.moduleId) && e.moduleId == "memory_pad") return true;
                    if (!string.IsNullOrEmpty(e.id) &&
                        e.id.IndexOf("gate", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    if (!string.IsNullOrEmpty(e.enemyId) &&
                        e.enemyId.IndexOf("drone", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    return false;
                });
                if (authored != null) return authored;
            }

            var tuning = FindTuningProfile("Gate Drone Encounter");
            return new GameDefinitionEncounter
            {
                id = "enc-gate-drone",
                typeId = "battle",
                moduleId = "memory_pad",
                enemyId = "char-gate-drone",
                heroId = "char-hero",
                tuningProfileId = tuning?.id,
                presentationRef = null,
                stageId = "stage-gate-checkpoint",
                worldId = "world-neon-city"
            };
        }

        public GameDefinitionThemeSlot FindThemeSlot(string nameContains)
        {
            if (Definition?.themeSlots == null || string.IsNullOrEmpty(nameContains)) return null;
            return Definition.themeSlots.FirstOrDefault(s =>
                !string.IsNullOrEmpty(s.name) &&
                s.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public GameDefinitionTuningProfile FindTuningProfile(string nameContains)
        {
            if (Definition?.tuningProfiles == null || string.IsNullOrEmpty(nameContains)) return null;
            return Definition.tuningProfiles.FirstOrDefault(p =>
                !string.IsNullOrEmpty(p.name) &&
                p.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>
        /// Maps Hero Stats + Gate Drone Encounter into MemoryGameConfig.
        /// Requires 3-lock keys (rounds/locks + patternLengthLock1..3 or equivalent).
        /// Old Forge shape (enemyHP/rounds:10/patternLength) triggers fallback.
        /// </summary>
        public static MemoryGameConfig MapMemoryConfig(GameDefinition def, out bool usedFallback)
        {
            usedFallback = false;
            var config = MemoryGameConfig.CreateMattDefaults();
            config.usedDefinitionFallback = false;
            config.sourceNotes = "Mapped from Game Definition";

            if (def == null)
            {
                usedFallback = true;
                config.usedDefinitionFallback = true;
                return config;
            }

            var hero = FindProfile(def, "Hero Stats");
            var encounter = FindProfile(def, "Gate Drone Encounter");

            if (hero?.@params != null)
            {
                config.heroMaxHp = ReadInt(hero.@params, config.heroMaxHp, "maxHP", "hp", "heroMaxHp", "heroHP");
                // Prefer explicit miss keys; do not treat damagePerHit as miss (legacy enemy-damage field).
                int heroMiss = ReadInt(hero.@params, -1, "missDamage", "damageOnMiss");
                if (heroMiss >= 0) config.missDamage = heroMiss;
            }

            if (encounter?.@params == null)
            {
                usedFallback = true;
                config.usedDefinitionFallback = true;
                config.sourceNotes = "Missing Gate Drone Encounter profile — Matt defaults";
                return config;
            }

            JObject p = encounter.@params;
            bool hasThreeLockShape = HasThreeLockParams(p);
            if (!hasThreeLockShape)
            {
                usedFallback = true;
                config.usedDefinitionFallback = true;
                // Still absorb hero HP / miss damage from hero profile; lock rules stay Matt defaults.
                config.sourceNotes =
                    $"Gate Drone Encounter still uses legacy params ({SummarizeParams(p)}); " +
                    "applied Matt 3-lock defaults until Forge patch is approved";
                return config;
            }

            config.lockCount = Math.Max(1, ReadInt(p, 3, "locks", "lockCount", "rounds"));
            config.patternLengths = new[]
            {
                Math.Max(1, ReadInt(p, 3, "patternLengthLock1", "patternLength1", "lock1Length")),
                Math.Max(1, ReadInt(p, 4, "patternLengthLock2", "patternLength2", "lock2Length")),
                Math.Max(1, ReadInt(p, 5, "patternLengthLock3", "patternLength3", "lock3Length")),
            };
            if (config.lockCount != 3)
            {
                var lengths = new int[config.lockCount];
                for (int i = 0; i < config.lockCount; i++)
                {
                    lengths[i] = i < config.patternLengths.Length
                        ? config.patternLengths[i]
                        : config.patternLengths[config.patternLengths.Length - 1];
                }
                config.patternLengths = lengths;
            }

            config.startPattern = ReadIntArray(p, config.startPattern, "startPattern", "authoredPatternSeed", "seedPattern");
            config.missDamage = Math.Max(0, ReadInt(p, config.missDamage, "missDamage", "damageOnMiss"));
            config.missResetsCurrentLock = ReadBool(p, true, "missResetsCurrentLock", "resetCurrentLockOnMiss");
            config.openedLocksPersist = ReadBool(p, true, "openedLocksPersist", "persistOpenedLocks");
            config.heroMaxHp = Math.Max(1, ReadInt(p, config.heroMaxHp, "heroMaxHp", "heroHP", "maxHP", "hp"));
            config.usedDefinitionFallback = false;
            config.sourceNotes = "Mapped from Gate Drone Encounter 3-lock params";
            usedFallback = false;
            return config;
        }

        private static bool HasThreeLockParams(JObject p)
        {
            if (p == null) return false;
            bool hasLockLengths =
                p["patternLengthLock1"] != null ||
                p["patternLength1"] != null ||
                p["lock1Length"] != null;
            bool hasStart =
                p["startPattern"] != null ||
                p["authoredPatternSeed"] != null ||
                p["seedPattern"] != null;
            bool hasLocks =
                p["locks"] != null ||
                p["lockCount"] != null ||
                (p["rounds"] != null && ReadInt(p, -1, "rounds") == 3 && hasLockLengths);

            // Legacy shape: enemyHP + patternLength + rounds:10 → not 3-lock.
            bool looksLegacy =
                p["enemyHP"] != null &&
                p["patternLength"] != null &&
                !hasLockLengths;

            return !looksLegacy && (hasLockLengths || (hasLocks && hasStart));
        }

        private static GameDefinitionTuningProfile FindProfile(GameDefinition def, string nameContains)
        {
            if (def.tuningProfiles == null) return null;
            return def.tuningProfiles.FirstOrDefault(p =>
                !string.IsNullOrEmpty(p.name) &&
                p.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static int ReadInt(JObject obj, int fallback, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (obj.TryGetValue(key, StringComparison.OrdinalIgnoreCase, out JToken token) && token != null)
                {
                    if (token.Type == JTokenType.Integer || token.Type == JTokenType.Float)
                    {
                        return token.Value<int>();
                    }

                    if (token.Type == JTokenType.String && int.TryParse(token.Value<string>(), out int parsed))
                    {
                        return parsed;
                    }
                }
            }

            return fallback;
        }

        private static bool ReadBool(JObject obj, bool fallback, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (obj.TryGetValue(key, StringComparison.OrdinalIgnoreCase, out JToken token) && token != null)
                {
                    if (token.Type == JTokenType.Boolean) return token.Value<bool>();
                    if (token.Type == JTokenType.Integer) return token.Value<int>() != 0;
                    if (token.Type == JTokenType.String)
                    {
                        string s = token.Value<string>();
                        if (bool.TryParse(s, out bool b)) return b;
                        if (s == "1") return true;
                        if (s == "0") return false;
                    }
                }
            }

            return fallback;
        }

        private static int[] ReadIntArray(JObject obj, int[] fallback, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (!obj.TryGetValue(key, StringComparison.OrdinalIgnoreCase, out JToken token) || token == null)
                {
                    continue;
                }

                if (token.Type == JTokenType.Array)
                {
                    var list = new List<int>();
                    foreach (var item in token)
                    {
                        if (item.Type == JTokenType.Integer || item.Type == JTokenType.Float)
                        {
                            list.Add(item.Value<int>());
                        }
                        else if (item.Type == JTokenType.String && int.TryParse(item.Value<string>(), out int n))
                        {
                            list.Add(n);
                        }
                    }

                    if (list.Count > 0) return list.ToArray();
                }
                else if (token.Type == JTokenType.String)
                {
                    // "1-5-7" or "1,5,7"
                    string raw = token.Value<string>();
                    char sep = raw.Contains("-") ? '-' : ',';
                    var parts = raw.Split(sep);
                    var list = new List<int>();
                    foreach (var part in parts)
                    {
                        if (int.TryParse(part.Trim(), out int n)) list.Add(n);
                    }

                    if (list.Count > 0) return list.ToArray();
                }
            }

            return fallback;
        }

        private static string SummarizeParams(JObject p)
        {
            if (p == null) return "none";
            return string.Join(", ", p.Properties().Select(x => x.Name));
        }
    }
}
