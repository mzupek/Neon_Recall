using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.Shell.Framework
{
    /// <summary>M2 stub — inventory not used in Gate Drone MVP.</summary>
    public static class InventoryService
    {
        private static readonly HashSet<string> Items = new HashSet<string>();
        public static bool HasItem(string id) => Items.Contains(id);
        public static void Grant(string id)
        {
            if (!string.IsNullOrEmpty(id)) Items.Add(id);
        }

        public static void ResetForTests() => Items.Clear();
    }

    /// <summary>M2 stub — flags / cleared encounters.</summary>
    public static class ProgressionService
    {
        private static readonly HashSet<string> Flags = new HashSet<string>();
        private static readonly HashSet<string> Cleared = new HashSet<string>();

        public static bool HasFlag(string flag) => Flags.Contains(flag);
        public static void SetFlag(string flag)
        {
            if (!string.IsNullOrEmpty(flag)) Flags.Add(flag);
        }

        public static void MarkCleared(string encounterId)
        {
            if (!string.IsNullOrEmpty(encounterId)) Cleared.Add(encounterId);
        }

        public static bool IsCleared(string encounterId) => Cleared.Contains(encounterId);

        public static void ApplyResult(EncounterResult result, string encounterId)
        {
            if (result == null) return;
            if (result.Won)
            {
                MarkCleared(encounterId);
                foreach (var f in result.Rewards.Flags) SetFlag(f);
                foreach (var item in result.Rewards.ItemIds) InventoryService.Grant(item);
            }
        }

        public static void ResetForTests()
        {
            Flags.Clear();
            Cleared.Clear();
        }
    }

    /// <summary>M2 stub — story beats.</summary>
    public static class StoryDirector
    {
        public static void NotifyEncounterCompleted(string encounterId, bool won)
        {
            Debug.Log($"[StoryDirector:stub] encounter={encounterId} won={won}");
        }
    }

    /// <summary>Older name for the world map entry point; forwards to <see cref="WorldMapService"/>.</summary>
    public static class StageMapService
    {
        public static bool IsAvailable => WorldMapService.IsAvailable;
        public static void OpenStage(string stageId) => WorldMapService.QuitToMap();
    }
}
