# Power-Up Reward System Troubleshooting Guide

If power-ups are not triggering at depth milestones (e.g., depth 5), follow this troubleshooting checklist.

---

## Quick Checklist

### ✅ Step 1: Verify PowerUpRewardSystem Exists in Scene

1. **Open your Gameplay scene** in Unity
2. **Search Hierarchy** for `PowerUpRewardSystem` GameObject
3. **If it doesn't exist:**
   - Right-click in Hierarchy → **Create Empty**
   - Name it: `PowerUpRewardSystem`
   - **Add Component** → `PowerUpRewardSystem` (Script)
   - **Save the scene**

### ✅ Step 2: Verify PowerUpRewardSystem Configuration

1. **Select** `PowerUpRewardSystem` GameObject in Hierarchy
2. **Check Inspector** for the following fields:

   **Required Fields:**
   - ✅ **Reward Config**: Should have `PowerUpRewardConfig_Default.asset` assigned (or another config asset)
   - ✅ **Power Up Manager**: Should have `PowerUpManager` GameObject assigned (or will auto-find)
   - ✅ **Progression Manager**: Should have `ProgressionManager` GameObject assigned (or will auto-find)

3. **If Reward Config is NULL:**
   - Navigate to `Assets/ScriptableObjects/PowerUps/`
   - Find `PowerUpRewardConfig_Default.asset`
   - **Drag it** into the **Reward Config** field

### ✅ Step 3: Verify PowerUpRewardConfig Has Milestones

1. **Select** `PowerUpRewardConfig_Default.asset` in Project window
2. **Check Inspector**:
   - **Depth Milestones** list should have entries:
     - Depth: 5, PowerUpType: Reveal
     - Depth: 10, PowerUpType: SlowMo
     - Depth: 15, PowerUpType: Skip
     - etc.
3. **If list is empty:**
   - Click **"+"** button to add milestones
   - Set **Depth** and **PowerUpType** for each milestone

### ✅ Step 4: Verify PowerUpManager Exists

1. **Search Hierarchy** for `PowerUpManager` GameObject
2. **If it doesn't exist:**
   - Right-click in Hierarchy → **Create Empty**
   - Name it: `PowerUpManager`
   - **Add Component** → `PowerUpManager` (Script)
   - **Save the scene**

### ✅ Step 5: Check Console Logs

When you start a game and reach depth 5, you should see these logs in the Console:

**Expected Logs (in order):**
1. `[PowerUpRewardSystem] ===== AWAKE START =====`
2. `[PowerUpRewardSystem] Awake - PowerUpManager: Found, ProgressionManager: Found, RewardConfig: PowerUpRewardConfig_Default`
3. `[PowerUpRewardSystem] RewardConfig has 6 milestones configured`
4. `[PowerUpRewardSystem] ===== AWAKE COMPLETE - Subscribed to events =====`
5. `[PowerUpRewardSystem] Run started - resetting milestone tracking`
6. `[RunController] Depth incremented to 5`
7. `[PowerUpRewardSystem] ===== OnDepthChanged EVENT RECEIVED: depth=5 =====`
8. `[PowerUpRewardSystem] CheckMilestoneRewards called with depth: 5`
9. `[PowerUpRewardSystem] Checking milestone: Depth 5, Current depth: 5, Reached: True, Already rewarded: False`
10. `[PowerUpRewardSystem] ✓ Milestone reward: Depth 5 → Reveal`

**If you DON'T see these logs:**

- **No logs at all** → `PowerUpRewardSystem` GameObject doesn't exist or is disabled
- **No "OnDepthChanged EVENT RECEIVED"** → Event subscription failed (check if GameObject is active)
- **No "CheckMilestoneRewards called"** → `OnDepthChanged` handler not being called
- **"PowerUpManager is null!"** → `PowerUpManager` GameObject doesn't exist
- **"No config found, using default milestones"** → `Reward Config` field is not assigned

---

## Common Issues & Solutions

### Issue 1: "PowerUpManager is null!"

**Solution:**
1. Create `PowerUpManager` GameObject in scene (see Step 4 above)
2. Ensure it has `PowerUpManager` component attached
3. The `PowerUpRewardSystem` will auto-find it, but you can manually assign it in Inspector

### Issue 2: "No config found, using default milestones"

**Solution:**
1. Assign `PowerUpRewardConfig_Default.asset` to the **Reward Config** field in `PowerUpRewardSystem` Inspector
2. Verify the config asset has milestones configured (see Step 3 above)

### Issue 3: No logs appear at all

**Solution:**
1. Verify `PowerUpRewardSystem` GameObject exists in scene
2. Verify it's **enabled** (checkbox checked in Inspector)
3. Verify the script component is **enabled** (checkbox checked in Inspector)
4. **Save the scene** and restart Unity if needed

### Issue 4: Logs appear but power-up not added to inventory

**Solution:**
1. Check if `PowerUpManager.AddPowerUpToInventory()` is being called (should see log: `[PowerUpRewardSystem] Rewarded (already unlocked): Reveal`)
2. Verify `PowerUpManager` has power-up assets assigned in its **Power Up Inventory** list
3. Check `ProgressionManager` to ensure power-up can be unlocked (if `unlockIfNeeded: true`)

### Issue 5: Power-up triggers on first run but not on subsequent runs

**Solution:**
1. This is expected behavior - milestones are tracked per run
2. `_rewardedMilestones` is reset when `OnRunStarted` is called
3. Verify `EventBus.PublishRunStarted()` is being called when a new run starts

---

## Testing Steps

1. **Start the game** in Unity Play mode
2. **Start an Endless Arcade run** (any difficulty)
3. **Play until depth 5** (complete 5 rounds successfully)
4. **Check Console** for logs (see Step 5 above)
5. **Check PowerUpManager** inventory (if you have UI to display it)
6. **Expected result:** Power-up should be added to inventory at depth 5

---

## Still Not Working?

If you've checked all the above and power-ups still don't trigger:

1. **Share Console logs** - Copy all logs from Console when you reach depth 5
2. **Verify scene setup** - Confirm all GameObjects exist:
   - `PowerUpRewardSystem`
   - `PowerUpManager`
   - `ProgressionManager`
   - `RunController` (created at runtime by `GameModeController`)
3. **Check EventBus** - Verify `EventBus.PublishDepthChanged()` is being called (should see `[RunController] Depth incremented to X` logs)

---

## Debug Mode

To enable even more detailed logging, you can temporarily add this to `PowerUpRewardSystem.OnDepthChanged()`:

```csharp
Debug.Log($"[PowerUpRewardSystem] EventBus subscribers count: {EventBus.OnDepthChanged?.GetInvocationList()?.Length ?? 0}");
```

This will show how many subscribers are listening to the `OnDepthChanged` event.

