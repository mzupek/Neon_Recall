using NeonRecall.Scoring;
using NeonRecall.Utilities;
using System;
using System.IO;
using UnityEngine;

namespace NeonRecall.Progression
{
    /// <summary>
    /// Handles save/load functionality using JSON serialization.
    /// Manages persistent game data including scores, unlocks, and settings.
    /// </summary>
    public class SaveSystem : MonoBehaviour
    {
        private const string SAVE_FILE_NAME = "neonrecall_save.json";

        [Serializable]
        public class SaveData
        {
            public ScoreData scoreData;
            public bool[] worldUnlocks;
            public int currentWorldIndex;
        }

        private SaveData _currentSaveData;

        public event System.Action OnProgressSaved;
        public event System.Action OnProgressLoaded;

        private string GetSavePath()
        {
            return Path.Combine(Application.persistentDataPath, SAVE_FILE_NAME);
        }

        public void Save(ScoreData scoreData, bool[] worldUnlocks, int currentWorldIndex)
        {
            _currentSaveData = new SaveData
            {
                scoreData = scoreData,
                worldUnlocks = worldUnlocks,
                currentWorldIndex = currentWorldIndex
            };

            string json = JsonUtility.ToJson(_currentSaveData, true);
            string path = GetSavePath();

            try
            {
                File.WriteAllText(path, json);
                OnProgressSaved?.Invoke();
                EventBus.PublishProgressSaved();
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to save game data: {e.Message}");
            }
        }

        public SaveData Load()
        {
            string path = GetSavePath();

            if (!File.Exists(path))
            {
                Debug.Log("No save file found, creating new save data.");
                _currentSaveData = new SaveData();
                return _currentSaveData;
            }

            try
            {
                string json = File.ReadAllText(path);
                _currentSaveData = JsonUtility.FromJson<SaveData>(json);
                OnProgressLoaded?.Invoke();
                return _currentSaveData;
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to load game data: {e.Message}");
                _currentSaveData = new SaveData();
                return _currentSaveData;
            }
        }

        public void DeleteSave()
        {
            string path = GetSavePath();
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}

