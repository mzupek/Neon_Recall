# Power-Up Collection Guide

How power-ups are collected and added to inventory in Neon Recall.

---

## Current Collection System

**Status:** Collection infrastructure exists, but **no gameplay collection mechanics are implemented yet**.

Power-ups are currently obtained through:

### 1. **Unity Inspector Setup** (Current Method)

**How it works:**
- Power-ups are added to `PowerUpManager._powerUpInventory` list in Unity Inspector
- Each ScriptableObject asset in the list adds 1 to that power-up type's inventory count
- Inventory is initialized at game start via `InitializeInventory()`

**Setup Steps:**
1. Select `PowerUpManager` GameObject in scene
2. In Inspector, find `Power Up Inventory` list
3. Add power-up ScriptableObject assets to the list:
   - `RevealPowerUp.asset`
   - `SlowMoPowerUp.asset`
   - `SkipPowerUp.asset`
   - etc.
4. Each asset adds 1 count to that power-up type

**Limitations:**
- Static setup (doesn't change during gameplay)
- Same power-ups available every run
- No dynamic collection during gameplay

---

### 2. **Programmatic Addition** (Available but not used)

**Method:** `PowerUpManager.AddPowerUpToInventory(PowerUpType, count)`

**How it works:**
```csharp
PowerUpManager powerUpManager = FindObjectOfType<PowerUpManager>();
powerUpManager.AddPowerUpToInventory(PowerUpType.Reveal, 1); // Adds 1 Reveal power-up
powerUpManager.AddPowerUpToInventory(PowerUpType.SlowMo, 3); // Adds 3 Slow-Mo power-ups
```

**Use Cases:**
- Rewards for completing levels
- Rewards for reaching milestones
- Shop purchases (future)
- Daily rewards (future)

**Current Status:** Method exists but is **not called anywhere** in the codebase yet.

---

### 3. **Progression Unlocks** (Available but not used)

**Method:** `ProgressionManager.UnlockPowerUp(PowerUpType)`

**How it works:**
```csharp
ProgressionManager progressionManager = FindObjectOfType<ProgressionManager>();
progressionManager.UnlockPowerUp(PowerUpType.Reveal); // Unlocks Reveal power-up
```

**What it does:**
- Adds power-up type to unlocked list
- Saves unlock status to SaveSystem
- Fires `OnPowerUpUnlocked` event
- **Note:** Unlocking doesn't add to inventory - it just marks as available

**Current Status:** Method exists but is **not called anywhere** in the codebase yet.

---

## Collection Flow (Not Yet Implemented)

### **Proposed Collection Methods:**

#### **A. Level Completion Rewards**

**Example Implementation:**
```csharp
// In GuidedLevelMode.cs or GameModeController.cs
private void OnLevelCompleted()
{
    // Reward power-ups based on performance
    PowerUpManager powerUpManager = FindObjectOfType<PowerUpManager>();
    
    if (powerUpManager != null)
    {
        // Reward based on score, streak, or depth
        if (_currentStreak >= 10)
        {
            powerUpManager.AddPowerUpToInventory(PowerUpType.Reveal, 1);
        }
        if (_currentDepth >= 20)
        {
            powerUpManager.AddPowerUpToInventory(PowerUpType.SlowMo, 1);
        }
    }
}
```

#### **B. Milestone Rewards**

**Example Implementation:**
```csharp
// In ProgressionManager.cs
private void OnRunCompleted(RunController runController)
{
    int depth = runController.CurrentDepth;
    
    // Unlock power-ups at milestones
    if (depth >= 10 && !IsPowerUpUnlocked(PowerUpType.Reveal))
    {
        UnlockPowerUp(PowerUpType.Reveal);
        // Also add to inventory
        PowerUpManager powerUpManager = FindObjectOfType<PowerUpManager>();
        powerUpManager?.AddPowerUpToInventory(PowerUpType.Reveal, 1);
    }
    
    if (depth >= 25 && !IsPowerUpUnlocked(PowerUpType.SlowMo))
    {
        UnlockPowerUp(PowerUpType.SlowMo);
        PowerUpManager powerUpManager = FindObjectOfType<PowerUpManager>();
        powerUpManager?.AddPowerUpToInventory(PowerUpType.SlowMo, 1);
    }
}
```

#### **C. In-Game Pickups** (Not Implemented)

**Would require:**
- Power-up pickup GameObjects in the scene
- Collision detection system
- Visual representation of power-ups
- Spawn system for power-ups

**Example Implementation (Future):**
```csharp
public class PowerUpPickup : MonoBehaviour
{
    [SerializeField] private PowerUpBase _powerUpAsset;
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            PowerUpManager powerUpManager = FindObjectOfType<PowerUpManager>();
            if (powerUpManager != null)
            {
                // Add to inventory
                PowerUpType type = powerUpManager.GetPowerUpType(_powerUpAsset);
                powerUpManager.AddPowerUpToInventory(type, 1);
                
                // Or auto-activate
                // powerUpManager.CollectPowerUp(_powerUpAsset);
                
                // Play collection sound/effect
                Destroy(gameObject);
            }
        }
    }
}
```

#### **D. Shop/Purchase System** (Not Implemented)

**Would require:**
- Currency system
- Shop UI
- Purchase logic

**Example Implementation (Future):**
```csharp
public class PowerUpShop : MonoBehaviour
{
    public void PurchasePowerUp(PowerUpType type, int cost)
    {
        // Check currency
        if (CurrencyManager.Instance.SpendCurrency(cost))
        {
            PowerUpManager powerUpManager = FindObjectOfType<PowerUpManager>();
            powerUpManager.AddPowerUpToInventory(type, 1);
        }
    }
}
```

---

## Collection vs. Activation

**Important Distinction:**

### **Collection** (`AddPowerUpToInventory`)
- Adds power-up to **inventory** (count increases)
- Power-up is **not active** yet
- Player can activate it later via UI button
- Can collect multiple of the same type

### **Collection + Auto-Activation** (`CollectPowerUp`)
- Adds power-up to inventory **AND** activates it immediately
- Power-up effect starts right away
- Used for instant rewards/pickups
- No cooldown check (assumed to be a reward)

**Code Comparison:**
```csharp
// Collection only (adds to inventory)
powerUpManager.AddPowerUpToInventory(PowerUpType.Reveal, 1);
// Player must click UI button to activate

// Collection + Auto-activation (instant use)
PowerUpBase powerUpInstance = ScriptableObject.Instantiate(revealPowerUpAsset);
powerUpManager.CollectPowerUp(powerUpInstance);
// Power-up activates immediately
```

---

## Current Inventory System

**How Inventory Works:**

1. **Initialization:**
   - `PowerUpManager.InitializeInventory()` runs in `Awake()`
   - Counts power-ups in `_powerUpInventory` list
   - Creates `Dictionary<PowerUpType, int>` with counts

2. **Adding to Inventory:**
   ```csharp
   AddPowerUpToInventory(PowerUpType.Reveal, 1); // Adds 1
   AddPowerUpToInventory(PowerUpType.Reveal, 2); // Adds 2 more (total: 3)
   ```

3. **Consuming from Inventory:**
   - Happens automatically when power-up is activated via UI
   - `ConsumePowerUpFromInventory()` decreases count by 1
   - Fires `OnInventoryUpdated` event

4. **Checking Inventory:**
   ```csharp
   bool hasPowerUp = powerUpManager.HasPowerUpInInventory(PowerUpType.Reveal);
   int count = powerUpManager.GetInventoryCount(PowerUpType.Reveal);
   ```

---

## Recommended Collection Implementation

### **Phase 2 Implementation (Recommended):**

**1. Level Completion Rewards:**
- Add power-ups to inventory when completing levels
- Reward based on performance (streak, depth, score)

**2. Milestone Unlocks:**
- Unlock power-up types at depth milestones (10, 20, 30, etc.)
- Add first instance to inventory when unlocked

**3. Progression-Based:**
- Unlock power-ups through Guided Level Progression
- Add to inventory when world/theme is unlocked

**Example Integration Points:**
```csharp
// In GuidedLevelMode.cs - OnLevelCompleted()
private void CompleteLevel()
{
    // ... existing completion logic ...
    
    // Reward power-ups
    RewardPowerUpsForLevelCompletion();
}

private void RewardPowerUpsForLevelCompletion()
{
    PowerUpManager powerUpManager = FindObjectOfType<PowerUpManager>();
    if (powerUpManager == null) return;
    
    // Reward based on performance
    if (_currentStreak >= 5)
    {
        powerUpManager.AddPowerUpToInventory(PowerUpType.Reveal, 1);
    }
    if (_roundsCompleted >= 10)
    {
        powerUpManager.AddPowerUpToInventory(PowerUpType.SlowMo, 1);
    }
}
```

---

## Summary

**Current State:**
- ✅ Collection infrastructure exists (`AddPowerUpToInventory`, `CollectPowerUp`)
- ✅ Inventory system works
- ✅ Unlock system exists (`ProgressionManager.UnlockPowerUp`)
- ❌ **No gameplay collection mechanics implemented**
- ❌ **No rewards system integrated**
- ❌ **No pickup system**

**How Power-Ups Are Currently Obtained:**
1. **Unity Inspector** - Added to `_powerUpInventory` list (static)
2. **Programmatic** - Via `AddPowerUpToInventory()` (available but not used)

**Future Collection Methods (To Implement):**
1. Level completion rewards
2. Milestone unlocks
3. In-game pickups
4. Shop purchases
5. Daily/weekly rewards

**Next Steps:**
- Integrate `AddPowerUpToInventory()` calls into level completion logic
- Add milestone-based unlocks in `ProgressionManager`
- Create reward system for performance-based power-ups

---

**See Also:**
- `POWER_UP_ACTIVATION_GUIDE.md` - How to activate power-ups
- `POWER_UP_REFERENCE.md` - Complete list of all power-ups
- `PHASE_2_ASSET_SETUP_GUIDE.md` - Unity setup instructions

