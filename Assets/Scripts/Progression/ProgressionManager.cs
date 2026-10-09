using NeonRecall.Game.Run;
using NeonRecall.PowerUps;
using NeonRecall.Utilities;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NeonRecall.Progression
{
    /// <summary>
    /// Centralizes progression tracking including highest round, unlocked themes, and unlocked power-ups.
    /// Integrates with SaveSystem for persistence.
    /// Exposes clean API for UI.
    /// </summary>
    public class ProgressionManager : MonoBehaviour
    {
        [Header("System References")]
        [SerializeField] private SaveSystem _saveSystem;

        [Header("Unlock Configuration")]
        [SerializeField] private List<WorldData> _allThemes = new List<WorldData>();
        [SerializeField] private int _highestRoundReached = 0;

        // Unlock tracking
        private HashSet<string> _unlockedPowerUpTypes = new HashSet<string>(); // Using string for stability
        private HashSet<WorldData> _unlockedThemes = new HashSet<WorldData>();

        // Arcade campaign stats (persisted; future Game Center / Play Games values)
        private bool _campaignBeaten;
        private int _highestLevelReached;
        private long _bestScore;

        // One-time teaching hint for the Reverse modifier (persisted per install)
        private bool _reverseHintShown;

        public int HighestRoundReached => _highestRoundReached;
        public HashSet<string> UnlockedPowerUpTypes => _unlockedPowerUpTypes;
        public HashSet<WorldData> UnlockedThemes => _unlockedThemes;
        public bool CampaignBeaten => _campaignBeaten;
        public int HighestLevelReached => _highestLevelReached;
        public long BestScore => _bestScore;
        public bool ReverseHintShown => _reverseHintShown;

        /// <summary>
        /// Marks the one-time Reverse modifier hint as shown and persists it.
        /// </summary>
        public void MarkReverseHintShown()
        {
            if (_reverseHintShown)
            {
                return;
            }

            _reverseHintShown = true;
            if (_saveSystem != null)
            {
                _saveSystem.SaveReverseHintShown();
            }
        }

        public event System.Action<int> OnHighestRoundUpdated;
        public event System.Action<WorldData> OnThemeUnlocked;
        public event System.Action<PowerUpType> OnPowerUpUnlocked;
        public event System.Action<WorldData> OnWorldCompletedEvent;

        private void Awake()
        {
            if (_saveSystem == null)
                _saveSystem = FindObjectOfType<SaveSystem>();

            // Subscribe to run completion events
            EventBus.OnRunCompleted += OnRunCompleted;
            EventBus.OnWorldUnlocked += OnWorldUnlocked;
            EventBus.OnRunEnded += OnRunEnded;
            EventBus.OnCampaignCompleted += OnCampaignCompleted;

            // Load progression data
            LoadProgression();
        }

        private void OnDestroy()
        {
            EventBus.OnRunCompleted -= OnRunCompleted;
            EventBus.OnWorldUnlocked -= OnWorldUnlocked;
            EventBus.OnRunEnded -= OnRunEnded;
            EventBus.OnCampaignCompleted -= OnCampaignCompleted;
        }

        /// <summary>
        /// Run-ended platform hook: ratchets best score / highest level and persists.
        /// The future Game Center / Play Games layer submits these same values.
        /// </summary>
        private void OnRunEnded(long finalScore, int highestLevel, float durationSeconds)
        {
            bool changed = false;

            if (finalScore > _bestScore)
            {
                _bestScore = finalScore;
                changed = true;
            }

            if (highestLevel > _highestLevelReached)
            {
                _highestLevelReached = highestLevel;
                changed = true;
            }

            if (changed)
            {
                SaveArcadeStats();
                Debug.Log($"[ProgressionManager] Run ended - bestScore={_bestScore}, highestLevelReached={_highestLevelReached}");
            }
        }

        /// <summary>
        /// Campaign completed platform hook: persists the unlock for ENDLESS mode.
        /// </summary>
        private void OnCampaignCompleted()
        {
            if (_campaignBeaten)
            {
                return;
            }

            _campaignBeaten = true;
            SaveArcadeStats();
            Debug.Log("[ProgressionManager] Campaign beaten - ENDLESS mode unlocked.");
        }

        private void SaveArcadeStats()
        {
            if (_saveSystem != null)
            {
                _saveSystem.SaveArcadeStats(_campaignBeaten, _highestLevelReached, _bestScore);
            }
        }

        /// <summary>
        /// Called when a run completes - tracks highest round reached.
        /// </summary>
        private void OnRunCompleted(RunController runController)
        {
            if (runController != null)
            {
                int currentDepth = runController.CurrentDepth;
                if (currentDepth > _highestRoundReached)
                {
                    _highestRoundReached = currentDepth;
                    OnHighestRoundUpdated?.Invoke(_highestRoundReached);
                    Debug.Log($"[ProgressionManager] New highest round reached: {_highestRoundReached}");
                    
                    // Save progression (non-blocking)
                    SaveProgression();
                }

                // Check milestone rewards (PowerUpRewardSystem will handle this via event subscription)
                // The event is already published, so PowerUpRewardSystem will check milestones automatically
            }
        }

        /// <summary>
        /// Called when a world/theme is unlocked.
        /// </summary>
        private void OnWorldUnlocked(WorldData world)
        {
            if (world != null && !_unlockedThemes.Contains(world))
            {
                _unlockedThemes.Add(world);
                OnThemeUnlocked?.Invoke(world);
                Debug.Log($"[ProgressionManager] Theme unlocked: {world.WorldName}");
                
                // Save progression (non-blocking)
                SaveProgression();
            }
        }

        /// <summary>
        /// Checks if a theme is unlocked.
        /// </summary>
        public bool IsThemeUnlocked(WorldData theme)
        {
            if (theme == null) return false;
            return _unlockedThemes.Contains(theme) || theme.IsUnlocked;
        }

        /// <summary>
        /// Unlocks a theme.
        /// </summary>
        public void UnlockTheme(WorldData theme)
        {
            if (theme == null) return;

            if (!_unlockedThemes.Contains(theme))
            {
                _unlockedThemes.Add(theme);
                theme.Unlock();
                OnThemeUnlocked?.Invoke(theme);
                Debug.Log($"[ProgressionManager] Theme unlocked: {theme.WorldName}");
                
                // Save progression (non-blocking)
                SaveProgression();
            }
        }

        /// <summary>
        /// Called when a world is completed (all levels in that world finished).
        /// Unlocks the next world's theme.
        /// </summary>
        public void OnWorldCompleted(WorldData completedWorld)
        {
            if (completedWorld == null)
            {
                Debug.LogWarning("[ProgressionManager] Cannot complete null world.");
                return;
            }

            Debug.Log($"[ProgressionManager] World completed: {completedWorld.WorldName}");

            // Fire world completed event
            OnWorldCompletedEvent?.Invoke(completedWorld);

            // Unlock next world's theme (World N+1)
            int nextWorldIndex = completedWorld.WorldIndex + 1;
            if (nextWorldIndex < _allThemes.Count && _allThemes[nextWorldIndex] != null)
            {
                WorldData nextWorld = _allThemes[nextWorldIndex];
                UnlockTheme(nextWorld);
                Debug.Log($"[ProgressionManager] Next world theme unlocked: {nextWorld.WorldName}");
            }
        }

        /// <summary>
        /// Returns the highest unlocked theme (by WorldIndex).
        /// Used for default theme selection in Endless Arcade mode.
        /// </summary>
        public WorldData GetHighestUnlockedTheme()
        {
            WorldData highestTheme = null;
            int highestIndex = -1;

            // Check unlocked themes
            foreach (WorldData theme in _unlockedThemes)
            {
                if (theme != null && theme.WorldIndex > highestIndex)
                {
                    highestIndex = theme.WorldIndex;
                    highestTheme = theme;
                }
            }

            // Also check if World 1 is always unlocked (default)
            if (_allThemes != null && _allThemes.Count > 0 && _allThemes[0] != null)
            {
                if (_allThemes[0].IsUnlocked && (_allThemes[0].WorldIndex > highestIndex || highestTheme == null))
                {
                    highestTheme = _allThemes[0];
                    highestIndex = _allThemes[0].WorldIndex;
                }
            }

            return highestTheme;
        }

        /// <summary>
        /// Checks if a power-up type is unlocked.
        /// </summary>
        public bool IsPowerUpUnlocked(PowerUpType powerUpType)
        {
            string typeString = powerUpType.ToString();
            return _unlockedPowerUpTypes.Contains(typeString);
        }

        /// <summary>
        /// Unlocks a power-up type.
        /// </summary>
        public void UnlockPowerUp(PowerUpType powerUpType)
        {
            string typeString = powerUpType.ToString();
            
            if (!_unlockedPowerUpTypes.Contains(typeString))
            {
                _unlockedPowerUpTypes.Add(typeString);
                OnPowerUpUnlocked?.Invoke(powerUpType);
                Debug.Log($"[ProgressionManager] Power-up unlocked: {powerUpType}");
                
                // Save progression (non-blocking)
                SaveProgression();
            }
        }

        /// <summary>
        /// Loads progression data from SaveSystem.
        /// </summary>
        private void LoadProgression()
        {
            if (_saveSystem == null)
            {
                Debug.LogWarning("[ProgressionManager] SaveSystem not found - cannot load progression.");
                return;
            }

            var saveData = _saveSystem.Load();
            
            // Load highest round
            _highestRoundReached = saveData.highestRoundReached;

            // Load arcade campaign stats
            _campaignBeaten = saveData.campaignBeaten;
            _highestLevelReached = saveData.highestLevelReached;
            _bestScore = saveData.bestScore;
            _reverseHintShown = saveData.reverseHintShown;

            // Load unlocked power-ups
            _unlockedPowerUpTypes.Clear();
            if (saveData.unlockedPowerUps != null)
            {
                foreach (string powerUpTypeString in saveData.unlockedPowerUps)
                {
                    _unlockedPowerUpTypes.Add(powerUpTypeString);
                }
            }

            // Load unlocked themes (from worldUnlocks array)
            _unlockedThemes.Clear();
            if (saveData.worldUnlocks != null && _allThemes != null)
            {
                for (int i = 0; i < Mathf.Min(saveData.worldUnlocks.Length, _allThemes.Count); i++)
                {
                    if (saveData.worldUnlocks[i] && _allThemes[i] != null)
                    {
                        _unlockedThemes.Add(_allThemes[i]);
                        _allThemes[i].Unlock();
                    }
                }
            }

            // Ensure World 1 is always unlocked (default)
            if (_allThemes != null && _allThemes.Count > 0 && _allThemes[0] != null)
            {
                if (!_unlockedThemes.Contains(_allThemes[0]))
                {
                    _unlockedThemes.Add(_allThemes[0]);
                    _allThemes[0].Unlock();
                }
            }

            Debug.Log($"[ProgressionManager] Progression loaded - Highest round: {_highestRoundReached}, Unlocked power-ups: {_unlockedPowerUpTypes.Count}, Unlocked themes: {_unlockedThemes.Count}");
        }

        /// <summary>
        /// Saves progression data to SaveSystem (non-blocking coroutine).
        /// </summary>
        private void SaveProgression()
        {
            if (_saveSystem == null)
            {
                Debug.LogWarning("[ProgressionManager] SaveSystem not found - cannot save progression.");
                return;
            }

            // Convert unlocked themes to bool array
            bool[] worldUnlocks = new bool[_allThemes.Count];
            for (int i = 0; i < _allThemes.Count; i++)
            {
                worldUnlocks[i] = _unlockedThemes.Contains(_allThemes[i]);
            }

            // Convert unlocked power-ups to string array
            string[] unlockedPowerUps = _unlockedPowerUpTypes.ToArray();

            // Get current world index (if available)
            int currentWorldIndex = 0;
            // TODO: Get from WorldManager if available

            // Get score data (if available)
            var scoreData = new Scoring.ScoreData(); // Default empty score data
            // TODO: Get from ScoringSystem if available

            // Save using coroutine to avoid blocking
            StartCoroutine(SaveProgressionCoroutine(scoreData, worldUnlocks, currentWorldIndex, unlockedPowerUps));
        }

        /// <summary>
        /// Coroutine for non-blocking save operation.
        /// </summary>
        private IEnumerator SaveProgressionCoroutine(Scoring.ScoreData scoreData, bool[] worldUnlocks, int currentWorldIndex, string[] unlockedPowerUps)
        {
            // Yield to allow frame to complete before saving
            yield return null;

            // Save using extended SaveSystem.Save() method
            if (_saveSystem != null)
            {
                _saveSystem.Save(scoreData, worldUnlocks, currentWorldIndex, _highestRoundReached, unlockedPowerUps);
                Debug.Log("[ProgressionManager] Progression saved successfully.");
            }
        }
    }
}

