# Quick Fix: Game Board Behind Background

## The Problem

Your background Canvas has a **Sort Order** that's too high, or the game board tiles are rendering behind the background.

## Solution: Fix Canvas Sort Orders

### Step 1: Check Background Canvas Sort Order

1. **Select** `BackgroundCanvas` in Hierarchy
2. **In Canvas component**:
   - **Sort Order**: Should be `-10` or lower (e.g., `-20`)
   - This ensures it renders **behind** everything

### Step 2: Check Game Board Rendering

The game board tiles are **2D sprites** (not UI), so they use **Sorting Layers** instead of Canvas Sort Order.

1. **Select** one of your spawned tiles (or check the Tile prefab)
2. **In SpriteRenderer component**:
   - **Sorting Layer**: Should be `Default` (or a layer above Background)
   - **Order in Layer**: Should be `0` or higher

### Step 3: Create Proper Sorting Layers (Recommended)

1. **Menu**: **Edit** → **Project Settings** → **Tags and Layers**
2. **In Sorting Layers** section:
   - **Add** these layers (in this order, from bottom to top):
     - `Background` (lowest)
     - `Default` (middle)
     - `UI` (highest)

3. **Update Background Canvas**:
   - **Sort Order**: `-10` (lowest)

4. **Update Tile Prefab**:
   - **Sorting Layer**: `Default`
   - **Order in Layer**: `0`

5. **Update HUD Canvas**:
   - **Sort Order**: `0` or higher

---

## Quick Fix (If Sorting Layers Don't Work)

### Option 1: Lower Background Canvas Sort Order

1. **Select** `BackgroundCanvas`
2. **In Canvas component**:
   - **Sort Order**: Change to `-20` (very low)

### Option 2: Check Tile SpriteRenderer Settings

1. **Select** a tile GameObject (in Hierarchy after spawning, or the Tile prefab)
2. **In SpriteRenderer component**:
   - **Sorting Layer**: Make sure it's `Default` (not a custom layer)
   - **Order in Layer**: `0` or higher (e.g., `1`)

### Option 3: Ensure Background Doesn't Block Raycasts

1. **Select** `BackgroundImage` (child of BackgroundCanvas)
2. **In Image component**:
   - **Raycast Target**: ❌ **Uncheck this**
   - This prevents the background from blocking clicks on tiles

---

## Verify Setup

### Correct Canvas Sort Order Hierarchy:

```
BackgroundCanvas:     Sort Order = -20  (lowest - renders first/behind)
Game Board Tiles:     Sorting Layer = Default, Order = 0  (middle)
HUD Canvas:           Sort Order = 0    (renders on top)
Menu Canvas:          Sort Order = 0    (renders on top)
```

### Check in Game View:

1. **Press Play**
2. **Click Game tab** (not Scene tab)
3. You should see:
   - ✅ Background fills screen (behind everything)
   - ✅ Game board tiles visible (on top of background)
   - ✅ HUD visible (on top of everything)

---

## Still Not Working?

### Check These:

1. **Background Canvas Render Mode**:
   - Should be `Screen Space - Overlay`
   - NOT `World Space` or `Camera`

2. **Tile SpriteRenderer**:
   - Make sure tiles have `SpriteRenderer` components
   - Check that `SpriteRenderer` is enabled (checkbox checked)

3. **Camera Settings**:
   - **Clear Flags**: Should be `Solid Color` or `Skybox`
   - **Background**: Should be a dark color (not blocking sprites)

4. **Z Position**:
   - Background Image: Z = 0 (default)
   - Tiles: Z = 0 (default)
   - If tiles have Z < 0, they might render behind

---

## Quick Test

1. **Temporarily disable BackgroundCanvas**:
   - Uncheck the checkbox at top of Inspector
   - **Press Play**
   - If board appears now → it's a sorting order issue
   - If board still doesn't appear → it's a different issue (board not spawning, etc.)

---

**Most Likely Fix**: Set BackgroundCanvas Sort Order to `-20` and make sure tiles use Sorting Layer `Default` with Order `0`.

