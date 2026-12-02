using System;
using System.Collections.Generic;

namespace AdventureLens.Core.Content
{
    // Baked records for one Forge v3 export. Field names follow the Forge manifest.
    // Nothing here is written by hand: the importer fills it from manifest.json.

    [Serializable]
    public sealed class ContentHeader
    {
        public int schemaVersion;
        public int schemaMinor;
        public string contentHash;
        public string exportedAt;
        public string forgeVersion;
        public string gameId;
        public string gameName;
        public string startWorldId;
        public string sourceManifest;
    }

    public enum EffectKind
    {
        SetFlag,
        IncFlag,
        ClearFlag,
        UnlockStage,
        StartEncounter,
        StartDialogue,
        PlayScene,
        MoveToRegion,
        ReturnToWorldMap,
        GrantRevealToken,
        RefillLife,
        AddHeartContainer,

        // Export 3.1 (shards and wrist comm). Appended so baked 3.0 values keep their numbers.
        GrantShard,
        AddPad,
        UnlockPower,
        AddPowerCharges
    }

    public enum FlagType { Bool, Int }

    public enum FlagScope { Game, World }

    public enum TriggerKind
    {
        OnHotspot,
        OnEnterRegion,
        OnStageEnter,
        OnEncounterWin,
        OnEncounterLose,
        OnDialogueEnd,

        /// <summary>Export 3.1: after each successful shard-set lock-in (sourceRef = set id).</summary>
        OnShardLockIn
    }

    [Serializable]
    public sealed class FlagValue
    {
        public FlagType type;
        public bool boolValue;
        public int intValue;
    }

    /// <summary>One keyed Forge effect, e.g. {"addHeartContainer":{"count":1}}.</summary>
    [Serializable]
    public sealed class EffectRecord
    {
        public EffectKind kind;
        /// <summary>flagId, stageId, encounterId, dialogueId, sceneId, regionId or tokenId.</summary>
        public string targetId;
        /// <summary>moveToRegion anchorId (optional).</summary>
        public string anchorId;
        /// <summary>setFlag value.</summary>
        public FlagValue value;
        /// <summary>incFlag "by", addHeartContainer / addPad / addPowerCharges "count".</summary>
        public int amount;
        /// <summary>addPad {padIndex}: the pad to unlock (0 when the effect uses count).</summary>
        public int padIndex;
    }

    [Serializable]
    public sealed class FlagRecord
    {
        public string id;
        public string key;
        public string name;
        public FlagType type;
        public FlagScope scope;
        public FlagValue defaultValue;
    }

    [Serializable]
    public sealed class WorldRecord
    {
        public string id;
        public string key;
        public string name;
        public int order;

        /// <summary>
        /// Forge worlds[].entrySceneId (export 3.1). The world start until the world map exists.
        /// Empty in a v3.0 export; SW1's importer fills it.
        /// </summary>
        public string entrySceneId;

        /// <summary>Export 3.1: the world's comm noise profile (an encounter's own profile wins).</summary>
        public string noiseProfileId;

        /// <summary>worlds[].map.startNodeId. Empty when the world has no map.</summary>
        public string mapStartNodeId;

        /// <summary>worlds[].map.nodes[]: id, stageId and the export-derived sceneId (3.1).</summary>
        public List<MapNodeRecord> mapNodes = new List<MapNodeRecord>();

        /// <summary>worlds[].map.backgroundAssetId (a visualAssets id). Empty when the map has no backdrop.</summary>
        public string mapBackgroundAssetId;

        /// <summary>worlds[].map.paths[]: the drawn links between nodes (from/to node ids, optional waypoints).</summary>
        public List<MapPathRecord> mapPaths = new List<MapPathRecord>();
    }

    [Serializable]
    public sealed class MapNodeRecord
    {
        public string id;
        public string stageId;
        /// <summary>Derived at export from the stage's entrySceneId (3.1). Never authored.</summary>
        public string sceneId;

        /// <summary>Optional authored node label. Empty means use the stage name.</summary>
        public string label;

        /// <summary>Authored hidden node: not drawn until it unlocks.</summary>
        public bool hidden;

