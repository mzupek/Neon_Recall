# Debug: Game Board Not Visible

## The Problem

Even with BackgroundCanvas Sort Order set to -50, the tiles aren't visible. This is because **Screen Space - Overlay** Canvas always renders on top of world-space sprites (your tiles).

## Solution: Change Background Canvas Render Mode

### Option 1: Use Screen Space - Camera (Recommended)

This makes the background render in world space, allowing tiles to appear on top.

1. **Select** `BackgroundCanvas`
2. **In Canvas component**:
   - **Render Mode**: Change from `Screen Space - Overlay` to **`Screen Space - Camera`**
   - **Render Camera**: Drag your `Main Camera` here
   - **Sort Order**: Keep at `-50` (or `-10`)

3. **Press Play** - tiles should now appear above the background!

### Option 2: Check if Tiles Are Actually Spawning

1. **Press Play**
2. **In Hierarchy**, look for spawned tiles:
   - They should appear under `BoardSpawner` or `Gameplay`
   - Look for `Tile (Clone)` objects
3. **If tiles exist**:
   - Select one tile
   - Check **SpriteRenderer** is enabled (checkbox checked)
   - Check **Color** alpha is 255 (not transparent)
   - Check **Sprite** is assigned
4. **If tiles DON'T exist**:
   - The board isn't spawning - check `BoardSpawner` logs in Console

### Option 3: Temporarily Disable Background to Test

1. **Select** `BackgroundCanvas`
2. **Uncheck** the checkbox at top of Inspector (disables the GameObject)
3. **Press Play**
4. **If tiles appear now** → It's a rendering order issue (use Option 1)
5. **If tiles still don't appear** → Tiles aren't spawning or have other issues

---

## Quick Fix Steps

### Step 1: Change Canvas Render Mode

1. **Select** `BackgroundCanvas`
2. **Canvas component** → **Render Mode**: `Screen Space - Camera`
3. **Render Camera**: Drag `Main Camera` from Hierarchy
4. **Sort Order**: `-10`

### Step 2: Verify Tile Settings

1. **Press Play** and wait for board to spawn
2. **Select** a `Tile (Clone)` in Hierarchy
3. **In SpriteRenderer**:
   - ✅ **Enabled** (checkbox checked)
   - ✅ **Sprite** assigned (should show "Square" or your tile sprite)
   - ✅ **Color** alpha = 255 (fully opaque)
   - ✅ **Sorting Layer** = `Default`
   - ✅ **Order in Layer** = `0`

### Step 3: Check Camera Settings

1. **Select** `Main Camera`
2. **In Camera component**:
   - **Clear Flags**: `Solid Color` or `Skybox`
   - **Culling Mask**: Should include "Tiles" layer (or "Everything")
   - **Orthographic**: ✅ (checked)
   - **Orthographic Size**: Should be appropriate (e.g., 5-10)

---

## Still Not Working?

### Check Console for Errors

1. **Open Console** (Window → General → Console)
2. **Look for**:
   - `[BoardSpawner]` logs showing tiles spawning
   - Any errors about sprites, rendering, or components
   - `[PatternManager]` logs

### Check BoardSpawner

1. **Select** `BoardSpawner` GameObject
2. **In Inspector**, check:
   - ✅ **Tile Prefab** is assigned
   - ✅ **Grid Size** is set (e.g., 9)
   - ✅ Component is enabled

### Manual Test: Spawn a Single Tile

1. **In Scene view**, manually create a tile:
   - Right-click → **2D Object** → **Sprite** → **Square**
   - Position it at (0, 0, 0)
   - Assign a sprite and color
2. **Press Play**
3. **If this tile is visible** → Your tiles are spawning but have rendering issues
4. **If this tile is NOT visible** → Camera or rendering pipeline issue

---

## Most Likely Fix

**Change BackgroundCanvas Render Mode to `Screen Space - Camera`** - this is the most common cause!

UI Canvas with `Screen Space - Overlay` always renders on top of world-space sprites, regardless of Sort Order. Changing to `Screen Space - Camera` makes it render in world space, allowing proper layering.

