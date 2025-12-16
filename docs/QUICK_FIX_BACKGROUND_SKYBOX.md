# Quick Fix: Background Using UI Canvas (Better Than Skybox)

## Why Not Skybox?

Skybox is designed for **3D environments** and doesn't work well with **orthographic 2D cameras**. The UI Canvas approach is much simpler and better for your 2D game!

## Quick Setup (Recommended - 5 Minutes)

### Step 1: Import Your Background Image

1. **Drag your background PNG** into Unity Project window
2. **Select the image**
3. **In Inspector**:
   - **Texture Type**: `Sprite (2D and UI)`
   - Click **Apply**

### Step 2: Create Background Canvas

1. **Right-click in Hierarchy** → **UI** → **Canvas**
2. **Rename** to `BackgroundCanvas`
3. **In Canvas component**:
   - **Sort Order**: `-10` (this makes it render behind everything)

### Step 3: Add Background Image

1. **Right-click** on `BackgroundCanvas` → **UI** → **Image**
2. **Rename** to `BackgroundImage`
3. **In Image component**:
   - **Source Image**: Drag your background sprite here
   - **Raycast Target**: ❌ **Uncheck this** (prevents blocking clicks)

### Step 4: Make It Fill Screen

1. **Select** `BackgroundImage`
2. **In RectTransform** (Inspector):
   - Click the **Anchor Presets** button (square icon in top-left of RectTransform)
   - **Hold Alt+Shift** (on Mac: Option+Shift)
   - Click the **bottom-right preset** (Stretch/Stretch)
   - This sets Left/Right/Top/Bottom all to `0` (fills entire screen)

### Step 5: Verify

1. **Click the "Game" tab** (not Scene tab)
2. **Press Play**
3. Your background should now fill the entire screen behind everything!

---

## Alternative: If You Really Want Skybox (Not Recommended)

If you still want to use Skybox (though UI Canvas is better), here's how:

### Step 1: Create Skybox Material

1. **Right-click in Project** → **Create** → **Material**
2. **Rename** to `BackgroundSkybox`
3. **Select** the material
4. **In Inspector**:
   - **Shader**: Change from "Standard" to **`Unlit/Texture`** (or `Sprites/Default`)
   - **Main Texture**: Drag your background image here

### Step 2: Set Global Skybox

1. **Menu**: **Window** → **Rendering** → **Lighting**
2. **In Lighting window**, go to **Environment** tab
3. **Skybox Material**: Drag your `BackgroundSkybox` material here

**Note**: This sets it globally for the entire scene, not just one camera.

### Step 3: Camera Settings

1. **Select** your `Main Camera`
2. **In Camera component**:
   - **Background Type**: `Skybox` (already set ✅)
   - The skybox will now use the global skybox from Lighting settings

**Problem**: Skybox doesn't work well with orthographic cameras and may not display correctly in 2D!

---

## Why UI Canvas is Better

✅ **Works perfectly with orthographic cameras**  
✅ **Automatically fills screen**  
✅ **Easy to show/hide**  
✅ **Renders behind all game elements**  
✅ **No shader/material setup needed**  
✅ **Works with different screen sizes**

---

## Troubleshooting

### Background Not Visible:
- Check **Sort Order** is `-10` (lower than other Canvases)
- Make sure you're viewing **Game** tab, not Scene tab
- Check **Image** component has sprite assigned

### Background Blocks Clicks:
- **Uncheck Raycast Target** on Image component

### Background Doesn't Fill Screen:
- Make sure RectTransform is set to **Stretch/Stretch** (Alt+Shift + bottom-right preset)

---

**Recommendation**: Use the UI Canvas approach - it's much simpler and works perfectly for 2D games!

