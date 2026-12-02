using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AdventureLens.Core.Content;
using AdventureLens.Core.Flow;
using UnityEngine;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Map progress that is not already in the AdventureSession: the current world, cleared map nodes,
    /// worlds whose intro has played, and where the hero stood. Plain data so EditMode tests can use it.
    /// </summary>
    [Serializable]
    public sealed class WorldMapProgress
    {
        public string currentWorldId;
        public string lastNodeId;
        public List<string> clearedNodes = new List<string>();
        public List<string> introsSeen = new List<string>();

        public string LastNodeId
        {
            get => string.IsNullOrEmpty(lastNodeId) ? null : lastNodeId;
            set => lastNodeId = value;
        }

        public bool IsNodeCleared(string nodeId) => nodeId != null && clearedNodes.Contains(nodeId);

        public void MarkNodeCleared(string nodeId)
        {
            if (!string.IsNullOrEmpty(nodeId) && !clearedNodes.Contains(nodeId)) clearedNodes.Add(nodeId);
        }

        public bool HasSeenIntro(string worldId) => worldId != null && introsSeen.Contains(worldId);

        public void MarkIntroSeen(string worldId)
        {
            if (!string.IsNullOrEmpty(worldId) && !introsSeen.Contains(worldId)) introsSeen.Add(worldId);
        }

        /// <summary>
        /// The per-world entry rule (every world, data-driven): the first entry plays that world's intro, then
        /// the map opens. Later entries go straight to the map (the map offers Replay Intro). A world with no
        /// intro scene always opens its map.
        /// </summary>
        public bool ShouldPlayIntroOnEntry(WorldMapDefinition world) =>
            world != null && world.HasIntro && !HasSeenIntro(world.WorldId);
    }

    /// <summary>
    /// The thin disk save: progress plus the session's flags, cleared encounters and wrist-comm state
    /// (pads, shards, sets, fired once-triggers). JSON under persistentDataPath. No mid-node state.
    /// </summary>
    [Serializable]
    public sealed class WorldMapSaveData
    {
        public const int CurrentVersion = 1;

        [Serializable]
        public sealed class FlagEntry
        {
            public string key;
            public bool isInt;
            public bool boolValue;
            public int intValue;
        }

        public int version = CurrentVersion;
        public string savedAtUtc;
        public WorldMapProgress progress = new WorldMapProgress();
        public List<FlagEntry> flags = new List<FlagEntry>();
        public List<string> clearedEncounters = new List<string>();
        public List<int> commPads = new List<int>();
        public List<string> collectedShards = new List<string>();
        public List<string> lockedShards = new List<string>();
        public List<string> lockedSets = new List<string>();
        public List<string> firedOnceTriggers = new List<string>();

        public static WorldMapSaveData Capture(AdventureSession session, WorldMapProgress progress)
        {
            var data = new WorldMapSaveData
            {
                savedAtUtc = DateTime.UtcNow.ToString("o"),
                progress = JsonUtility.FromJson<WorldMapProgress>(JsonUtility.ToJson(progress ?? new WorldMapProgress()))
            };
            if (session == null) return data;
            foreach (var f in session.Content?.flags ?? new List<FlagRecord>())
            {
                if (f == null || string.IsNullOrEmpty(f.key)) continue;
                var v = session.Flags.Get(f.key);
                if (v == null) continue;
                data.flags.Add(new FlagEntry { key = f.key, isInt = v.type == FlagType.Int, boolValue = v.boolValue, intValue = v.intValue });
            }

            data.clearedEncounters.AddRange(session.ClearedEncounters);
            data.commPads.AddRange(session.Comm.UnlockedPadList());
            data.collectedShards.AddRange(session.Comm.CollectedShards);
            data.lockedShards.AddRange(session.Comm.LockedShards);
            data.lockedSets.AddRange(session.Comm.LockedSets);
            data.firedOnceTriggers.AddRange(session.Comm.FiredOnceTriggers);
            return data;
        }

        /// <summary>Writes this save into a fresh session (flags first, then the comm, which mirrors into flags).</summary>
        public void ApplyTo(AdventureSession session)
        {
            if (session == null) return;
            foreach (var f in flags)
            {
                if (f == null || !session.Flags.IsDeclared(f.key)) continue;
                session.Flags.Set(f.key, new FlagValue { type = f.isInt ? FlagType.Int : FlagType.Bool, boolValue = f.boolValue, intValue = f.intValue });
            }

            foreach (var e in clearedEncounters) session.MarkCleared(e);
            if (commPads.Count > 0) session.Comm.RestorePads(commPads);
            session.Comm.RestoreShards(collectedShards, lockedShards, lockedSets, firedOnceTriggers);
        }
    }

    public static class WorldMapSave
    {
        public const string FileName = "neon_recall_save.json";

        /// <summary>Tests point this at a temp file. Null = persistentDataPath.</summary>
        public static string PathOverride { get; set; }

        public static string FilePath => PathOverride ?? Path.Combine(Application.persistentDataPath, FileName);

        public static bool Exists => File.Exists(FilePath);

        public static void Write(AdventureSession session, WorldMapProgress progress)
        {
            try
            {
                var data = WorldMapSaveData.Capture(session, progress);
                var dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
                Debug.Log($"[WorldMapSave] Saved world={progress?.currentWorldId} nodes=[{string.Join(",", progress?.clearedNodes ?? new List<string>())}] → {FilePath}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[WorldMapSave] Save failed: {e.Message}");
            }
        }

        public static WorldMapSaveData TryRead()
        {
            try
            {
                if (!Exists) return null;
                var data = JsonUtility.FromJson<WorldMapSaveData>(File.ReadAllText(FilePath));
                if (data == null || data.version < 1 || data.progress == null) return null;
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[WorldMapSave] Save unreadable, ignoring: {e.Message}");
                return null;
            }
        }

        /// <summary>Used by New Game (a fresh run replaces the save) and tests.</summary>
        public static void Clear()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[WorldMapSave] Clear failed: {e.Message}");
            }
        }
    }
}