        /// <summary>True when the node carries an authored pos.</summary>
        public bool hasPos;

        /// <summary>pos[0], 0..1 across the backdrop (left to right).</summary>
        public float posX;

        /// <summary>pos[1], 0..1 down the backdrop (image space: 0 is the top).</summary>
        public float posY;
    }

    [Serializable]
    public sealed class MapPathRecord
    {
        public string id;
        public string from;
        public string to;

        /// <summary>Optional bend points, flattened x0,y0,x1,y1... in the same 0..1 image space as node pos.</summary>
        public List<float> waypoints = new List<float>();
    }

    [Serializable]
    public sealed class StageRecord
    {
        public string id;
        public string key;
        public string name;
        public string worldId;
        public int order;
        public bool optional;
        public string entryRegionId;
        public string entryAnchor;
        /// <summary>Forge condition, kept as validated JSON text. Empty when none.</summary>
        public string unlockConditionJson;
        public List<string> clearedBy = new List<string>();
        public List<string> unlockAfter = new List<string>();
        /// <summary>Export 3.1: the stage's entry scene (world start when a map exists).</summary>
        public string entrySceneId;
    }

    [Serializable]
    public sealed class HotspotRecord
    {
        public string id;
        public string anchor;
        public string prompt;
        public string triggerId;
        public string encounterId;
    }

    [Serializable]
    public sealed class RegionRecord
    {
        public string id;
        public string key;
        public string name;
        public string stageId;
        public string spawn;
        public List<string> anchorIds = new List<string>();
        public List<HotspotRecord> hotspots = new List<HotspotRecord>();
    }

    [Serializable]
    public sealed class EncounterRecord
    {
        public string id;
        public string key;
        public string name;
        public string stageId;
        public string typeId;
        public string moduleId;
        public string sceneId;
        public string tuningProfileId;

        /// <summary>
        /// Module params baked from the encounter's tuning profile and checked by the module at import
        /// (Step 4 definition bake). Player builds read these instead of definition.json.
        /// </summary>
        public List<TuningParam> moduleParams = new List<TuningParam>();

        /// <summary>True when the importer baked and validated <see cref="moduleParams"/>.</summary>
        public bool moduleParamsBaked;

        public List<string> enemyIds = new List<string>();
        public List<EffectRecord> onWin = new List<EffectRecord>();
        public List<EffectRecord> onLose = new List<EffectRecord>();

        // ---- Export 3.1 (shards and wrist comm). Empty or default in a 3.0 export. ----

        /// <summary>encounters[].playModeKey; empty means the game's default mode.</summary>
        public string playModeKey;

        /// <summary>encounters[].continueReset. The only decided value is "worldStart" (stamped when omitted).</summary>
        public string continueReset = EncounterRecord.ContinueResetWorldStart;

        public const string ContinueResetWorldStart = "worldStart";

        /// <summary>A comm or pattern miss spends player life (default true).</summary>
        public bool missSpendsLife = true;
        public bool hasMissDamage;
        /// <summary>Life points per miss: 10 (half a heart) or 20 (a whole heart).</summary>
        public int missDamage;
        /// <summary>"static" plays settings.commBoard.missFeedbackAudio.static, never a buzzer.</summary>
        public string missFeedback;
        /// <summary>Mid-sequence attempts; -1 = unlimited (null or omitted in Forge).</summary>
        public int retryAttempts = -1;
        /// <summary>Encounter override of the world noise profile.</summary>
        public string noiseProfileId;
        /// <summary>comm_board play spec (Encounter.pattern). hasPattern is false when omitted.</summary>
        public CommPatternRecord pattern = new CommPatternRecord();
        /// <summary>encounters[].phases[] (Gate two-phase). Empty = single-module encounter.</summary>
        public List<EncounterPhaseRecord> phases = new List<EncounterPhaseRecord>();
        /// <summary>Hover only: the comm lock-in encounter played after each run.</summary>
        public string lockInEncounterId;
        /// <summary>Hover only: one shard set per run, in order.</summary>
        public List<string> lockInSetIds = new List<string>();
    }

