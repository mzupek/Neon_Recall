# Power-Up Button Setup Guide

Quick guide for correctly setting up power-up buttons in Unity.

---

## Issue: Button Wiring

**Problem:** The button is trying to call `ActivatePowerUp(PowerUpBase)` which requires a PowerUpBase instance parameter. This is the wrong method for UI buttons.

**Solution:** Use `ActivatePowerUpByType(PowerUpType)` instead, which only needs an enum value.

---

## Correct Button Setup

### Option 1: Use a Helper Script (Recommended)

Create a simple script to handle button clicks:

**Create Script:** `Assets/Scripts/UI/PowerUpButtonController.cs`

**Create Script:** `Assets/Scripts/UI/PowerUpButtonController.cs` (already exists)

```csharp
using NeonRecall.PowerUps;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    public class PowerUpButtonController : MonoBehaviour
    {
        [SerializeField] private PowerUpType _powerUpType = PowerUpType.Reveal;
        [SerializeField] private Button _button;
        
        private PowerUpManager _powerUpManager;
        
        private void Awake()
        {
            if (_button == null)
                _button = GetComponent<Button>();
            
            _powerUpManager = FindObjectOfType<PowerUpManager>();
            
            if (_button != null)
            {
                _button.onClick.AddListener(OnButtonClicked);
            }
        }
        
        private void OnButtonClicked()
        {
            if (_powerUpManager != null)
            {
                bool success = _powerUpManager.ActivatePowerUpByType(_powerUpType);
                if (!success)
                {
                    Debug.LogWarning($"[PowerUpButtonController] Failed to activate {_powerUpType}");
                }
            }
        }
        
        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(OnButtonClicked);
            }
        }
    }
}
```

**Setup Steps:**
1. Add `PowerUpButtonController` component to your button GameObject
2. Set the `Power Up Type` field to the desired power-up (e.g., Reveal, SlowMo, Skip, etc.)
3. Assign the Button component (or leave null - it will auto-find)
4. **Remove the OnClick() event wiring** - the script handles it automatically

---

### Option 2: Wire Button Directly (Without Script)

**Steps:**
1. Select your button GameObject
2. In Inspector, find the Button component
3. In the "On Click ()" section:
   - Click the "+" to add an event
   - Drag the GameObject with `PowerUpManager` component to the object field
   - In the dropdown, select: **PowerUpManager → ActivateReveal ()** (or the appropriate method)
   - Available methods:
     - `ActivateReveal ()` - For Reveal power-up
     - `ActivateSlowMo ()` - For SlowMo power-up
     - `ActivateSkip ()` - For Skip power-up
     - `ActivateExtraLife ()` - For ExtraLife power-up
     - `ActivateUndo ()` - For Undo power-up
     - `ActivatePredict ()` - For Predict power-up
     - `ActivateShield ()` - For Shield power-up
     - `ActivateRewind ()` - For Rewind power-up
     - `ActivateTempoFreeze ()` - For TempoFreeze power-up
     - `ActivateDoubleScore ()` - For DoubleScore power-up
     - `ActivateSlowMotion ()` - For SlowMotion power-up

**Note:** These wrapper methods were added to PowerUpManager specifically for Unity button integration. They call `ActivatePowerUpByType` internally with the correct enum value.

---

## Power-Up Inventory Setup

**What goes in "Power-Up Inventory" list:**

These ARE ScriptableObject assets, but they're instances of classes that inherit from `PowerUpBase`:

1. **Create the ScriptableObject assets** (if not already created):
   - Right-click in Project → Create → Neon Recall → PowerUps → Reveal Power Up
   - Name: `RevealPowerUp.asset`
   - Repeat for: `SlowMoPowerUp.asset`, `SkipPowerUp.asset`, `ExtraLifePowerUp.asset`, `UndoPowerUp.asset`, `PredictPowerUp.asset`

2. **Add to PowerUpManager:**
   - Select PowerUpManager GameObject
   - In Inspector, find "Power-Up Inventory" list
   - Set size to number of power-ups (e.g., 6)
   - Drag each `.asset` file into the list:
     - Element 0: `RevealPowerUp.asset`
     - Element 1: `SlowMoPowerUp.asset`
     - Element 2: `SkipPowerUp.asset`
     - Element 3: `ExtraLifePowerUp.asset`
     - Element 4: `UndoPowerUp.asset`
     - Element 5: `PredictPowerUp.asset`

**These are ScriptableObjects** - they're just instances of classes like `RevealPowerUp : PowerUpBase`, not the base class itself.

---

## Summary

**Power-Up Inventory:**
- ✅ Use ScriptableObject assets (`RevealPowerUp.asset`, `SlowMoPowerUp.asset`, etc.)
- ✅ These are created via: Create → Neon Recall → PowerUps → [PowerUp Name]
- ✅ Drag the `.asset` files into the Power-Up Inventory list

**Button OnClick:**
- ✅ Use `PowerUpButtonController` script (recommended)
- ✅ OR call `ActivatePowerUpByType(PowerUpType)` directly
- ❌ Don't use `ActivatePowerUp(PowerUpBase)` - that's for internal use

---

**See Also:**
- `POWER_UP_ACTIVATION_GUIDE.md` - Detailed activation mechanics
- `PHASE_2_ASSET_SETUP_GUIDE.md` - Complete setup instructions

