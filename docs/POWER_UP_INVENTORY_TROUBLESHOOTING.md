# Power-Up Inventory Troubleshooting

## Issue: Can't Drag ScriptableObjects into Power-Up Inventory

### Solution 1: Use Object Picker (Recommended)

Instead of dragging, use Unity's object picker:

1. **Select PowerUpManager GameObject** in Hierarchy
2. **In Inspector**, find "Power-Up Inventory" section
3. **Click the "+"** to add a new element (or increase size)
4. **Click the circle icon** (⭕) next to "None (Power Up Base)"
5. **In the object picker window**, type the power-up name (e.g., "Reveal")
6. **Select the asset** from the list
7. **Repeat** for each power-up

### Solution 2: Verify Assets Are Created

Make sure you've actually created the ScriptableObject assets:

1. **Check Project window** for these files:
   - `RevealPowerUp.asset`
   - `SlowMoPowerUp.asset`
   - `SkipPowerUp.asset`
   - `ExtraLifePowerUp.asset`
   - `UndoPowerUp.asset`
   - `PredictPowerUp.asset`

2. **If they don't exist**, create them:
   - Right-click in Project → **Create → Neon Recall → PowerUps → Reveal Power Up**
   - Name it `RevealPowerUp.asset`
   - Repeat for each power-up type

### Solution 3: Check Asset Type

The assets must be instances of classes that inherit from `PowerUpBase`:

- ✅ **Correct:** `RevealPowerUp.asset` (created via "Reveal Power Up" menu)
- ✅ **Correct:** `SlowMoPowerUp.asset` (created via "Slow-Mo Power Up" menu)
- ❌ **Wrong:** `PowerUpData.asset` (this is a different class, won't work)

### Solution 4: Alternative - Use Code to Initialize

If dragging still doesn't work, you can temporarily add this to PowerUpManager to auto-populate:

```csharp
[ContextMenu("Auto-Populate Inventory")]
private void AutoPopulateInventory()
{
    _powerUpInventory.Clear();
    
    // Find all power-up assets in Resources or a specific folder
    // This is a workaround - normally you'd drag them in Inspector
    var powerUps = Resources.FindObjectsOfTypeAll<PowerUpBase>();
    foreach (var powerUp in powerUps)
    {
        if (powerUp != null && !_powerUpInventory.Contains(powerUp))
        {
            _powerUpInventory.Add(powerUp);
        }
    }
    
    InitializeInventory();
    Debug.Log($"[PowerUpManager] Auto-populated inventory with {_powerUpInventory.Count} power-ups");
}
```

Then right-click the PowerUpManager component → **Auto-Populate Inventory**

### Solution 5: Check Unity Version

Some Unity versions have issues with dragging ScriptableObjects. Try:
- **Right-click** the list element → **Select** → Navigate to asset
- Or use the **object picker** (circle icon) method

---

## Quick Checklist

- [ ] Assets are created (check Project window)
- [ ] Assets are correct type (RevealPowerUp, not PowerUpData)
- [ ] Using object picker (circle icon) instead of drag-drop
- [ ] List size is set correctly (e.g., 6 for 6 power-ups)
- [ ] Assets are in a location Unity can find them

---

## Still Not Working?

If none of these work, the issue might be:
1. **Script compilation errors** - Check Console for errors
2. **Asset import issues** - Try reimporting the assets
3. **Unity bug** - Try restarting Unity

**Workaround:** The collection system will still work - it just won't have power-ups available for manual activation via buttons until you can add them to inventory. The system will still reward power-ups through milestones and collection.

