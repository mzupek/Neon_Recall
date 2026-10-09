using NeonRecall.Game.Pattern;
using NeonRecall.Progression;
using NeonRecall.Utilities;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// System for spawning visual power-up pickups during gameplay.
    /// Spawns pickups after round completion based on configurable chances.
    /// </summary>
    public class PowerUpSpawner : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private PowerUpRewardConfig _rewardConfig;

        [Header("Pickup Prefab")]
        [Tooltip("Prefab for visual power-up pickup (must have PowerUpPickup component).")]
        [SerializeField] private GameObject _pickupPrefab;

        [Header("Spawn Settings")]
        [Tooltip("Offset from tile center for pickup spawn position.")]
        [SerializeField] private Vector3 _spawnOffset = Vector3.zero;

        private PowerUpManager _powerUpManager;
        private PatternManager _patternManager;
        private ProgressionManager _progressionManager;
        private List<PowerUpPickup> _activePickups = new List<PowerUpPickup>();

        private void Awake()
        {
            if (_powerUpManager == null)
                _powerUpManager = FindObjectOfType<PowerUpManager>();

            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();

            if (_progressionManager == null)
                _progressionManager = FindObjectOfType<ProgressionManager>();

            // Subscribe to PatternManager's round complete event (not EventBus)
            if (_patternManager != null)
            {
                _patternManager.OnRoundComplete += OnRoundComplete;
            }
        }

        private void OnDestroy()
        {
            if (_patternManager != null)
            {
                _patternManager.OnRoundComplete -= OnRoundComplete;
            }
        }

        /// <summary>
        /// Called when a round completes - spawn pickup if chance succeeds.
        /// </summary>
        private void OnRoundComplete(int roundNumber)
        {
            if (_pickupPrefab == null) return;

            float spawnChance = _rewardConfig != null ? _rewardConfig.VisualPickupSpawnChance : 0.03f; // Default 3%
            int maxPickups = _rewardConfig != null ? _rewardConfig.MaxConcurrentPickups : 1; // Default 1

            // Check spawn chance
            if (Random.value > spawnChance) return;

            // Check max concurrent pickups
            CleanupDestroyedPickups();
            if (_activePickups.Count >= maxPickups) return;

            // Spawn pickup
            SpawnPickup();
        }

        /// <summary>
        /// Spawns a visual pickup at a random tile position.
        /// </summary>
        public void SpawnPickup()
        {
            if (_patternManager == null || _pickupPrefab == null) return;

            var tiles = _patternManager.Tiles;
            if (tiles == null || tiles.Count == 0) return;

            // Get random tile
            int randomIndex = Random.Range(0, tiles.Count);
            var randomTile = tiles[randomIndex];
            if (randomTile == null) return;

            // Spawn pickup at tile position
            Vector3 spawnPosition = randomTile.transform.position + _spawnOffset;
            GameObject pickupObj = Instantiate(_pickupPrefab, spawnPosition, Quaternion.identity);
            
            PowerUpPickup pickup = pickupObj.GetComponent<PowerUpPickup>();
            if (pickup == null)
            {
                pickup = pickupObj.AddComponent<PowerUpPickup>();
            }

            // Set random unlocked power-up type
            PowerUpType randomPowerUp = GetRandomUnlockedPowerUp();
            if (randomPowerUp != PowerUpType.Shield) // Shield is default fallback
            {
                pickup.SetPowerUp(randomPowerUp);
                _activePickups.Add(pickup);

                // Start lifetime
                float lifetime = _rewardConfig != null ? _rewardConfig.PickupLifetime : 10f; // Default 10 seconds
                pickup.StartLifetime(lifetime);

                Debug.Log($"[PowerUpSpawner] Spawned pickup: {randomPowerUp} at tile {randomTile.TileIndex}");
            }
            else
            {
                // No unlocked power-ups - destroy pickup
                Destroy(pickupObj);
            }
        }

        /// <summary>
        /// Gets a random unlocked power-up type for pickup.
        /// </summary>
        private PowerUpType GetRandomUnlockedPowerUp()
        {
            // Default pool if no config
            List<PowerUpType> defaultPool = new List<PowerUpType>
            {
                PowerUpType.Reveal,
                PowerUpType.SlowMo,
                PowerUpType.Skip,
                PowerUpType.ExtraLife,
                PowerUpType.Undo,
                PowerUpType.Predict
            };

            List<PowerUpType> rewardPool = defaultPool;
            if (_rewardConfig != null && _rewardConfig.RandomRewardPool != null && _rewardConfig.RandomRewardPool.Count > 0)
            {
                rewardPool = _rewardConfig.RandomRewardPool;
            }

            // Filter to only unlocked power-ups
            List<PowerUpType> unlockedPool = new List<PowerUpType>();
            foreach (var powerUpType in rewardPool)
            {
                if (_progressionManager == null || _progressionManager.IsPowerUpUnlocked(powerUpType))
                {
                    unlockedPool.Add(powerUpType);
                }
            }

            if (unlockedPool.Count == 0)
            {
                return rewardPool[0]; // Return first from pool if none unlocked
            }

            return unlockedPool[Random.Range(0, unlockedPool.Count)];
        }

        /// <summary>
        /// Cleans up destroyed pickups from active list.
        /// </summary>
        private void CleanupDestroyedPickups()
        {
            _activePickups.RemoveAll(pickup => pickup == null || pickup.IsCollected);
        }

        /// <summary>
        /// Manually spawns a pickup (for testing).
        /// </summary>
        public void SpawnPickupManually(PowerUpType powerUpType = PowerUpType.Reveal)
        {
            if (_patternManager == null || _pickupPrefab == null) return;

            var tiles = _patternManager.Tiles;
            if (tiles == null || tiles.Count == 0) return;

            int randomIndex = Random.Range(0, tiles.Count);
            var randomTile = tiles[randomIndex];
            if (randomTile == null) return;

            Vector3 spawnPosition = randomTile.transform.position + _spawnOffset;
            GameObject pickupObj = Instantiate(_pickupPrefab, spawnPosition, Quaternion.identity);
            
            PowerUpPickup pickup = pickupObj.GetComponent<PowerUpPickup>();
            if (pickup == null)
            {
                pickup = pickupObj.AddComponent<PowerUpPickup>();
            }

            pickup.SetPowerUp(powerUpType);
            _activePickups.Add(pickup);

            if (_rewardConfig != null)
            {
                pickup.StartLifetime(_rewardConfig.PickupLifetime);
            }

            Debug.Log($"[PowerUpSpawner] Manually spawned pickup: {powerUpType}");
        }
    }
}

