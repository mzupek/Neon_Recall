# Power-Up Activation Guide

How power-ups are initiated and activated in Neon Recall.

---

## Activation Methods

Power-ups can be initiated in **three ways**:

### 1. **UI-Triggered Activation** (Primary Method - Phase 2)

**Method:** `PowerUpManager.ActivatePowerUpByType(PowerUpType)`

**How it works:**
1. Player clicks a power-up button in the UI
2. UI button calls `PowerUpManager.ActivatePowerUpByType(PowerUpType.Reveal)` (for example)
3. PowerUpManager checks:
   - ✅ Is power-up on cooldown? (if yes, activation fails)
   - ✅ Is power-up in inventory? (if no, activation fails)
   - ✅ Can find power-up asset? (if no, activation fails)
4. If all checks pass:
   - Instantiates the power-up ScriptableObject asset
   - Calls `ActivatePowerUp(powerUpInstance)`
   - Consumes one from inventory
   - Starts cooldown timer (default: 10 seconds)
   - Returns `true` (success)

**Code Example:**
```csharp
// In UI button OnClick() handler:
PowerUpManager powerUpManager = FindObjectOfType<PowerUpManager>();
if (powerUpManager != null)
{
    bool success = powerUpManager.ActivatePowerUpByType(PowerUpType.Reveal);
    if (!success)
    {
        Debug.Log("Power-up activation failed - check cooldown or inventory");
    }
}
```

**Unity Setup:**
- Create UI buttons for each power-up type
- Wire button `OnClick()` event to call `ActivatePowerUpByType()`
- See `PHASE_2_ASSET_SETUP_GUIDE.md` for UI setup instructions

---

### 2. **Collection-Based Activation** (Automatic)

**Method:** `PowerUpManager.CollectPowerUp(PowerUpBase)`

**How it works:**
1. Power-up is collected during gameplay (e.g., from a pickup, reward, etc.)
2. System calls `CollectPowerUp(powerUpInstance)`
3. Power-up is automatically activated immediately
4. Fires `OnPowerUpCollected` event
5. No cooldown or inventory check (assumed to be a reward)

**Code Example:**
```csharp
// When player collects a power-up:
PowerUpBase collectedPowerUp = GetCollectedPowerUp(); // Your collection logic
PowerUpManager powerUpManager = FindObjectOfType<PowerUpManager>();
powerUpManager.CollectPowerUp(collectedPowerUp);
```

**Use Cases:**
- Power-ups as gameplay rewards
- Power-ups from completing objectives
- Power-ups from special events

---

### 3. **Automatic Activation** (Mistake Forgiveness)

**Method:** Automatic via PatternManager mistake handling

**How it works:**
1. Player taps wrong tile → mistake occurs
2. `PatternManager.HandleFailure()` checks for active mistake forgiveness power-ups:
   - Checks for `SecondChancePowerUp`
   - Checks for `ExtraLifePowerUp`
   - Checks for `ShieldPowerUp` (via `CheckShield()`)
3. If found and active:
   - Power-up's `ForgiveMistake()` or `AbsorbFailure()` is called
   - Mistake is forgiven, player continues
   - Power-up deactivates after use

**Code Flow:**
```
Player taps wrong tile
  ↓
PatternManager.HandleFailure()
  ↓
Checks PowerUpManager for active forgiveness power-ups
  ↓
If found: ForgiveMistake() → Continue round
If not found: Game Over
```

**Note:** These power-ups must be **already active** (activated via UI or collection) before the mistake happens. They don't auto-activate on mistake - they must be pre-activated.

---

## Activation Flow Diagram

```
┌─────────────────────────────────────────────────────────┐
│              Power-Up Activation Flow                    │
└─────────────────────────────────────────────────────────┘

UI Button Click
  ↓
ActivatePowerUpByType(PowerUpType)
  ↓
┌─────────────────┐
│ Check Cooldown  │ → If on cooldown: FAIL
└─────────────────┘
  ↓
┌─────────────────┐
│ Check Inventory │ → If not in inventory: FAIL
└─────────────────┘
  ↓
┌─────────────────┐
│ Find Asset      │ → If asset not found: FAIL
└─────────────────┘
  ↓
┌─────────────────┐
│ Instantiate     │ → Create instance from ScriptableObject
└─────────────────┘
  ↓
┌─────────────────┐
│ Activate        │ → Call powerUp.Activate(gameObject)
└─────────────────┘
  ↓
┌─────────────────┐
│ Consume         │ → Remove one from inventory
└─────────────────┘
  ↓
┌─────────────────┐
│ Start Cooldown  │ → Set cooldown timer (10s default)
└─────────────────┘
  ↓
SUCCESS → Power-up is now active
```

---

## Power-Up Lifecycle

### **Activation**
1. `PowerUpBase.Activate(GameObject target)` is called
2. Power-up's `OnActivate()` method runs (power-up-specific logic)
3. Power-up is added to `PowerUpManager._activePowerUps` list
4. `OnPowerUpActivated` event fires
5. `EventBus.PublishPowerUpActivated()` broadcasts event

### **Active State**
- Power-up's `UpdateEffect(deltaTime)` is called every frame
- Duration counts down (if duration-based)
- Power-up-specific effects are active
- Can be queried via `PowerUpManager.GetActivePowerUp<T>()`

