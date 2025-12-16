# Button Layout & Hiding Setup Guide

This guide will help you arrange your 3 difficulty buttons (Easy, Normal, Hard) in a row with equal spacing, and ensure they hide when the board spawns.

## Current Setup

You have 3 separate Canvas objects:
- `Canvas Easy` → `StartButton`
- `Canvas Normal` → `StartButton`
- `Canvas Hard` → `StartButton`

## Option 1: Consolidate into One Canvas (Recommended)

This is the cleanest approach:

### Step 1: Create Parent Canvas

1. **Right-click in Hierarchy** → **UI** → **Canvas**
2. **Rename** to `DifficultyButtonsCanvas`
3. **In Canvas component**:
   - **Render Mode**: `Screen Space - Overlay`
   - **Sort Order**: `0` (or higher if you want it above other UI)

### Step 2: Move Buttons Under One Canvas

1. **Drag** `Canvas Easy`, `Canvas Normal`, and `Canvas Hard` **under** `DifficultyButtonsCanvas`
2. **OR** (better): Move just the `StartButton` GameObjects:
   - Drag `Canvas Easy/StartButton` → under `DifficultyButtonsCanvas`
   - Drag `Canvas Normal/StartButton` → under `DifficultyButtonsCanvas`
   - Drag `Canvas Hard/StartButton` → under `DifficultyButtonsCanvas`
   - **Delete** the old `Canvas Easy`, `Canvas Normal`, `Canvas Hard` GameObjects

### Step 3: Rename Buttons

1. **Rename** the buttons to:
   - `EasyModeButton`
   - `NormalModeButton`
   - `HardModeButton`

### Step 4: Add Horizontal Layout Group

1. **Select** `DifficultyButtonsCanvas`
2. **Add Component** → **Horizontal Layout Group**
3. **Configure**:
   - **Spacing**: `200` (adjust as needed)
   - **Child Alignment**: `Middle Center`
   - **Child Controls Size**: 
     - ✅ **Width** (checked)
     - ✅ **Height** (checked)
   - **Child Force Expand**:
     - ❌ **Width** (unchecked)
     - ❌ **Height** (unchecked)

### Step 5: Set Button Sizes

For each button:

1. **Select** the button GameObject
2. **In RectTransform**:
   - **Width**: Match your PNG sprite width (e.g., `300`)
   - **Height**: Match your PNG sprite height (e.g., `150`)
   - **Anchors**: `Middle Center` (if not already)

The Horizontal Layout Group will automatically arrange them in a row!

---

## Option 2: Keep Separate Canvases (Use Layout Script)

If you want to keep your current structure:

### Step 1: Create Layout Container

1. **Create empty GameObject** → **Rename** to `DifficultyButtonsContainer`
2. **Add Component** → `DifficultyButtonLayout`

### Step 2: Configure Layout Script

1. **Select** `DifficultyButtonsContainer`
2. **In DifficultyButtonLayout component**:
   - **Spacing**: `200` (adjust as needed)
   - **Center Horizontally**: ✅ (checked)
   - **Center Vertically**: ✅ (checked)
   - **Vertical Offset**: `-100` (adjust to position vertically)
   - **Button References**: Leave empty (will auto-detect)

### Step 3: Make Canvases Children

1. **Drag** `Canvas Easy`, `Canvas Normal`, `Canvas Hard` **under** `DifficultyButtonsContainer`
2. **OR** move just the buttons (see Option 1, Step 2)

### Step 4: Run Layout

1. **Select** `DifficultyButtonsContainer`
2. **Right-click** `DifficultyButtonLayout` component → **Arrange Buttons**
3. **OR** Press **Play** - it will arrange automatically

---

## Option 3: Manual Positioning (Quick & Simple)

If you prefer manual control:

### Step 1: Position Each Canvas

For each Canvas (Easy, Normal, Hard):

1. **Select** the Canvas GameObject
2. **In RectTransform**:
   - **Anchor Presets**: `Bottom Center` (or wherever you want)
   - **Position X**: 
     - Easy: `-200`
     - Normal: `0`
     - Hard: `200`
   - **Position Y**: `-100` (adjust as needed)
   - **Width/Height**: Match your button sprite size

---

## Ensuring Buttons Hide When Board Spawns

The `DifficultyButtonController` script now automatically:
- ✅ Hides the button when clicked (via `GameModeController.HideStartButtons()`)
- ✅ Hides the button when board spawns (via `BoardSpawner.OnBoardSpawned` event)

### Verify Setup:

1. **Each button** should have:
   - ✅ `DifficultyButtonController` component attached
   - ✅ `Difficulty Profile` assigned (Easy/Normal/Hard)
   - ✅ Button is a child of a Canvas

2. **Test**:
   - Press **Play**
   - Click any button
   - **All 3 buttons should disappear** immediately
   - Board should spawn

### If Buttons Don't Hide:

1. **Check Console** for errors
2. **Verify** `DifficultyButtonController` is on each button
3. **Verify** `BoardSpawner` exists in scene
4. **Check** that button names contain "Easy", "Normal", or "Hard" (case-insensitive)

---

## Quick Test Checklist

- [ ] Buttons are visible and arranged in a row
- [ ] Buttons are equally spaced
- [ ] Clicking any button hides all 3 buttons
- [ ] Board spawns after clicking
- [ ] No errors in Console

---

## Recommended Final Structure

```
Canvas (Main UI Canvas)
└─ DifficultyButtonsCanvas
   ├─ EasyModeButton (Button + DifficultyButtonController)
   ├─ NormalModeButton (Button + DifficultyButtonController)
   └─ HardModeButton (Button + DifficultyButtonController)
```

**OR** (if keeping separate Canvases):

```
DifficultyButtonsContainer (DifficultyButtonLayout)
├─ Canvas Easy
│  └─ StartButton (DifficultyButtonController)
├─ Canvas Normal
│  └─ StartButton (DifficultyButtonController)
└─ Canvas Hard
   └─ StartButton (DifficultyButtonController)
```

---

**That's it!** Your buttons should now be arranged in a row and hide when the board spawns.

