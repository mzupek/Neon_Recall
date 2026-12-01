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
        AddHeartContainer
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
        OnDialogueEnd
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
        /// <summary>incFlag "by" or addHeartContainer "count".</summary>
        public int amount;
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

    public enum TuningParamKind { Number, Bool, String }

    [Serializable]
    public sealed class TuningParam
    {
        public string key;
        public TuningParamKind kind;
        public double numberValue;
        public bool boolValue;
        public string stringValue;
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