### **Deactivation**
- **Automatic:** Duration expires, effect completes, or round ends
- **Manual:** `PowerUpManager.DeactivatePowerUp(powerUp)` is called
- Power-up's `OnDeactivate()` method runs (cleanup logic)
- Power-up is removed from active list
- `OnPowerUpExpired` event fires
- `EventBus.PublishPowerUpExpired()` broadcasts event

---

## Cooldown System

**How it works:**
- Each power-up type has its own cooldown timer
- Cooldown starts when power-up is activated
- Default cooldown: **10 seconds** (configurable in PowerUpManager)
- Cooldown prevents spam activation
- Cooldown is tracked per `PowerUpType`, not per instance

**Checking Cooldown:**
```csharp
bool isOnCooldown = powerUpManager.IsOnCooldown(PowerUpType.Reveal);
float remaining = powerUpManager.GetCooldownRemaining(PowerUpType.Reveal);
```

**UI Integration:**
- Disable button when on cooldown
- Show cooldown timer overlay
- Update button state when cooldown completes

---

## Inventory System

**How it works:**
- Power-ups are tracked in inventory by `PowerUpType`
- Inventory counts are stored in `Dictionary<PowerUpType, int>`
- Power-ups are consumed when activated (count decreases)
- Power-ups can be added via `AddPowerUpToInventory(PowerUpType, count)`

**Checking Inventory:**
```csharp
bool hasPowerUp = powerUpManager.HasPowerUpInInventory(PowerUpType.Reveal);
int count = powerUpManager.GetInventoryCount(PowerUpType.Reveal);
```

**Initialization:**
- Inventory is initialized from `PowerUpManager._powerUpInventory` list
- Each ScriptableObject asset in the list adds 1 to that type's count
- Can be modified at runtime (add/remove power-ups)

---

## Event System

**Events Fired:**
- `OnPowerUpActivated(PowerUpBase)` - When power-up activates
- `OnPowerUpExpired(PowerUpBase)` - When power-up deactivates
- `OnPowerUpCollected(PowerUpBase)` - When power-up is collected
- `OnCooldownUpdated(PowerUpType, float)` - When cooldown changes
- `OnInventoryUpdated(PowerUpType, int)` - When inventory count changes

**EventBus Events:**
- `EventBus.PublishPowerUpActivated(powerUp)` - Broadcast activation
- `EventBus.PublishPowerUpExpired(powerUp)` - Broadcast expiration
- `EventBus.PublishPowerUpCollected(powerUp)` - Broadcast collection

**Subscribing to Events:**
```csharp
// In your UI or other system:
EventBus.OnPowerUpActivated += OnPowerUpActivated;
EventBus.OnPowerUpExpired += OnPowerUpExpired;

private void OnPowerUpActivated(PowerUpBase powerUp)
{
    Debug.Log($"Power-up activated: {powerUp.PowerUpName}");
    // Update UI, play sound, etc.
}
```

---

## UI Integration Example

**Power-Up Button Script:**
```csharp
using NeonRecall.PowerUps;
using UnityEngine;
using UnityEngine.UI;

public class PowerUpButton : MonoBehaviour
{
    [SerializeField] private PowerUpType _powerUpType;
    [SerializeField] private Button _button;
    [SerializeField] private Image _cooldownOverlay;
    [SerializeField] private Text _cooldownText;
    
    private PowerUpManager _powerUpManager;
    
    private void Start()
    {
        _powerUpManager = FindObjectOfType<PowerUpManager>();
        _button.onClick.AddListener(OnButtonClicked);
    }
    
    private void Update()
    {
        // Update cooldown display
        if (_powerUpManager != null)
        {
            float cooldown = _powerUpManager.GetCooldownRemaining(_powerUpType);
            bool isOnCooldown = _powerUpManager.IsOnCooldown(_powerUpType);
            bool hasInInventory = _powerUpManager.HasPowerUpInInventory(_powerUpType);
            
            _button.interactable = !isOnCooldown && hasInInventory;
            _cooldownOverlay.fillAmount = cooldown / 10f; // 10s default cooldown
            _cooldownText.text = isOnCooldown ? cooldown.ToString("F1") : "";
        }
    }
    
    private void OnButtonClicked()
    {
        if (_powerUpManager != null)
        {
            bool success = _powerUpManager.ActivatePowerUpByType(_powerUpType);
            if (!success)
            {
                Debug.LogWarning($"Failed to activate {_powerUpType}");
            }
        }
    }
}
```

---

## Summary

**Power-ups are initiated by:**
1. **UI Button Click** → `ActivatePowerUpByType()` → Most common method
2. **Collection/Reward** → `CollectPowerUp()` → Automatic activation
3. **Pre-activated** → Mistake forgiveness power-ups must be active before mistake

**Activation Requirements:**
- ✅ Power-up must be in inventory (count > 0)
- ✅ Power-up must not be on cooldown
- ✅ Power-up asset must exist in `_powerUpInventory` list

**After Activation:**
- Power-up instance is created (cloned from ScriptableObject)
- Power-up's `OnActivate()` runs (effect starts)
- Power-up is added to active list
- Inventory count decreases
- Cooldown timer starts
- Events are fired for UI/audio feedback

---

**See Also:**
- `POWER_UP_REFERENCE.md` - Complete list of all power-ups
- `PHASE_2_ASSET_SETUP_GUIDE.md` - Unity setup instructions

