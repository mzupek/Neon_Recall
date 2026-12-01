using System;
using System.Collections.Generic;
using System.IO;
using AdventureLens.Core.Content;
using AdventureLens.Core.Life;
using UnityEngine;

namespace AdventureLens.Core.Editor.Import
{
    public sealed class ForgeImportOptions
    {
        /// <summary>Folder that holds manifest.json. Needed for file and contentHash checks.</summary>
        public string ExportRoot;

        /// <summary>Check every listed file exists, matches its sha256, and that contentHash matches.</summary>
        public bool VerifyFiles = true;

        /// <summary>Shown in the report and stored in the database header.</summary>
        public string SourceLabel;
    }

    public sealed class ForgeImportResult
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();

        /// <summary>The parsed data. Only use it when <see cref="Ok"/> is true.</summary>
        public ContentDatabase Database;

        public int FilesChecked;
        public string ComputedContentHash;

        public bool Ok => Errors.Count == 0 && Database != null;
    }

    /// <summary>
    /// Reads and checks a Forge manifest v3 (IndieForgeAI EXPORT.md, "Manifest v3").
    /// Forge field names are the source of truth; they are mapped onto Core types here.
    /// Any error means the result is not used, so the last good ContentDatabase stays in place.
    /// </summary>
    public static partial class ForgeV3Importer
    {
        public const int SupportedMajor = 3;
        public const int SupportedMinor = 1;

        /// <summary>Damage must be a whole multiple of 10 (Forge export rule, confirmed by Matt).</summary>
        public const int DamageMultiple = 10;

        public static readonly string[] EffectKeys =
        {
            "setFlag", "incFlag", "clearFlag", "unlockStage", "startEncounter", "startDialogue",
            "playScene", "moveToRegion", "returnToWorldMap", "grantRevealToken", "refillLife", "addHeartContainer",
            // Export 3.1 (appended in EffectKind order).
            "grantShard", "addPad", "unlockPower", "addPowerCharges"
        };

        /// <summary>Forge TAKEOVER_EFFECT_KEYS: must be last in their list (warning, as in Forge).</summary>
        public static readonly string[] TakeoverEffectKeys = { "startEncounter", "moveToRegion", "returnToWorldMap" };

        public static readonly string[] TriggerKinds =
        {
            "onHotspot", "onEnterRegion", "onStageEnter", "onEncounterWin", "onEncounterLose", "onDialogueEnd",
            "onShardLockIn"
        };

        public static readonly string[] FlagOps = { "eq", "ne", "gte", "lte" };

        private static readonly string[] KnownPlayerLifeKeys =
        {
            "pointsPerHeart", "startingHearts", "maxHearts", "heartsDisplay", "refillOnEncounterStart", "newContainerArrivesFull",
            "continuePolicy"
        };

        private static readonly string[] IdCollections =
        {
            "characters", "clips", "presets", "storyboards", "worlds", "stages", "regions", "encounters", "enemies",
            "attackTables", "npcs", "dialogues", "flags", "triggers", "revealTokens", "tuningProfiles", "scenes",
            "difficultyProfiles", "visualAssets", "audioAssets", "fonts",
            // Export 3.1
            "shards", "shardSets", "themeSlots"
        };

        private static readonly string[] RequiredCollections = { "characters", "clips", "presets" };

        public static ForgeImportResult Import(string manifestJson, ForgeImportOptions options)
        {
            options = options ?? new ForgeImportOptions { VerifyFiles = false };
            var result = new ForgeImportResult();
            JsonNode root;
            try
            {
                root = JsonParser.Parse(manifestJson);
            }
            catch (JsonParseException ex)
            {
                result.Errors.Add("manifest.json: " + ex.Message);
                return result;
            }

            if (!root.IsObject)
            {
                result.Errors.Add("$: the manifest must be a JSON object");
                return result;
            }

            var run = new Run(root, result, options);
            run.Execute();
            if (result.Errors.Count == 0)
            {
                result.Database = run.Db;
            }
            else if (run.Db != null)
            {
                UnityEngine.Object.DestroyImmediate(run.Db);
            }

            return result;
        }

        private sealed partial class Run
        {
            private readonly JsonNode _root;
            private readonly ForgeImportResult _r;
            private readonly ForgeImportOptions _o;
            private readonly Dictionary<string, HashSet<string>> _ids = new Dictionary<string, HashSet<string>>();
            private readonly Dictionary<string, FlagType> _flagTypes = new Dictionary<string, FlagType>(StringComparer.Ordinal);
            private readonly Dictionary<string, HashSet<string>> _regionAnchors = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            private readonly HashSet<string> _hotspotIds = new HashSet<string>(StringComparer.Ordinal);
            private readonly HashSet<string> _moduleIds = new HashSet<string>(StringComparer.Ordinal);
            private readonly HashSet<string> _encounterTypes = new HashSet<string>(StringComparer.Ordinal);
            private bool _hasModules;
            private bool _hasEncounterTypes;
            private ContentHeader _pendingHeader;

            public ContentDatabase Db;

            public Run(JsonNode root, ForgeImportResult result, ForgeImportOptions options)
            {
                _root = root;
                _r = result;
                _o = options;
            }

            public void Execute()
            {
                if (!ReadHeader())
                {
                    return; // Wrong or missing major version: nothing else can be trusted.
                }

                Db = ScriptableObject.CreateInstance<ContentDatabase>();
                Db.name = "ContentDatabase";
                Db.header = _pendingHeader;
                ReadValidationStamp();
                CollectIds();
                CollectIds31();
                ReadSettings();
                ReadSettings31();
                ReadRevealTokenRules();
                Db.header.startWorldId = ReadStartWorld();
                ReadFlags();
                ReadShards();
                ReadNoiseProfiles();
                ReadThemeSlots();
                ReadWorlds();
                ReadStages();
                ReadRegions();
                ReadEncounters();
                ReadEnemies();
                ReadAttackTables();
                ReadTuningProfiles();
                BakeModuleParams();
                ReadTriggers();
                ReadNpcs();
                ReadDialogues();
                ReadRevealTokens();
                ReadScenes();
                ReadAudioAssets();
                ReadDifficultyProfiles();
                Lint31();
                if (_o.VerifyFiles)
                {
                    VerifyFiles();
                }
                else
                {
                    Warn("$", "file and contentHash checks were skipped (VerifyFiles is off)");
                }
            }

            private bool ReadHeader()
            {
                var major = _root.Get("schemaVersion");
                if (major == null || !major.TryGetInt(out var majorValue))
                {
                    Error("$.schemaVersion", "missing or not a whole number; this importer reads Forge manifest v3");
                    return false;
                }

                if (majorValue != SupportedMajor)
                {
                    Error(major.Path, $"schemaVersion {majorValue} is not supported; this importer reads v{SupportedMajor}. Re-export from Forge with manifest v3");
                    return false;
                }

                var minorValue = 0;
                var minor = _root.Get("schemaMinor");
                if (minor == null || !minor.TryGetInt(out minorValue) || minorValue < 0)
                {
                    Error("$.schemaMinor", "missing or not a whole number (v3 manifests always carry schemaMinor)");
                }
                else if (minorValue > SupportedMinor)
                {
                    Warn(minor.Path, $"schemaMinor {minorValue} is newer than {SupportedMinor}; new fields are ignored");
                }

                var hash = ReqString(_root, "contentHash");
                if (hash != null && !IsContentHash(hash))
                {
                    Error("$.contentHash", "must look like \"sha256:<64 hex characters>\"");
                }

                var game = ReqObject(_root, "game");
                _pendingHeader = new ContentHeader
                {
                    schemaVersion = majorValue,
                    schemaMinor = minorValue,
                    contentHash = hash,
                    exportedAt = ReqString(_root, "exportedAt"),
                    forgeVersion = ReqString(_root, "forgeVersion"),
                    gameId = game != null ? ReqString(game, "id") : null,
                    gameName = game != null ? OptString(game, "name") : null,
                    sourceManifest = _o.SourceLabel
                };
                return true;
            }

            private void ReadValidationStamp()
            {
                var stamp = _root.Get("validation");
                if (stamp == null)
                {
                    Warn("$.validation", "no Forge validation stamp; relying on Unity checks only");
                    return;
                }

                if (!stamp.IsObject)
                {
                    Error(stamp.Path, "must be an object {ok, at, errors, warnings, checks}");
                    return;
                }

                var ok = stamp.Get("ok");
                if (ok == null || !ok.IsBool)
                {
                    Error(stamp.Path + ".ok", "missing or not true/false");
                }
                else if (!ok.BoolValue)
                {
                    var forgeErrors = new List<string>();
                    foreach (var e in Items(stamp.Get("errors")))
                    {
                        forgeErrors.Add(e.IsString ? e.StringValue : e.ToJson());
                    }

                    Error(ok.Path, "Forge's own validation failed: " + (forgeErrors.Count > 0 ? string.Join("; ", forgeErrors) : "no detail given"));
                }

                foreach (var w in Items(stamp.Get("warnings")))
                {
                    Warn(w.Path, "Forge warning: " + (w.IsString ? w.StringValue : w.ToJson()));
                }
            }

            private string ReadStartWorld()
            {
                var game = _root.Get("game");
                if (game == null || !game.IsObject)
                {
                    return null;
                }

                var id = ReqString(game, "startWorldId");
                if (id != null)
                {
                    RequireRef(game.Get("startWorldId"), "worlds", id);
                }

                return id;
            }
        }
    }
}