    [Serializable]
    public sealed class CommPatternRoundRecord
    {
        public int index;
        /// <summary>"normal", "reverse" or another mode from settings.commBoard.patternModes.</summary>
        public string variation;
        /// <summary>"authored" or "randomized".</summary>
        public string sequenceSource;
        /// <summary>1-based pad indexes when authored. Empty = use the set or default sequence.</summary>
        public List<int> sequence = new List<int>();
    }

    /// <summary>Forge CommPatternSpec (Encounter.pattern).</summary>
    [Serializable]
    public sealed class CommPatternRecord
    {
        public bool hasPattern;
        public int rounds = 1;
        public string defaultVariation = "normal";
        public string defaultSequenceSource = "authored";
        public List<CommPatternRoundRecord> roundsSpec = new List<CommPatternRoundRecord>();
    }

    /// <summary>One encounters[].phases[] entry.</summary>
    [Serializable]
    public sealed class EncounterPhaseRecord
    {
        public string key;
        public string moduleId;
        /// <summary>comm_board: where the pads come from ("unlockedShards").</summary>
        public string padSource;
        public CommPatternRecord pattern = new CommPatternRecord();
        public bool hasMissDamage;
        public int missDamage;
    }

    [Serializable]
    public sealed class TriggerRecord
    {
        public string id;
        public string key;
        public string name;
        public TriggerKind kind;
        public string sourceRef;
        public bool once;
        /// <summary>Forge condition, kept as validated JSON text. Empty when none.</summary>
        public string conditionJson;
        public List<EffectRecord> effects = new List<EffectRecord>();
    }

    public enum TuningParamKind { Number, Bool, String, NumberList }

    [Serializable]
    public sealed class TuningParam
    {
        public string key;
        public TuningParamKind kind;
        public double numberValue;
        public bool boolValue;
        public string stringValue;
        /// <summary>NumberList params, e.g. comm_board sequenceLengths.</summary>
        public List<double> numberList = new List<double>();
    }

    [Serializable]
    public sealed class TuningProfileRecord
    {
        public string id;
        public string name;
        public List<TuningParam> parameters = new List<TuningParam>();

        public bool TryGetNumber(string paramKey, out double number)
        {
            foreach (var p in parameters)
            {
                if (p.key == paramKey && p.kind == TuningParamKind.Number)
                {
                    number = p.numberValue;
                    return true;
                }
            }
            number = 0;
            return false;
        }
    }

    [Serializable]
    public sealed class AttackRowRecord
    {
        public string id;
        public string label;
        public string kind;
        public int weight;
        public bool hasDamage;
        public int damage;
        /// <summary>1-based lock round range; 0 = no bound.</summary>
        public int minRound;
        public int maxRound;
        /// <summary>Kind params (extendPattern by, patternSwap afterStep and mode, glitchObscure ...).</summary>
        public List<TuningParam> parameters = new List<TuningParam>();
    }

    [Serializable]
    public sealed class AttackTableRecord
    {
        public string id;
        public string name;
        public List<AttackRowRecord> rows = new List<AttackRowRecord>();
    }

    /// <summary>One Forge audioAssets entry. The clip itself ships via Resources (see the title's loader).</summary>
    [Serializable]
    public sealed class AudioAssetRecord
    {
        public string id;
        public string name;
        /// <summary>"sfx" or "music".</summary>
        public string kind;
        /// <summary>Package-relative file, e.g. library/audio/&lt;id&gt;.wav.</summary>
        public string file;
        public string sha256;
        public float durationSec;
    }

    /// <summary>One Forge difficultyProfiles entry.</summary>
    [Serializable]
    public sealed class DifficultyProfileRecord
    {
        public string id;
        public string key;
        public string name;
        public double heroHpMultiplier = 1;
        public double playbackSpeed = 1;
        public double attackWeightScale = 1;
        public int hintCharges;
        /// <summary>Export 3.1 (M8): when present, overrides the encounter's missDamage.</summary>
        public bool hasMissDamage;
        public int missDamage;
    }

    [Serializable]
    public sealed class RevealTokenRecord
    {
        public string id;
        public string key;
        public string title;
        public string flagId;
        public int order;
    }
}
