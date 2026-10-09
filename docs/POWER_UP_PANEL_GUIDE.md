# Power-Up Panel Guide

How the `PowerUpPanel` works and how to configure it properly.

---

## 🎯 Purpose

The `PowerUpPanel` is your **persistent power-up inventory display** during gameplay. It shows:
- **Which power-ups you have** (inventory count)
- **Which ones you can use** (enabled = in inventory + not on cooldown)
- **Quick activation** (click button to use)

---

## 🔄 How It Works With Notifications

### Complete Flow:

```
1. Reach Depth 5 (milestone)
   ↓
2. Power-up is REWARDED → Added to inventory IMMEDIATELY
   ↓
3. Notification appears (game pauses)
   ├─ Option A: Click "Activate Now" → Power-up activates → Notification closes → Game resumes
   └─ Option B: Click "Continue" → Notification closes → Power-up stays in inventory → Game resumes
   ↓
4. PowerUpPanel shows the power-up button:
   - Enabled (if in inventory and not on cooldown)
   - Shows count (e.g., "x3")
   - Click anytime during gameplay to activate
```

### Key Points:

- ✅ **Power-up is ALREADY in inventory** when notification appears
- ✅ **"Continue"** = save for later (use from PowerUpPanel)
- ✅ **"Activate Now"** = use immediately (from notification)
- ✅ **PowerUpPanel** = persistent inventory (always visible during gameplay)
- ✅ **Notification** = one-time alert (disappears after action)

---

## 📐 Panel Configuration

### Recommended Settings:

1. **Position**: Top-left or top-center of screen
2. **Size**: 400-600px wide (auto-sized by Content Size Fitter)
3. **Layout**: Horizontal Layout Group (buttons side-by-side)
4. **Buttons**: 60-80px each (icon size)

### Unity Editor Setup:

#### 1. Fix Panel Size

**Current Issue**: Panel is 2190px wide (too large!)

**Fix Steps**:
1. Select `PowerUpPanel` in Hierarchy
2. In Inspector, find `Rect Transform` component
3. Set **Width** to `600` (or use Content Size Fitter)
4. Set **Height** to `80-100` (or use Content Size Fitter)

#### 2. Add Content Size Fitter (Recommended)

**Why**: Automatically sizes panel based on button count

**Steps**:
1. Select `PowerUpPanel`
2. Add Component → Layout → Content Size Fitter
3. Configure:
   - **Horizontal Fit**: `Preferred Size`
   - **Vertical Fit**: `Preferred Size`

#### 3. Add Horizontal Layout Group

**Why**: Spaces buttons horizontally (not stacked)

**Steps**:
1. Select `PowerUpPanel`
2. Add Component → Layout → Horizontal Layout Group
3. Configure:
   - **Spacing**: `10-15`
   - **Child Alignment**: `Middle Center`
   - **Child Control Size**: Check `Width` and `Height`
   - **Child Force Expand**: Uncheck both `Width` and `Height`

#### 4. Set Panel Position

**Steps**:
1. Select `PowerUpPanel`
2. In `Rect Transform`:
   - **Anchor Presets**: Top-Left (or Top-Center)
   - **Pos X**: `10-20` (if top-left) or `0` (if top-center)
   - **Pos Y**: `-10` to `-20` (offset from top)

#### 5. Configure Individual Buttons

**Each button should be**:
- **Width**: `60-80px`
- **Height**: `60-80px`
- **Has `PowerUpButtonController`** component
- **Has `PowerUpType`** assigned (e.g., Reveal, SlowMo, etc.)
- **Has Image** component (for icon)
- **Optional**: Count text child (shows "x3")

---

## 🎮 Button Behavior

### Button States:

| State | Visual | Interactable? | When |
|-------|--------|---------------|------|
| **Available** | Normal icon, count shown | ✅ Yes | In inventory AND not on cooldown |
| **On Cooldown** | Disabled overlay, count shown | ❌ No | In inventory BUT on cooldown |
| **Not in Inventory** | Disabled overlay, no count | ❌ No | Not in inventory |

### Button Click:

- **If enabled**: Activates power-up immediately
- **If disabled**: Does nothing (on cooldown or not in inventory)

---

## 🔧 PowerUpPanelController Settings

In the `PowerUpPanelController` component:

- **Panel Reference**: Drag `PowerUpPanel` GameObject
- **Only Show Available Power Ups**: 
  - `false` (default) = Show all buttons, disable ones not available
  - `true` = Only show buttons for power-ups in inventory
- **Recommended Panel Width**: `600` (used for auto-sizing if panel is too large)

---

## 🐛 Common Issues

### Issue: Buttons are "huge" on screen

**Cause**: Panel size is too large (e.g., 2190px wide)

**Fix**:
1. Select `PowerUpPanel`
2. Set `Rect Transform` Width to `600px`
3. Add `Content Size Fitter` for automatic sizing
4. Ensure `Horizontal Layout Group` is configured

### Issue: Buttons are stacked on top of each other

**Cause**: Missing `Horizontal Layout Group`

**Fix**:
1. Select `PowerUpPanel`
2. Add Component → Layout → Horizontal Layout Group
3. Configure spacing and child control settings

### Issue: Buttons don't show inventory count

**Cause**: Missing count text child or not assigned in `PowerUpButtonController`

**Fix**:
1. For each button, add a child GameObject: `CountText`
2. Add `TextMeshProUGUI` component
3. Assign to `PowerUpButtonController` → `Count Text` field

### Issue: Buttons are always disabled

**Cause**: Power-ups not in inventory or on cooldown

**Check**:
- Console logs: `[PowerUpButtonController] Inventory: X, Cooldown: Y`
- Verify `PowerUpRewardSystem` is rewarding power-ups
- Verify `PowerUpManager` is tracking inventory correctly

---

## ✅ Verification Checklist

- [ ] Panel width is 400-600px (not 2000+)
- [ ] Panel has `Horizontal Layout Group` component
- [ ] Panel has `Content Size Fitter` (optional but recommended)
- [ ] Panel position is top-left or top-center
- [ ] Each button has `PowerUpButtonController` component
- [ ] Each button has `PowerUpType` assigned
- [ ] Each button has `Image` component (for icon)
- [ ] Buttons are 60-80px each
- [ ] Panel is hidden in menu (handled by `PowerUpPanelController`)
- [ ] Panel shows during gameplay (handled by `PowerUpPanelController`)

---

## 📝 Summary

**PowerUpPanel** = Your persistent inventory display
- Shows what you have
- Shows what you can use
- Click to activate

**Notification** = One-time reward alert
- "Activate Now" = use immediately
- "Continue" = save for later (use from panel)

**They work together**: Notification alerts you, Panel lets you manage and use power-ups throughout gameplay.

