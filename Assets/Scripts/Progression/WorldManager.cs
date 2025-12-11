using System.Collections.Generic;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Progression
{
    /// <summary>
    /// Manages world selection, unlock logic, and world switching.
    /// Handles world progression and theme application.
    /// </summary>
    public class WorldManager : MonoBehaviour, IProgressionTracker
    {
        [SerializeField] private List<WorldData> _worlds = new List<WorldData>();
        [SerializeField] private int _currentWorldIndex = 0;

        private bool[] _worldUnlocks;

        public WorldData CurrentWorld => _currentWorldIndex >= 0 && _currentWorldIndex < _worlds.Count 
            ? _worlds[_currentWorldIndex] 
            : null;

        public event System.Action<WorldData> OnWorldUnlocked;
        public event System.Action<WorldData> OnWorldChanged;

        private void Awake()
        {
            InitializeWorldUnlocks();
            LoadWorldUnlocks();
        }

        private void InitializeWorldUnlocks()
        {
            _worldUnlocks = new bool[_worlds.Count];
            if (_worlds.Count > 0)
            {
                _worldUnlocks[0] = true; // First world always unlocked
                _worlds[0].Unlock();
            }
        }

        public void LoadWorldUnlocks()
        {
            SaveSystem saveSystem = FindObjectOfType<SaveSystem>();
            if (saveSystem != null)
            {
                var saveData = saveSystem.Load();
                if (saveData.worldUnlocks != null && saveData.worldUnlocks.Length == _worlds.Count)
                {
                    _worldUnlocks = saveData.worldUnlocks;
                    for (int i = 0; i < _worlds.Count; i++)
                    {
                        if (_worldUnlocks[i])
                        {
                            _worlds[i].Unlock();
                        }
                    }
                }
            }
        }

        public void SelectWorld(int worldIndex)
        {
            if (worldIndex < 0 || worldIndex >= _worlds.Count) return;
            if (!IsWorldUnlocked(_worlds[worldIndex])) return;

            _currentWorldIndex = worldIndex;
            OnWorldChanged?.Invoke(_worlds[worldIndex]);
        }

        public void OnLevelCompleted()
        {
            // Check if next world should be unlocked
            if (_currentWorldIndex + 1 < _worlds.Count)
            {
                UnlockWorld(_worlds[_currentWorldIndex + 1]);
            }
        }

        void IProgressionTracker.OnWorldUnlocked(WorldData world)
        {
            UnlockWorldInternal(world);
        }

        private void UnlockWorldInternal(WorldData world)
        {
            int index = _worlds.IndexOf(world);
            if (index >= 0 && index < _worldUnlocks.Length)
            {
                _worldUnlocks[index] = true;
                world.Unlock();
                OnWorldUnlocked?.Invoke(world);
                EventBus.PublishWorldUnlocked(world);
            }
        }

        public bool IsWorldUnlocked(WorldData world)
        {
            int index = _worlds.IndexOf(world);
            if (index < 0 || index >= _worldUnlocks.Length) return false;
            return _worldUnlocks[index] || world.IsUnlocked;
        }

        public void UnlockWorld(WorldData world)
        {
            UnlockWorldInternal(world);
        }
    }
}

