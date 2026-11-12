using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NeonRecall.IndieForge
{
    /// <summary>
    /// Indie Forge Game Definition (studio.json export). Read-only at runtime.
    /// </summary>
    [Serializable]
    public sealed class GameDefinition
    {
        public string id;
        public string gameId;
        public string stage;
        public List<string> pillars = new List<string>();
        public string puzzleCore;
        public string storySynopsis;
        public List<GameDefinitionThemeSlot> themeSlots = new List<GameDefinitionThemeSlot>();
        public List<GameDefinitionInteraction> interactions = new List<GameDefinitionInteraction>();
        public List<GameDefinitionTuningProfile> tuningProfiles = new List<GameDefinitionTuningProfile>();
        public List<GameDefinitionMvpItem> mvpBoard = new List<GameDefinitionMvpItem>();
        public GameDefinitionKeepCutInvent keepCutInvent;

        /// <summary>Optional World > Stage > Encounter content (Forge schema growing here).</summary>
        public List<GameDefinitionWorld> worlds = new List<GameDefinitionWorld>();
        public List<GameDefinitionEncounter> encounters = new List<GameDefinitionEncounter>();
        public List<GameDefinitionCharacter> characters = new List<GameDefinitionCharacter>();

        public string createdAt;
        public string updatedAt;
    }

    [Serializable]
    public sealed class GameDefinitionWorld
    {
        public string id;
        public string name;
        public List<GameDefinitionStage> stages = new List<GameDefinitionStage>();
    }

    [Serializable]
    public sealed class GameDefinitionStage
    {
        public string id;
        public string name;
        public List<string> encounterIds = new List<string>();
    }

    [Serializable]
    public sealed class GameDefinitionEncounter
    {
        public string id;
        public string typeId;          // battle | puzzle | minigame | map_node | story
        public string moduleId;        // memory_pad, …
        public string enemyId;
        public string heroId;
        public string tuningProfileId;
        public string presentationRef;
        public string stageId;
        public string worldId;
    }

    [Serializable]
    public sealed class GameDefinitionCharacter
    {
        public string id;
        public string name;
        public GameDefinitionCharacterStats stats;
        public string poseSetRef;
        public string defaultModuleId;
        public string defaultTuningId;
    }

    [Serializable]
    public sealed class GameDefinitionCharacterStats
    {
        public int maxHp = 100;
        public int hp = 100;
        public int shield;
        public int energy;
    }

    [Serializable]
    public sealed class GameDefinitionThemeSlot
    {
        public string id;
        public string name;
        public string description;
        public string reference;
    }

    [Serializable]
    public sealed class GameDefinitionInteraction
    {
        public string id;
        public string name;
        public string description;
        public List<string> assetRefs = new List<string>();
    }

    [Serializable]
    public sealed class GameDefinitionTuningProfile
    {
        public string id;
        public string name;
        public JObject @params;
        public string notes;
    }

    [Serializable]
    public sealed class GameDefinitionMvpItem
    {
        public string id;
        public string item;
        public string type;
        public string status;
        public string notes;
    }

    [Serializable]
    public sealed class GameDefinitionKeepCutInvent
    {
        public List<string> keep = new List<string>();
        public List<string> cut = new List<string>();
        public List<string> invent = new List<string>();
    }

    /// <summary>
    /// Runtime config for MemoryGameCore, mapped from definition tuning profiles
    /// (Hero Stats + Gate Drone Encounter) with safe 3-lock fallbacks.
    /// </summary>
    [Serializable]
    public sealed class MemoryGameConfig
    {
        public int heroMaxHp = 100;
        public int missDamage = 10;
        public int lockCount = 3;
        public int[] patternLengths = { 3, 4, 5 };
        public int[] startPattern = { 1, 5, 7 };
        public bool missResetsCurrentLock = true;
        public bool openedLocksPersist = true;
        public bool usedDefinitionFallback;
        public string sourceNotes;

        public static MemoryGameConfig CreateMattDefaults()
        {
            return new MemoryGameConfig
            {
                heroMaxHp = 100,
                missDamage = 10,
                lockCount = 3,
                patternLengths = new[] { 3, 4, 5 },
                startPattern = new[] { 1, 5, 7 },
                missResetsCurrentLock = true,
                openedLocksPersist = true,
                usedDefinitionFallback = true,
                sourceNotes = "Matt safe defaults (3 locks / 3-4-5 / 1-5-7 / 10 dmg / 100 HP)"
            };
        }

        public int PatternLengthForLock(int lockIndexZeroBased)
        {
            if (patternLengths == null || patternLengths.Length == 0) return 3;
            int i = Math.Max(0, Math.Min(lockIndexZeroBased, patternLengths.Length - 1));
            return Math.Max(1, patternLengths[i]);
        }
    }
}
