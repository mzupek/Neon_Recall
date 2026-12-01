using System.Collections.Generic;
using AdventureLens.Core.Life;
using UnityEngine;

namespace AdventureLens.Core.Content
{
    /// <summary>
    /// Baked copy of a Forge v3 export. Made by "Adventure Lens > Import Forge Export".
    /// Player builds read this asset instead of reading manifest.json from Application.dataPath.
    /// Do not edit by hand; re-import from Forge instead.
    /// </summary>
    public sealed class ContentDatabase : ScriptableObject
    {
        public const string RevealTokensHeldSavedCountPerType = "savedCountPerType";

        public ContentHeader header = new ContentHeader();

        /// <summary>From settings.playerLife (startingHearts, heartsDisplay and so on, mapped to Core names).</summary>
        public PlayerLifeConfig playerLife = PlayerLifeConfig.CreateDefault();

        /// <summary>settings.playerLife.newContainerArrivesFull: the fill argument for AddHeartContainer.</summary>
        public bool newContainerArrivesFull = true;

        /// <summary>revealTokenRules.held. Only "savedCountPerType" is supported.</summary>
        public string revealTokensHeld = RevealTokensHeldSavedCountPerType;

        public List<FlagRecord> flags = new List<FlagRecord>();
        public List<WorldRecord> worlds = new List<WorldRecord>();
        public List<StageRecord> stages = new List<StageRecord>();
        public List<RegionRecord> regions = new List<RegionRecord>();
        public List<EncounterRecord> encounters = new List<EncounterRecord>();
        public List<TriggerRecord> triggers = new List<TriggerRecord>();
        public List<TuningProfileRecord> tuningProfiles = new List<TuningProfileRecord>();
        public List<AttackTableRecord> attackTables = new List<AttackTableRecord>();
        public List<RevealTokenRecord> revealTokens = new List<RevealTokenRecord>();
        public List<AudioAssetRecord> audioAssets = new List<AudioAssetRecord>();
        public List<DifficultyProfileRecord> difficultyProfiles = new List<DifficultyProfileRecord>();

        // ---- Export 3.1 (shards and wrist comm). Empty in a 3.0 export. ----
        public List<ShardRecord> shards = new List<ShardRecord>();
        public List<ShardSetRecord> shardSets = new List<ShardSetRecord>();
        public CommBoardRecord commBoard = new CommBoardRecord();
        public List<NoiseProfileRecord> noiseProfiles = new List<NoiseProfileRecord>();
        public List<ThemeSlotRecord> themeSlots = new List<ThemeSlotRecord>();
        /// <summary>settings.modules[] with their attack registries (attackKinds).</summary>
        public List<ModuleRegistryRecord> modules = new List<ModuleRegistryRecord>();
        /// <summary>settings.playerLife.continuePolicy: "unlimited" or "gameOver" per play mode.</summary>
        public string continuePolicyAdventure = "unlimited";
        public string continuePolicyClassic = "gameOver";

        public bool HasContent => header != null && !string.IsNullOrEmpty(header.contentHash);

        public FlagRecord FindFlag(string idOrKey) => Find(flags, idOrKey, f => f.id, f => f.key);
        public WorldRecord FindWorld(string idOrKey) => Find(worlds, idOrKey, w => w.id, w => w.key);
        public StageRecord FindStage(string idOrKey) => Find(stages, idOrKey, s => s.id, s => s.key);
        public RegionRecord FindRegion(string idOrKey) => Find(regions, idOrKey, r => r.id, r => r.key);
        public EncounterRecord FindEncounter(string idOrKey) => Find(encounters, idOrKey, e => e.id, e => e.key);
        public TriggerRecord FindTrigger(string idOrKey) => Find(triggers, idOrKey, t => t.id, t => t.key);
        public TuningProfileRecord FindTuningProfile(string idOrName) => Find(tuningProfiles, idOrName, t => t.id, t => t.name);
        public AttackTableRecord FindAttackTable(string idOrName) => Find(attackTables, idOrName, t => t.id, t => t.name);
        public RevealTokenRecord FindRevealToken(string idOrKey) => Find(revealTokens, idOrKey, t => t.id, t => t.key);
        public AudioAssetRecord FindAudio(string idOrName) => Find(audioAssets, idOrName, a => a.id, a => a.name);
        public DifficultyProfileRecord FindDifficulty(string idOrKey) => Find(difficultyProfiles, idOrKey, d => d.id, d => d.key);
        public ShardRecord FindShard(string idOrKey) => Find(shards, idOrKey, s => s.id, s => s.key);
        public ShardSetRecord FindShardSet(string idOrKey) => Find(shardSets, idOrKey, s => s.id, s => s.key);
        public NoiseProfileRecord FindNoiseProfile(string idOrKey) => Find(noiseProfiles, idOrKey, n => n.id, n => n.key);
        public ThemeSlotRecord FindThemeSlot(string idOrKey) => Find(themeSlots, idOrKey, t => t.id, t => t.key);
        public ModuleRegistryRecord FindModule(string id) => Find(modules, id, m => m.id, m => m.id);
        public PowerRecord FindPower(string idOrKey) => commBoard != null ? commBoard.FindPower(idOrKey) : null;

        /// <summary>
        /// Every set a shard belongs to (from ShardSet.shardIds only), in shardSets order. A shard may be
        /// reused by several sets (approved 2026-11-30); empty when it is in none.
        /// </summary>
        public List<ShardSetRecord> FindSetsOfShard(string shardId)
        {
            var sets = new List<ShardSetRecord>();
            if (string.IsNullOrEmpty(shardId) || shardSets == null) return sets;
            foreach (var set in shardSets)
            {
                if (set?.shardIds != null && set.shardIds.Contains(shardId)) sets.Add(set);
            }

            return sets;
        }

        /// <summary>The shard that plays on a 1-based pad, or null.</summary>
        public ShardRecord FindShardOnPad(int padIndex)
        {
            if (shards == null) return null;
            foreach (var s in shards)
            {
                if (s != null && s.padIndex == padIndex) return s;
            }

            return null;
        }

        /// <summary>First audio asset whose name contains the text (case-insensitive), or null.</summary>
        public AudioAssetRecord FindAudioByNameContains(string text)
        {
            if (string.IsNullOrEmpty(text) || audioAssets == null)
            {
                return null;
            }

            foreach (var a in audioAssets)
            {
                if (a != null && a.name != null && a.name.IndexOf(text, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return a;
                }
            }

            return null;
        }

        /// <summary>Overwrites this database with another one's data (keeps this asset's name).</summary>
        public void CopyFrom(ContentDatabase other)
        {
            if (other == null || ReferenceEquals(other, this))
            {
                return;
            }

            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(other), this);
        }

        private static T Find<T>(List<T> list, string idOrKey, System.Func<T, string> id, System.Func<T, string> key)
            where T : class
        {
            if (string.IsNullOrEmpty(idOrKey) || list == null)
            {
                return null;
            }

            foreach (var item in list)
            {
                if (item != null && id(item) == idOrKey)
                {
                    return item;
                }
            }

            foreach (var item in list)
            {
                if (item != null && key(item) == idOrKey)
                {
                    return item;
                }
            }

            return null;
        }
    }
}
