# Quick Fix: Logo Not Visible

## The Problem

Your logo sprite is **544×289 pixels**, but your GameObject is only **100×100 pixels**. This makes it tiny and hard to see!

## Quick Fix

### Step 1: Increase Logo Size

1. **Select** `GameLogo` in Hierarchy
2. **In RectTransform** (Inspector):
   - **Width**: Change from `100` to `400` (or `500` for larger)
   - **Height**: Will auto-adjust to `213` if **Preserve Aspect** is checked
   - **OR** set manually: Width = `400`, Height = `213`

### Step 2: Fix Position

1. **Still on GameLogo**:
   - **Anchor Presets**: Click and hold **Alt+Shift**, select `Top Center`
   - **Position**:
     - **X**: `0` (centered horizontally)
     - **Y**: `-150` (150px from top, adjust as needed)
   - **Pivot**: X = `0.5`, Y = `1` (top center)

### Step 3: Check Image Settings

1. **In Image component**:
   - ✅ **Source Image**: `Start_Menu_Icon` (should be assigned)
   - ✅ **Color**: White (R:255, G:255, B:255, A:255)
   - ✅ **Preserve Aspect**: ✅ (checked)
   - ✅ **Image Type**: `Simple`

### Step 4: View in Game View (Not Scene View)

**Important**: UI elements only show in **Game view**, not Scene view!

1. **Click the "Game" tab** (next to "Scene" tab at top of center panel)
2. **OR** press **Play** to see the logo in action

## Still Not Visible?

### Check These:

1. **Canvas Settings**:
   - Select `Menu Canvas`
   - **Render Mode**: `Screen Space - Overlay`
   - **Sort Order**: `0` or higher
   - ✅ Canvas GameObject is **active**

2. **Logo GameObject**:
   - ✅ `GameLogo` is **active** (checkbox at top of Inspector)
   - ✅ `Image` component is **enabled**

3. **Hierarchy Order**:
   - Drag `GameLogo` **above** the buttons in Hierarchy (higher = renders on top)

4. **Try This Test**:
   - **Select** `GameLogo`
   - **In Scene view**, press **F** (Frame Selected)
   - You should see a white outline/box - that's your logo
   - If you see it in Scene but not Game, it's a Canvas/Render Mode issue

## Recommended Settings Summary

**RectTransform:**
- **Anchor**: Top Center (0.5, 1)
- **Position**: X = `0`, Y = `-150`
- **Width**: `400`
- **Height**: `213` (auto if Preserve Aspect checked)
- **Pivot**: (0.5, 1)

**Image:**
- **Source Image**: Start_Menu_Icon ✅
- **Preserve Aspect**: ✅
- **Color**: White (255, 255, 255, 255)

---

**Most Likely Fix**: Change Width from 100 to 400, and make sure you're viewing the **Game** tab, not Scene!
