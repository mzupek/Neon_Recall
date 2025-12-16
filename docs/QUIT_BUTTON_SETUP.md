# Quit Button Setup Guide

This guide will help you add a quit button to the HUD that returns players to the difficulty selection menu.

## What It Does

When clicked, the quit button will:
1. ✅ End the current run (clean up board, run controller, etc.)
2. ✅ Hide the HUD
3. ✅ Show the 3 difficulty buttons again (Easy, Normal, Hard)
4. ✅ Return to the main menu state

## Step 1: Create the Quit Button

1. **In your HUD Canvas**, right-click → **UI** → **Button**
2. **Rename** to `QuitButton`
3. **In Button component**:
   - **Text** child: Change text to "QUIT" or "MENU" (or use an image sprite)
   - **Font Size**: Adjust as needed
   - **Color**: Choose a visible color (e.g., red or white)

## Step 2: Position the Quit Button

The `HUDController` will automatically position it at the **bottom-right corner**, but you can also position it manually:

1. **Select** `QuitButton`
2. **In RectTransform**:
   - **Anchor Presets**: `Bottom Right`
   - **Position**: X = -20, Y = 20 (20px from right, 20px from bottom)
   - **Width/Height**: Adjust to your preference (e.g., 100×40)

## Step 3: Add QuitButtonController Script

1. **Select** `QuitButton`
2. **Add Component** → Search for `QuitButtonController`
3. **In QuitButtonController component**:
   - **Game Mode Controller**: Drag your `GameModeController` GameObject from Hierarchy
     - (Or leave empty - it will auto-find)

## Step 4: Wire Quit Button to HUDController (Optional)

If you want the quit button to show/hide with the HUD:

1. **Select** your HUD GameObject (the one with `HUDController` component)
2. **In HUDController component**:
   - **Quit Button**: Drag the `QuitButton` GameObject here
   - This will ensure the quit button is positioned automatically at the bottom-right corner

## Step 5: Test

1. **Press Play**
2. **Start a game** (click Easy/Normal/Hard)
3. **Verify**:
   - ✅ Quit button appears in bottom-right corner of HUD
   - ✅ Click quit button
   - ✅ Board disappears
   - ✅ HUD disappears
   - ✅ 3 difficulty buttons reappear
   - ✅ You can start a new game

## Troubleshooting

### Quit Button Doesn't Appear:
- Check that the button is a child of the HUD Canvas
- Verify the button GameObject is active
- Check that `HUDController` has the quit button assigned (if using auto-positioning)

### Quit Button Doesn't Work:
- Check Console for errors
- Verify `QuitButtonController` component is attached
- Verify `GameModeController` exists in scene
- Check that button's `onClick` event is not manually wired (the script handles it)

### Difficulty Buttons Don't Reappear:
- Check Console for logs: `[GameModeController] Shown difficulty button: ...`
- Verify button names contain "easy", "normal", or "hard" (case-insensitive)
- Check that button Canvases are not disabled elsewhere

### HUD Doesn't Hide:
- Check that `RunStatus.NotStarted` is being set (check Console logs)
- Verify `HUDController.OnRunStatusChanged()` is being called
- Check that `_hudCanvasGroup` is assigned in HUDController

---

## Alternative: Using an Image Instead of Text

If you want to use a custom sprite/image for the quit button:

1. **Import your quit button PNG** as a Sprite
2. **Select** `QuitButton`
3. **Delete** the "Text" child GameObject
4. **Add Component** → **Image** (if not already present)
5. **In Image component**:
   - **Source Image**: Drag your quit button sprite
   - **Set Image Type**: `Simple`
   - **Preserve Aspect**: ✅ (checked)
6. **In Button component**:
   - **Target Graphic**: Assign the Image component

---

## Recommended Button Size & Position

- **Size**: 100×40 pixels (or match your design)
- **Position**: Bottom-right corner, 20px from edges
- **Font Size**: 16-20pt (if using text)
- **Color**: Red (#FF0000) or White (#FFFFFF) for visibility

---

**That's it!** Your quit button should now work and return players to the difficulty selection menu.

