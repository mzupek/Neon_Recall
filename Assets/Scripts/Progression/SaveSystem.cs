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
            [Tooltip("Version number for save data structure. Increment when structure changes.")]
            public int saveDataVersion = 1;
            
            public ScoreData scoreData;
            public bool[] worldUnlocks;
            public int currentWorldIndex;
            
            [Tooltip("Highest round/depth reached across all runs.")]
            public int highestRoundReached = 0;
            
            [Tooltip("Unlocked power-up types (using PowerUpType enum values as strings for stability).")]
            public string[] unlockedPowerUps = new string[0];

            [Tooltip("True once the 50-level arcade campaign has been beaten (unlocks the ENDLESS menu entry).")]
            public bool campaignBeaten = false;

            [Tooltip("Highest arcade level ever reached (future achievement/leaderboard value).")]
            public int highestLevelReached = 0;

            [Tooltip("Best run score ever (future leaderboard value).")]
            public long bestScore = 0;

            [Tooltip("True once the one-time 'start with the last tile' hint for the Reverse modifier has been shown.")]
            public bool reverseHintShown = false;

            [Tooltip("Names of pattern shapes that have been seen by the player (for recognition system).")]
            public string[] seenShapeNames = new string[0];
        }

        private SaveData _currentSaveData;

        public event System.Action OnProgressSaved;
        public event System.Action OnProgressLoaded;

        private string GetSavePath()
        {
            return Path.Combine(Application.persistentDataPath, SAVE_FILE_NAME);
        }

        public void Save(ScoreData scoreData, bool[] worldUnlocks, int currentWorldIndex, int highestRoundReached = 0, string[] unlockedPowerUps = null)
        {
            // Preserve arcade stats and seen shapes already held in memory
            bool campaignBeaten = _currentSaveData != null && _currentSaveData.campaignBeaten;
            int highestLevelReached = _currentSaveData != null ? _currentSaveData.highestLevelReached : 0;
            long bestScore = _currentSaveData != null ? _currentSaveData.bestScore : 0;
            bool reverseHintShown = _currentSaveData != null && _currentSaveData.reverseHintShown;
            string[] seenShapeNames = _currentSaveData != null ? _currentSaveData.seenShapeNames : new string[0];

            _currentSaveData = new SaveData
            {
                saveDataVersion = 1,
                scoreData = scoreData,
                worldUnlocks = worldUnlocks,
                currentWorldIndex = currentWorldIndex,
                highestRoundReached = highestRoundReached,
                unlockedPowerUps = unlockedPowerUps ?? new string[0],
                campaignBeaten = campaignBeaten,
                highestLevelReached = highestLevelReached,
                bestScore = bestScore,
                reverseHintShown = reverseHintShown,
                seenShapeNames = seenShapeNames
            };

            WriteToDisk();
        }

        /// <summary>
        /// Persists arcade campaign stats (campaign beaten flag, highest level, best
        /// score). Values only ever ratchet upward - passing lower values is safe.
        /// </summary>
        public void SaveArcadeStats(bool campaignBeaten, int highestLevelReached, long bestScore)
        {
            if (_currentSaveData == null)
            {
                Load();
            }

            _currentSaveData.campaignBeaten |= campaignBeaten;
            _currentSaveData.highestLevelReached = Math.Max(_currentSaveData.highestLevelReached, highestLevelReached);
            _currentSaveData.bestScore = Math.Max(_currentSaveData.bestScore, bestScore);

            WriteToDisk();
        }

        /// <summary>
        /// Persists that the one-time Reverse modifier hint has been shown.
        /// </summary>
        public void SaveReverseHintShown()
        {
            if (_currentSaveData == null)
            {
                Load();
            }

            _currentSaveData.reverseHintShown = true;
            WriteToDisk();
        }

        /// <summary>
        /// Persists that a pattern shape has been seen by the player.
        /// </summary>
        public void SaveSeenShape(string shapeName)
        {
            if (_currentSaveData == null)
            {
                Load();
            }

            // Check if already seen
            if (_currentSaveData.seenShapeNames != null)
            {
                foreach (string seen in _currentSaveData.seenShapeNames)
                {
                    if (seen == shapeName)
                    {
                        return; // Already seen
                    }
                }
            }

            // Add to seen list
            string[] oldSeen = _currentSaveData.seenShapeNames ?? new string[0];
            string[] newSeen = new string[oldSeen.Length + 1];
            oldSeen.CopyTo(newSeen, 0);
            newSeen[oldSeen.Length] = shapeName;
            _currentSaveData.seenShapeNames = newSeen;

            WriteToDisk();
        }

        /// <summary>
        /// Checks if a pattern shape has been seen before.
        /// </summary>
        public bool IsShapeSeen(string shapeName)
        {
            if (_currentSaveData == null || _currentSaveData.seenShapeNames == null)
            {
                return false;
            }

            foreach (string seen in _currentSaveData.seenShapeNames)
            {
                if (seen == shapeName)
                {
                    return true;
                }
            }

            return false;
        }

        private void WriteToDisk()
        {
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

        /// <summary>
        /// Legacy save method for backward compatibility.
        /// </summary>
        public void SaveLegacy(ScoreData scoreData, bool[] worldUnlocks, int currentWorldIndex)
        {
            Save(scoreData, worldUnlocks, currentWorldIndex, 0, null);
        }

        public SaveData Load()
        {
            string path = GetSavePath();

            if (!File.Exists(path))
            {
                Debug.Log("No save file found, creating new save data.");
                _currentSaveData = new SaveData
                {
                    saveDataVersion = 1,
                    highestRoundReached = 0,
                    unlockedPowerUps = new string[0],
                    seenShapeNames = new string[0]
                };
                return _currentSaveData;
            }

            try
            {
                string json = File.ReadAllText(path);
                _currentSaveData = JsonUtility.FromJson<SaveData>(json);
                
                // Handle version migration if needed
                if (_currentSaveData.saveDataVersion == 0)
                {
                    // Migrate old save data
                    _currentSaveData.saveDataVersion = 1;
                    if (_currentSaveData.highestRoundReached == 0 && _currentSaveData.unlockedPowerUps == null)
                    {
                        _currentSaveData.highestRoundReached = 0;
                        _currentSaveData.unlockedPowerUps = new string[0];
                    }
                }

                // Ensure seenShapeNames is initialized (for backward compatibility)
                if (_currentSaveData.seenShapeNames == null)
                {
                    _currentSaveData.seenShapeNames = new string[0];
                }
                
                OnProgressLoaded?.Invoke();
                return _currentSaveData;
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to load game data: {e.Message}");
                _currentSaveData = new SaveData
                {
                    saveDataVersion = 1,
                    highestRoundReached = 0,
                    unlockedPowerUps = new string[0],
                    seenShapeNames = new string[0]
                };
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

