# Power-Up Activation Debug Guide

This guide helps you interpret the diagnostic logs when troubleshooting power-up activation issues.

---

## Expected Log Flow When Clicking a Power-Up Button

When you click a power-up button (e.g., "Reveal"), you should see this sequence of logs:

### 1. Button Click Detected
```
[PowerUpButtonController] ===== BUTTON CLICKED: Reveal =====
[PowerUpButtonController] Button GameObject: RevealButton, Active: True, Enabled: True
[PowerUpButtonController] Button Component - Interactable: True, Enabled: True
[PowerUpButtonController] PowerUpManager found: PowerUpManager
[PowerUpButtonController] Pre-activation check - Inventory: 1, Cooldown: False
```

**If you DON'T see this**: The button click is not reaching `OnButtonClicked()`. Possible causes:
- Button's `onClick` event is not wired to `PowerUpButtonController.OnButtonClicked`
- Button is behind another UI element (z-order issue)
- Button's `RectTransform` is outside the visible screen area
- `CanvasGroup` on parent is blocking interaction (`interactable = false` or `alpha = 0`)

### 2. PowerUpManager Activation Attempt
```
[PowerUpManager] ===== ActivatePowerUpByType CALLED: Reveal =====
[PowerUpManager] Found power-up asset: RevealPowerUp
[PowerUpManager] Instantiated power-up instance: RevealPowerUp
```

**If you see "Cannot activate" instead**: Check the reason:
- `"still on cooldown"` → Wait for cooldown to expire
- `"not in inventory"` → Power-up was not properly added to inventory
- `"Power-up asset not found"` → `PowerUpRewardConfig` or `PowerUpManager._powerUpInventory` is missing the power-up asset

### 3. Power-Up Instance Activation
```
[PowerUpManager] ===== ActivatePowerUp: RevealPowerUp (Type: Reveal) =====
[PowerUpManager] Power-up Duration: 5s, Icon: RevealIcon
[PowerUpManager] Power-up.Activate() called. IsActive: True
[PowerUpManager] Added to active power-ups list. Total active: 1
[PowerUpManager] Invoking OnPowerUpActivated event (subscribers: X)
[PowerUpManager] Publishing EventBus.PublishPowerUpActivated
[PowerUpManager] ✓ Power-up activation complete: RevealPowerUp
```

**If `IsActive: False`**: The power-up's `Activate()` method failed. Check the specific power-up implementation (e.g., `RevealPowerUp.OnActivate()`).

**If `subscribers: 0`**: No scripts are listening to `OnPowerUpActivated`. This is OK if you're using `EventBus` instead.

### 4. PowerUpUI Icon Creation
```
[PowerUpUI] ===== OnPowerUpActivated EVENT RECEIVED: RevealPowerUp =====
[PowerUpUI] Power-up Icon: RevealIcon, Duration: 5s
[PowerUpUI] Creating icon GameObject from prefab: PowerUpIconPrefab
[PowerUpUI] Icon GameObject created: PowerUpIconPrefab(Clone)
[PowerUpUI] Icon sprite assigned: RevealIcon
[PowerUpUI] ✓ Power-up icon setup complete: RevealPowerUp
```

**If you DON'T see this**: `PowerUpUI` is not subscribed to `EventBus.OnPowerUpActivated`. Check:
- Is `PowerUpUI` GameObject active in the scene?
- Is `PowerUpUI.OnEnable()` being called?
- Is `PowerUpUIContainer` assigned in the Inspector?

**If you see "PowerUpIconPrefab is NULL"**: The prefab is not assigned in `PowerUpUI` component's Inspector.

**If you see "Icon sprite assigned: NULL"**: The power-up asset (e.g., `RevealPowerUp.asset`) doesn't have an `Icon` sprite assigned.

---

## Common Issues and Solutions

### Issue: No logs appear when clicking button

**Symptoms**: No `[PowerUpButtonController] ===== BUTTON CLICKED` log appears.

