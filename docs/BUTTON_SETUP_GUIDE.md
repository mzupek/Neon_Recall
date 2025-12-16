# Difficulty Button Setup Guide

This guide will help you create Easy, Normal, and Hard mode buttons using your PNG assets.

## Step 1: Import PNGs as Sprites

1. **In Unity Project window**, navigate to your `Assets` folder (or create `Assets/UI/Buttons/` folder)
2. **Drag your 3 PNG files** into Unity:
   - `EasyMode.png`
   - `NormalMode.png`
   - `HardMode.png`
3. **Select each PNG** in the Project window
4. **In Inspector**, set:
   - **Texture Type**: `Sprite (2D and UI)`
   - **Sprite Mode**: `Single`
   - Click **Apply**
5. **Repeat for all 3 PNGs**

## Step 2: Create Button GameObjects

### Option A: Create from Scratch (Recommended)

1. **Right-click in Hierarchy** → **UI** → **Button**
2. **Rename** to `EasyModeButton`
3. **Repeat** for `NormalModeButton` and `HardModeButton`

### Option B: Duplicate Your Existing Easy Button

1. **Select your existing Easy Mode button** in Hierarchy
2. **Duplicate** it (Ctrl+D / Cmd+D)
3. **Rename** duplicates to `NormalModeButton` and `HardModeButton`

## Step 3: Set Button Sprites

For each button:

1. **Select the button GameObject** in Hierarchy
2. **In Inspector**, find the **Button** component
3. **Expand the button's child GameObject** (usually named "Text" or similar)
4. **Delete the Text child** (we're using images, not text)
5. **Select the button GameObject itself** (parent)
6. **Add Component** → **Image** (if not already present)
7. **In Image component**:
   - **Source Image**: Drag the corresponding PNG sprite
     - EasyModeButton → `EasyMode` sprite
     - NormalModeButton → `NormalMode` sprite
     - HardModeButton → `HardMode` sprite
8. **Set Image Type**: `Simple`
9. **Set Preserve Aspect**: ✅ (checked)

## Step 4: Add DifficultyButtonController Script

For each button:

1. **Select the button GameObject**
2. **Add Component** → Search for `DifficultyButtonController`
3. **In DifficultyButtonController component**:
   - **Difficulty Profile**: Drag the corresponding `DifficultyProfile` ScriptableObject
     - EasyModeButton → `EasyDifficultyProfile` asset
     - NormalModeButton → `NormalDifficultyProfile` asset
     - HardModeButton → `HardDifficultyProfile` asset
   - **Game Mode Controller**: Drag your `GameModeController` GameObject from Hierarchy
     - (Or leave empty - it will auto-find)

## Step 5: Position Buttons

1. **Select all 3 buttons** in Hierarchy (Ctrl/Cmd + Click)
2. **In Inspector**, use **RectTransform** to position them:
   - **Anchor Presets**: Choose a layout (e.g., `Bottom Center`)
   - **Position Y**: Adjust vertical spacing
   - **Width/Height**: Match your sprite dimensions
   - **Spacing**: Arrange horizontally or vertically as desired

**Quick Layout Example (Horizontal):**
- EasyModeButton: X = -200, Y = -100
- NormalModeButton: X = 0, Y = -100
- HardModeButton: X = 200, Y = -100

## Step 6: Remove Old Button Wiring (If Needed)

If your existing Easy button is still wired to `GameStarter`:

1. **Select the Easy button**
2. **In Inspector**, find **Button** component
3. **Expand OnClick()** list
4. **Remove any entries** that call `GameStarter.StartGame()`
5. **The DifficultyButtonController will handle clicks automatically**

## Step 7: Verify Setup

### Checklist for Each Button:

- [ ] Button GameObject exists
- [ ] Image component has correct sprite assigned
- [ ] `DifficultyButtonController` component attached
- [ ] `Difficulty Profile` field assigned (Easy/Normal/Hard)
- [ ] `Game Mode Controller` assigned (or will auto-find)
- [ ] Button is visible and positioned correctly

### Test:

1. **Press Play**
2. **Click each button**
3. **Check Console** for:
   - `[DifficultyButtonController] Starting [Difficulty] mode from button: [ButtonName]`
   - `[GameModeController] Starting Endless Arcade run with difficulty: [ProfileName]`
4. **Verify**:
   - Buttons disappear when clicked ✅
   - Board spawns with correct grid size ✅
   - Game starts ✅

## Troubleshooting

### Button doesn't start the game:
- Check Console for errors
- Verify `DifficultyProfile` is assigned
- Verify `GameModeController` exists in scene

### Button doesn't disappear:
- `GameModeController.HideStartButtons()` searches for buttons with "easy", "normal", "hard" in name
- Make sure your button names contain these words (case-insensitive)

### Button sprite looks wrong:
- Check **Image Type** is `Simple`
- Check **Preserve Aspect** is enabled
- Verify sprite **Pixels Per Unit** in Import Settings (try 100)

### Buttons overlap or are too small:
- Adjust **RectTransform** width/height to match sprite dimensions
- Use **Anchor Presets** for responsive positioning

---

## Quick Reference: Button Hierarchy

```
Canvas
└─ EasyModeButton (Button + DifficultyButtonController)
   └─ (No Text child needed - using Image sprite)
└─ NormalModeButton (Button + DifficultyButtonController)
└─ HardModeButton (Button + DifficultyButtonController)
```

## Alternative: Using Button's Image Component Directly

If your buttons already have Image components:

1. **Select button**
2. **In Button component** → **Target Graphic**: Assign the Image component
3. **In Image component** → **Source Image**: Assign your PNG sprite
4. The button will use the image as its visual

---

**That's it!** Your three difficulty buttons should now work with your PNG assets.

