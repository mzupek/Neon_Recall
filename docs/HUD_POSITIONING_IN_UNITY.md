# HUD Text Positioning Guide

Since the Menu button is positioned perfectly, we'll use the same approach for the HUD text elements (Depth, Score, Streak). This is more reliable than programmatic positioning.

## Step 1: Position Depth Text (Top-Left)

1. **Select** your `Depth` text GameObject in the Hierarchy
2. **In RectTransform** (Inspector):
   - **Anchor Presets**: Hold **Alt+Shift**, click **Top-Left** (top-left preset)
   - **Anchored Position**: 
     - **X**: `30` (30px from left edge)
     - **Y**: `-30` (30px from top edge, negative because Y increases downward)
   - **Pivot**: X = `0`, Y = `1` (top-left)

## Step 2: Position Score Text (Top-Right)

1. **Select** your `Score` text GameObject
2. **In RectTransform**:
   - **Anchor Presets**: Hold **Alt+Shift**, click **Top-Right** (top-right preset)
   - **Anchored Position**:
     - **X**: `-30` (30px from right edge, negative because anchor is on right)
     - **Y**: `-30` (30px from top edge)
   - **Pivot**: X = `1`, Y = `1` (top-right)

## Step 3: Position Streak Text (Bottom-Left)

1. **Select** your `Streak` text GameObject
2. **In RectTransform**:
   - **Anchor Presets**: Hold **Alt+Shift**, click **Bottom-Left** (bottom-left preset)
   - **Anchored Position**:
     - **X**: `30` (30px from left edge)
     - **Y**: `30` (30px from bottom edge)
   - **Pivot**: X = `0`, Y = `0` (bottom-left)

## Step 4: Verify Menu Button (Bottom-Right)

Your Menu button should already be positioned correctly, but verify:

1. **Select** your `Menu` button GameObject
2. **In RectTransform**:
   - **Anchor Presets**: **Bottom-Right**
   - **Anchored Position**:
     - **X**: `-30` (30px from right edge)
     - **Y**: `30` (30px from bottom edge)
   - **Pivot**: X = `1`, Y = `0` (bottom-right)

## Step 5: Test in Game View

1. **Click the "Game" tab** in Unity
2. **Change Aspect Ratio** to test different screen sizes:
   - iPhone 14 Pro Max (6.7")
   - iPhone SE (4.7")
   - iPad Pro 12.9"
3. **Verify** that all HUD elements stay in their corners

## Tips

- **Anchor Presets**: Use the preset buttons in the RectTransform inspector (hold Alt+Shift to set pivot too)
- **Offset Values**: Adjust the `30` pixel offset if you want more or less spacing from edges
- **iOS Safe Areas**: If you need to account for notches/home indicators, increase the top/bottom offsets (e.g., `50` instead of `30` for top elements)

## Why This Works Better

- ✅ Unity's RectTransform system handles all scaling automatically
- ✅ Works consistently across all screen sizes and aspect ratios
- ✅ No code needed - just set it once in Unity
- ✅ Same approach as your Menu button (which works perfectly)

The code will now only update the **text content** (Depth: X, Score: X, Streak: X), not the positions. Positions are handled entirely by Unity's RectTransform anchors.