**Solutions**:
1. **Check button wiring**: In Unity Inspector, select the button GameObject. In the `Button` component, verify the `OnClick()` list has an entry pointing to `PowerUpButtonController.OnButtonClicked`.
2. **Check button visibility**: Ensure the button's `RectTransform` is within the visible screen area.
3. **Check z-order**: Ensure no other UI element is covering the button (check `Canvas` sorting order and `RectTransform` hierarchy).
4. **Check CanvasGroup**: If the button or any parent has a `CanvasGroup`, ensure `Interactable` is checked and `Alpha` is > 0.
5. **Check button state**: Verify `UpdateButtonState()` logs show `Button.Interactable: True`.

### Issue: Button click logs appear, but activation fails

**Symptoms**: You see `[PowerUpButtonController] ===== BUTTON CLICKED` but then `[PowerUpButtonController] ✗ FAILED to activate`.

**Solutions**:
1. **Check inventory**: Look for `[PowerUpButtonController] Pre-activation check - Inventory: 0`. If inventory is 0, the power-up was not added to inventory when rewarded. Check `PowerUpRewardSystem.RewardPowerUp()`.
2. **Check cooldown**: Look for `[PowerUpManager] ✗ Cannot activate - still on cooldown`. Wait for cooldown to expire or check `PowerUpManager.StartCooldown()` logic.
3. **Check asset**: Look for `[PowerUpManager] ✗ Power-up asset not found`. Ensure `PowerUpManager._powerUpInventory` contains the power-up asset (e.g., `RevealPowerUp.asset`).

### Issue: Activation succeeds, but no icon appears

**Symptoms**: You see `[PowerUpManager] ✓ Successfully activated` but no `[PowerUpUI]` logs.

**Solutions**:
1. **Check PowerUpUI GameObject**: Ensure `PowerUpUIContainer` exists in the scene and is active.
2. **Check PowerUpUI script**: Ensure `PowerUpUI` component is attached to `PowerUpUIContainer` and `OnEnable()` is called (check for `[PowerUpUI]` logs on game start).
3. **Check EventBus subscription**: Verify `PowerUpUI.OnEnable()` subscribes to `EventBus.OnPowerUpActivated`.
4. **Check prefab assignment**: Ensure `PowerUpIconPrefab` is assigned in `PowerUpUI` component's Inspector.

### Issue: Icon appears, but power-up effect doesn't work

**Symptoms**: Icon appears, but the power-up's in-game effect (e.g., revealing tiles) doesn't happen.

**Solutions**:
1. **Check power-up implementation**: Look at the specific power-up class (e.g., `RevealPowerUp.OnActivate()`). Ensure it's implementing the effect correctly.
2. **Check target GameObject**: Verify `powerUp.Activate(gameObject)` is receiving the correct target (usually `PowerUpManager.gameObject`).
3. **Check power-up duration**: Verify `IsActive: True` in logs. If `IsActive: False`, the power-up may be deactivating immediately.

---

## Quick Checklist

Before testing, verify:

- [ ] `PowerUpButtonController` is attached to each power-up button GameObject
- [ ] Button's `OnClick()` event is wired to `PowerUpButtonController.OnButtonClicked` (or auto-wired via `Awake()`)
- [ ] `PowerUpManager` exists in the scene and has power-up assets in `_powerUpInventory`
- [ ] `PowerUpRewardSystem` is adding power-ups to inventory when milestones are reached
- [ ] `PowerUpUI` component exists on `PowerUpUIContainer` GameObject
- [ ] `PowerUpIconPrefab` is assigned in `PowerUpUI` component's Inspector
- [ ] `PowerUpUIContainer` is active during gameplay (not hidden)
- [ ] Power-up assets (e.g., `RevealPowerUp.asset`) have `Icon` sprites assigned

---

## Next Steps

After running the game and clicking a power-up button, review the console logs and compare them to the expected flow above. The logs will pinpoint exactly where the activation flow is breaking.

