using System.Collections.Generic;
using NeonRecall.Game.Config;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Manages power-up lifecycle, activation queue, and effect application.
    /// Coordinates power-up collection, activation, and expiration.
    /// Supports UI-triggered activation, cooldowns, and inventory tracking.
    /// </summary>
    public class PowerUpManager : MonoBehaviour
    {
        [SerializeField] private List<PowerUpBase> _activePowerUps = new List<PowerUpBase>();
        [SerializeField] private GameplayFeatureFlags _featureFlags;
        
        [Header("Power-Up Inventory")]
        [Tooltip("Power-up ScriptableObject assets available for activation.")]
        [SerializeField] private List<PowerUpBase> _powerUpInventory = new List<PowerUpBase>();
        
        [Header("Cooldown Settings")]
        [Tooltip("Default cooldown duration in seconds for power-ups without specific cooldown.")]
        [SerializeField] private float _defaultCooldownDuration = 10f;

        // Cooldown tracking: PowerUpType -> remaining cooldown time
        private Dictionary<PowerUpType, float> _cooldowns = new Dictionary<PowerUpType, float>();
        
        // Inventory tracking: PowerUpType -> count available
        private Dictionary<PowerUpType, int> _inventoryCounts = new Dictionary<PowerUpType, int>();

        public List<PowerUpBase> ActivePowerUps => _activePowerUps;
        public Dictionary<PowerUpType, float> Cooldowns => _cooldowns;
        public Dictionary<PowerUpType, int> InventoryCounts => _inventoryCounts;

        public event System.Action<PowerUpBase> OnPowerUpActivated;
        public event System.Action<PowerUpBase> OnPowerUpExpired;
        public event System.Action<PowerUpBase> OnPowerUpCollected;
        public event System.Action<PowerUpType, float> OnCooldownUpdated;
        public event System.Action<PowerUpType, int> OnInventoryUpdated;

        private void Awake()
        {
            // Initialize inventory counts from assigned power-ups
            InitializeInventory();
        }

        /// <summary>
        /// Context menu to auto-populate inventory from all PowerUpBase assets in the project.
        /// Use this if dragging assets into the list doesn't work.
        /// </summary>
        [ContextMenu("Auto-Populate Inventory From Assets")]
        private void AutoPopulateInventoryFromAssets()
        {
            #if UNITY_EDITOR
            _powerUpInventory.Clear();
            
            // Find all PowerUpBase assets in the project
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:PowerUpBase");
            
            foreach (string guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                PowerUpBase powerUp = UnityEditor.AssetDatabase.LoadAssetAtPath<PowerUpBase>(path);
                
                if (powerUp != null && !_powerUpInventory.Contains(powerUp))
                {
                    _powerUpInventory.Add(powerUp);
                    Debug.Log($"[PowerUpManager] Added {powerUp.name} to inventory");
                }
            }
            
            InitializeInventory();
            Debug.Log($"[PowerUpManager] Auto-populated inventory with {_powerUpInventory.Count} power-ups");
            
            UnityEditor.EditorUtility.SetDirty(this);
            #else
            Debug.LogWarning("[PowerUpManager] Auto-populate only works in Unity Editor");
            #endif
        }

        private void Update()
        {
            if (!ArePowerUpsEnabled())
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            UpdateActivePowerUps(deltaTime);
            UpdateCooldowns(deltaTime);
        }

        private bool ArePowerUpsEnabled()
        {
            return _featureFlags == null || _featureFlags.powerUpsEnabled;
        }

        public void SetFeatureFlags(GameplayFeatureFlags featureFlags)
        {
            _featureFlags = featureFlags;
        }

        /// <summary>
        /// Maps PowerUpBase instance types to PowerUpType enum values.
        /// </summary>
        private PowerUpType GetPowerUpType(PowerUpBase powerUp)
        {
            if (powerUp == null) return PowerUpType.Shield; // Default fallback

            // Map class types to PowerUpType enum
            System.Type powerUpType = powerUp.GetType();
            
            if (powerUpType == typeof(ShieldPowerUp)) return PowerUpType.Shield;
            if (powerUpType == typeof(RewindPowerUp)) return PowerUpType.Rewind;
            if (powerUpType == typeof(TempoFreezePowerUp)) return PowerUpType.TempoFreeze;
            if (powerUpType == typeof(SecondChancePowerUp)) return PowerUpType.ExtraLife; // SecondChance maps to ExtraLife
            if (powerUpType == typeof(RecallTracePowerUp)) return PowerUpType.Reveal; // RecallTrace maps to Reveal
            
            // New power-ups (will be created)
            if (powerUpType.Name == "RevealPowerUp") return PowerUpType.Reveal;
            if (powerUpType.Name == "SlowMoPowerUp") return PowerUpType.SlowMo;
            if (powerUpType.Name == "SkipPowerUp") return PowerUpType.Skip;
            if (powerUpType.Name == "ExtraLifePowerUp") return PowerUpType.ExtraLife;
            if (powerUpType.Name == "UndoPowerUp") return PowerUpType.Undo;
            if (powerUpType.Name == "PredictPowerUp") return PowerUpType.Predict;

            // Note: PowerUpData is a separate ScriptableObject class, not a PowerUpBase subclass
            // So we can't cast PowerUpBase to PowerUpData - they're unrelated types
            // All power-ups should be PowerUpBase subclasses (RevealPowerUp, SlowMoPowerUp, etc.)

            Debug.LogWarning($"[PowerUpManager] Unknown power-up type: {powerUpType.Name}. Defaulting to Shield.");
            return PowerUpType.Shield;
        }

        /// <summary>
        /// Initializes inventory counts from assigned power-up assets.
        /// </summary>
        private void InitializeInventory()
        {
            _inventoryCounts.Clear();
            foreach (var powerUp in _powerUpInventory)
            {
                if (powerUp != null)
                {
                    PowerUpType type = GetPowerUpType(powerUp);
                    if (!_inventoryCounts.ContainsKey(type))
                    {
                        _inventoryCounts[type] = 0;
                    }
                    _inventoryCounts[type]++;
                }
            }
        }

        public void CollectPowerUp(PowerUpBase powerUp)
        {
            if (!ArePowerUpsEnabled()) return;
            if (powerUp == null) return;

            OnPowerUpCollected?.Invoke(powerUp);
            EventBus.PublishPowerUpCollected(powerUp);
            ActivatePowerUp(powerUp);
        }

        /// <summary>
        /// Activates a power-up by type (UI-triggered activation).
        /// Checks cooldown and inventory before activating.
        /// </summary>
        public bool ActivatePowerUpByType(PowerUpType powerUpType)
        {
            if (!ArePowerUpsEnabled())
            {
                return false;
            }

            Debug.Log($"[PowerUpManager] ===== ActivatePowerUpByType CALLED: {powerUpType} =====");
            
            // Check if power-up is on cooldown
            bool onCooldown = IsOnCooldown(powerUpType);
            
            if (onCooldown)
            {
                float cooldownRemaining = GetCooldownRemaining(powerUpType);
                Debug.Log($"[PowerUpManager] ✗ Cannot activate {powerUpType} - still on cooldown ({cooldownRemaining:F2}s remaining).");
                return false;
            }

            // Check if power-up is available in inventory
            bool hasInInventory = HasPowerUpInInventory(powerUpType);
            int inventoryCount = GetInventoryCount(powerUpType);
            
            if (!hasInInventory)
            {
                Debug.Log($"[PowerUpManager] ✗ Cannot activate {powerUpType} - not in inventory (count: {inventoryCount}).");
                return false;
            }

            // Find power-up asset from inventory
            PowerUpBase powerUpAsset = FindPowerUpAsset(powerUpType);
            
            if (powerUpAsset == null)
            {
                Debug.LogWarning($"[PowerUpManager] ✗ Power-up asset not found for type {powerUpType}.");
                return false;
            }

            Debug.Log($"[PowerUpManager] Found power-up asset: {powerUpAsset.name}");

            // Create instance and activate (ScriptableObject.Instantiate for proper cloning)
            PowerUpBase powerUpInstance = ScriptableObject.Instantiate(powerUpAsset) as PowerUpBase;
            if (powerUpInstance == null)
            {
                Debug.LogError($"[PowerUpManager] ✗ Failed to instantiate power-up asset: {powerUpType}");
                return false;
            }

            Debug.Log($"[PowerUpManager] Instantiated power-up instance: {powerUpInstance.name}");
            ActivatePowerUp(powerUpInstance);

            // Consume from inventory
            ConsumePowerUpFromInventory(powerUpType);
            Debug.Log($"[PowerUpManager] Consumed {powerUpType} from inventory. Remaining: {GetInventoryCount(powerUpType)}");

            // Start cooldown
            StartCooldown(powerUpType, _defaultCooldownDuration);
            Debug.Log($"[PowerUpManager] Started cooldown for {powerUpType} ({_defaultCooldownDuration}s)");

            Debug.Log($"[PowerUpManager] ✓ Successfully activated {powerUpType}");
            
            return true;
        }

        /// <summary>
        /// Activates a power-up instance (internal method).
        /// </summary>
        public void ActivatePowerUp(PowerUpBase powerUp)
        {
            if (!ArePowerUpsEnabled()) return;
            if (powerUp == null)
            {
                Debug.LogWarning("[PowerUpManager] ActivatePowerUp called with null power-up!");
                return;
            }

            Debug.Log($"[PowerUpManager] ===== ActivatePowerUp: {powerUp.name} (Type: {GetPowerUpType(powerUp)}) =====");
            Debug.Log($"[PowerUpManager] Power-up Duration: {powerUp.Duration}s, Icon: {(powerUp.Icon != null ? powerUp.Icon.name : "NULL")}");

            powerUp.Activate(gameObject);
            Debug.Log($"[PowerUpManager] Power-up.Activate() called. IsActive: {powerUp.IsActive}");
            
            _activePowerUps.Add(powerUp);
            Debug.Log($"[PowerUpManager] Added to active power-ups list. Total active: {_activePowerUps.Count}");

            Debug.Log($"[PowerUpManager] Invoking OnPowerUpActivated event (subscribers: {OnPowerUpActivated?.GetInvocationList().Length ?? 0})");
            OnPowerUpActivated?.Invoke(powerUp);
            
            Debug.Log($"[PowerUpManager] Publishing EventBus.PublishPowerUpActivated");
            EventBus.PublishPowerUpActivated(powerUp);
            
            Debug.Log($"[PowerUpManager] ✓ Power-up activation complete: {powerUp.name}");
            
            // TODO: Hook for VFX/SFX - fire event for visual/audio feedback
            // EventBus.PublishPowerUpActivatedVFX(powerUp);
        }

        public void DeactivatePowerUp(PowerUpBase powerUp)
        {
            if (!ArePowerUpsEnabled()) return;
            if (powerUp == null || !_activePowerUps.Contains(powerUp)) return;

            powerUp.Deactivate();
            _activePowerUps.Remove(powerUp);

            OnPowerUpExpired?.Invoke(powerUp);
            EventBus.PublishPowerUpExpired(powerUp);
        }

        public bool HasActivePowerUp(System.Type powerUpType)
        {
            return _activePowerUps.Exists(p => p.GetType() == powerUpType);
        }

        public T GetActivePowerUp<T>() where T : PowerUpBase
        {
            return _activePowerUps.Find(p => p is T) as T;
        }

        public bool CheckShield()
        {
            if (!ArePowerUpsEnabled()) return false;
            ShieldPowerUp shield = GetActivePowerUp<ShieldPowerUp>();
            if (shield != null && shield.IsActive)
            {
                return shield.AbsorbFailure();
            }
            return false;
        }

        /// <summary>
        /// Checks if a power-up type is currently on cooldown.
        /// </summary>
        public bool IsOnCooldown(PowerUpType powerUpType)
        {
            return _cooldowns.ContainsKey(powerUpType) && _cooldowns[powerUpType] > 0f;
        }

        /// <summary>
        /// Gets the remaining cooldown time for a power-up type.
        /// </summary>
        public float GetCooldownRemaining(PowerUpType powerUpType)
        {
            return _cooldowns.ContainsKey(powerUpType) ? _cooldowns[powerUpType] : 0f;
        }

        /// <summary>
        /// Starts a cooldown for a power-up type.
        /// </summary>
        private void StartCooldown(PowerUpType powerUpType, float duration)
        {
            _cooldowns[powerUpType] = duration;
            OnCooldownUpdated?.Invoke(powerUpType, duration);
        }

        /// <summary>
        /// Updates all active cooldowns.
        /// </summary>
        private void UpdateCooldowns(float deltaTime)
        {
            var keysToUpdate = new List<PowerUpType>(_cooldowns.Keys);
            foreach (var powerUpType in keysToUpdate)
            {
                if (_cooldowns[powerUpType] > 0f)
                {
                    _cooldowns[powerUpType] -= deltaTime;
                    if (_cooldowns[powerUpType] <= 0f)
                    {
                        _cooldowns[powerUpType] = 0f;
                    }
                    OnCooldownUpdated?.Invoke(powerUpType, _cooldowns[powerUpType]);
                }
            }
        }

        /// <summary>
        /// Checks if a power-up type is available in inventory.
        /// </summary>
        public bool HasPowerUpInInventory(PowerUpType powerUpType)
        {
            return _inventoryCounts.ContainsKey(powerUpType) && _inventoryCounts[powerUpType] > 0;
        }

        /// <summary>
        /// Gets the count of a power-up type in inventory.
        /// </summary>
        public int GetInventoryCount(PowerUpType powerUpType)
        {
            return _inventoryCounts.ContainsKey(powerUpType) ? _inventoryCounts[powerUpType] : 0;
        }

        /// <summary>
        /// Adds a power-up to inventory.
        /// </summary>
        public void AddPowerUpToInventory(PowerUpType powerUpType, int count = 1)
        {
            if (!ArePowerUpsEnabled()) return;
            Debug.Log($"[PowerUpManager] ===== AddPowerUpToInventory CALLED: {powerUpType}, count={count} =====");
            
            if (!_inventoryCounts.ContainsKey(powerUpType))
            {
                _inventoryCounts[powerUpType] = 0;
            }
            
            int oldCount = _inventoryCounts[powerUpType];
            _inventoryCounts[powerUpType] += count;
            int newCount = _inventoryCounts[powerUpType];
            
            Debug.Log($"[PowerUpManager] Inventory updated - {powerUpType}: {oldCount} → {newCount}");
            Debug.Log($"[PowerUpManager] Publishing OnInventoryUpdated event. Subscribers: {OnInventoryUpdated?.GetInvocationList().Length ?? 0}");
            
            OnInventoryUpdated?.Invoke(powerUpType, newCount);
            Debug.Log($"[PowerUpManager] ✓ OnInventoryUpdated event published for {powerUpType} (count: {newCount})");
        }

        /// <summary>
        /// Consumes a power-up from inventory.
        /// </summary>
        private void ConsumePowerUpFromInventory(PowerUpType powerUpType)
        {
            if (_inventoryCounts.ContainsKey(powerUpType) && _inventoryCounts[powerUpType] > 0)
            {
                _inventoryCounts[powerUpType]--;
                OnInventoryUpdated?.Invoke(powerUpType, _inventoryCounts[powerUpType]);
            }
        }

        /// <summary>
        /// Finds a power-up asset from inventory by type.
        /// </summary>
        public PowerUpBase FindPowerUpAsset(PowerUpType powerUpType)
        {
            foreach (var powerUp in _powerUpInventory)
            {
                if (powerUp != null && GetPowerUpType(powerUp) == powerUpType)
                {
                    return powerUp;
                }
            }
            return null;
        }

        private void UpdateActivePowerUps(float deltaTime)
        {
            for (int i = _activePowerUps.Count - 1; i >= 0; i--)
            {
                if (_activePowerUps[i] != null)
                {
                    _activePowerUps[i].UpdateEffect(deltaTime);
                    if (!_activePowerUps[i].IsActive)
                    {
                        _activePowerUps.RemoveAt(i);
                    }
                }
            }
        }

        // Wrapper methods for Unity button OnClick events (Unity doesn't show enum parameters in inspector)
        public void ActivateReveal() => ActivatePowerUpByType(PowerUpType.Reveal);
        public void ActivateSlowMo() => ActivatePowerUpByType(PowerUpType.SlowMo);
        public void ActivateSkip() => ActivatePowerUpByType(PowerUpType.Skip);
        public void ActivateExtraLife() => ActivatePowerUpByType(PowerUpType.ExtraLife);
        public void ActivateUndo() => ActivatePowerUpByType(PowerUpType.Undo);
        public void ActivatePredict() => ActivatePowerUpByType(PowerUpType.Predict);
        public void ActivateShield() => ActivatePowerUpByType(PowerUpType.Shield);
        public void ActivateRewind() => ActivatePowerUpByType(PowerUpType.Rewind);
        public void ActivateTempoFreeze() => ActivatePowerUpByType(PowerUpType.TempoFreeze);
        public void ActivateDoubleScore() => ActivatePowerUpByType(PowerUpType.DoubleScore);
        public void ActivateSlowMotion() => ActivatePowerUpByType(PowerUpType.SlowMotion);
    }
}

