using System;
using System.Collections.Generic;

namespace AdventureLens.Core.Content
{
    // Export 3.1 records (shards and wrist comm). Field names follow the Forge manifest.
    // Nothing here is written by hand: the importer fills it from manifest.json.

    [Serializable]
    public sealed class ShardRecord
    {
        public string id;
        public string key;
        public string name;
        /// <summary>Hex tint, e.g. "#2EC4B6".</summary>
        public string color;
        /// <summary>visualAssets id, or empty (a colour-only pad is allowed).</summary>
        public string symbolAssetId;
        /// <summary>1-based pad this shard plays on.</summary>
        public int padIndex;
        /// <summary>audioAssets id, or empty.</summary>
        public string toneAudioId;
        public string collectedFlagId;
        public string lockedFlagId;
    }

    [Serializable]
    public sealed class ShardSetRecord
    {
        public string id;
        public string key;
        public string name;
        /// <summary>Members. The only source of set membership (a shard has no setId).</summary>
        public List<string> shardIds = new List<string>();
        public int sequenceLength;
        /// <summary>1-based pad indexes, length == sequenceLength. Derived when Forge omits it.</summary>
        public List<int> sequence = new List<int>();
        public bool major;
        public string lockInSceneId;
        public List<EffectRecord> onLockIn = new List<EffectRecord>();
    }

    [Serializable]
    public sealed class CommPadRecord
    {
        /// <summary>1-based.</summary>
        public int index;
        /// <summary>Export-derived from shards[].padIndex.</summary>
        public string shardId;
        public bool unlockedByDefault;
        public string color;
        public string toneAudioId;
        /// <summary>unlocksOn {setId}: unlocks automatically when that set locks (M4).</summary>
        public string unlocksOnSetId;
        /// <summary>unlocksOn {tokenId}: unlocks automatically when that reveal token is granted (M4).</summary>
        public string unlocksOnTokenId;
    }

    [Serializable]
    public sealed class PowerRecord
    {
        public string id;
        public string key;
        public string name;
        /// <summary>Extensible. First value: "echo_replay".</summary>
        public string behavior;
        public string iconAssetId;
        /// <summary>Availability mirror flag (power_&lt;key&gt;).</summary>
        public string flagId;
        /// <summary>Starting charge cap, refilled at encounter start and on a continue. Never per lock-in.</summary>
        public int chargesPerEncounter = 1;
        /// <summary>unlocksOn {flagId}: available once this flag is true.</summary>
        public string unlocksOnFlagId;
    }

    /// <summary>settings.commBoard. <see cref="present"/> is false in a 3.0 export.</summary>
    [Serializable]
    public sealed class CommBoardRecord
    {
        public bool present;
        public int startingPadCount = 4;
        public int maxPadCount = 4;
        /// <summary>missFeedbackAudio.static: the static miss clip.</summary>
        public string staticMissAudioId;
        public List<CommPadRecord> pads = new List<CommPadRecord>();
        public List<PowerRecord> powers = new List<PowerRecord>();
        public List<string> patternModes = new List<string> { "normal", "reverse" };

        public CommPadRecord FindPad(int index)
        {
            foreach (var p in pads)
            {
                if (p != null && p.index == index) return p;
            }

            return null;
        }

        public PowerRecord FindPower(string idOrKey)
        {
            if (string.IsNullOrEmpty(idOrKey)) return null;
            foreach (var p in powers)
            {
                if (p != null && p.id == idOrKey) return p;
            }

            foreach (var p in powers)
            {
                if (p != null && p.key == idOrKey) return p;
            }

            return null;
        }
    }

    [Serializable]
    public sealed class NoiseStageRecord
    {
        public int index;
        /// <summary>audioAssets id (noise bed, never the music track).</summary>
        public string audioId;
        /// <summary>0..1 volume scale for the noise bed; 1 when Forge omits it.</summary>
        public float intensity = 1f;
        /// <summary>Loop this stage's clip while it is current (default false: play once).</summary>
        public bool loop;
        public string visualPresetId;
        public string label;
    }

    [Serializable]
    public sealed class NoiseProfileRecord
    {
        public string id;
        public string key;
        public string name;
        /// <summary>"round", "miss", "lock" or "encounter" built in; other strings are game modes (held).</summary>
        public string progressesOn;
        public List<NoiseStageRecord> stages = new List<NoiseStageRecord>();
    }

    [Serializable]
    public sealed class ThemeSlotRecord
    {
        public string id;
        public string key;
        public string name;
        public string description;
        public string reference;
    }

    /// <summary>One attack-kind param, ModuleParamSpec shape ("number" is read as "float").</summary>
    [Serializable]
    public sealed class AttackKindParamRecord
    {
        public string key;
        /// <summary>int, float, bool, enum or string.</summary>
        public string type;
        public bool hasMin;
        public double min;
        public bool hasMax;
        public double max;
        public bool required;
        public List<string> options = new List<string>();
    }

    [Serializable]
    public sealed class AttackKindRecord
    {
        public string key;
        public string label;
        public List<AttackKindParamRecord> parameters = new List<AttackKindParamRecord>();
    }

    /// <summary>settings.modules[] entry: the module id and its attack registry.</summary>
    [Serializable]
    public sealed class ModuleRegistryRecord
    {
        public string id;
        public bool hasAttackKinds;
        public List<AttackKindRecord> attackKinds = new List<AttackKindRecord>();

        public AttackKindRecord FindKind(string key)
        {
            foreach (var k in attackKinds)
            {
                if (k != null && k.key == key) return k;
            }

            return null;
        }
    }
}
