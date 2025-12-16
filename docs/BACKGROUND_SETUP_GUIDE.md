# Background Image Setup Guide

This guide will help you add your background image to the game scene. There are multiple approaches depending on how you want it to render.

## Step 1: Import Your Background Image

1. **In Unity Project window**, navigate to your `Assets` folder (or create `Assets/Art/Backgrounds/` folder)
2. **Drag your background PNG/image file** into Unity
3. **Select the image** in the Project window
4. **In Inspector**, set:
   - **Texture Type**: 
     - `Sprite (2D and UI)` - if using UI Canvas approach
     - `Default` - if using 3D plane or Camera background
   - **Sprite Mode**: `Single` (if using Sprite type)
   - **Max Size**: `2048` or `4096` (depending on your image resolution)
   - Click **Apply**

---

## Option 1: UI Canvas Background (Recommended for 2D Games)

This approach adds the background as a UI element that renders behind everything.

### Step 1: Create Background Canvas

1. **Right-click in Hierarchy** → **UI** → **Canvas**
2. **Rename** to `BackgroundCanvas`
3. **In Canvas component**:
   - **Render Mode**: `Screen Space - Overlay`
   - **Sort Order**: `-10` (lowest number = renders behind everything)

### Step 2: Add Background Image

1. **Right-click** on `BackgroundCanvas` → **UI** → **Image**
2. **Rename** to `BackgroundImage`
3. **In Image component**:
   - **Source Image**: Drag your background sprite
   - **Color**: White (255, 255, 255, 255)
   - **Image Type**: `Simple`
   - **Preserve Aspect**: ✅ (checked) - if you want to maintain aspect ratio
   - **Raycast Target**: ❌ (unchecked) - prevents blocking clicks

### Step 3: Make It Fill the Screen

1. **Select** `BackgroundImage`
2. **In RectTransform**:
   - **Anchor Presets**: Hold **Alt+Shift**, click **Stretch/Stretch** (bottom-right preset)
   - **Left**: `0`
   - **Right**: `0`
   - **Top**: `0`
   - **Bottom**: `0`
   - This makes it fill the entire screen

### Step 4: Set Aspect Ratio (Optional)

If your background doesn't match the screen aspect ratio:

1. **In Image component**:
   - **Image Type**: `Sliced` or `Tiled` (if you want it to tile)
   - **OR** keep `Simple` and adjust **Preserve Aspect** settings

---

## Option 2: 2D Sprite Background (World Space)

This approach adds the background as a 2D sprite in world space (behind the game board).

### Step 1: Create Background GameObject

1. **Right-click in Hierarchy** → **2D Object** → **Sprite** → **Square**
2. **Rename** to `BackgroundSprite`
3. **In SpriteRenderer component**:
   - **Sprite**: Drag your background sprite
   - **Color**: White (255, 255, 255, 255)
   - **Sorting Layer**: Create new layer called "Background" (or use "Default")
   - **Order in Layer**: `-10` (lowest = renders behind)

### Step 2: Position and Scale

1. **Select** `BackgroundSprite`
2. **In Transform**:
   - **Position**: X = `0`, Y = `0`, Z = `10` (behind camera, adjust as needed)
   - **Rotation**: X = `0`, Y = `0`, Z = `0`
   - **Scale**: Adjust to fill camera view:
     - Calculate based on camera orthographic size
     - Example: If camera ortho size = 5, scale to (10, 10, 1) to fill screen

### Step 3: Calculate Scale for Your Camera

1. **Select** your `Main Camera`
2. **Note** the **Orthographic Size** value (e.g., `5`)
3. **Select** `BackgroundSprite`
4. **Calculate scale**:
   - Width = `Camera.orthographicSize * 2 * Camera.aspect`
   - Height = `Camera.orthographicSize * 2`
   - Set **Scale** to match (e.g., if ortho size = 5 and aspect = 16:9, scale ≈ (17.8, 10, 1))

**OR** use a script to auto-scale:

```csharp
// Attach this to BackgroundSprite
using UnityEngine;

public class BackgroundScaler : MonoBehaviour
{
    void Start()
    {
        Camera cam = Camera.main;
        if (cam != null && cam.orthographic)
        {
            float height = cam.orthographicSize * 2f;
            float width = height * cam.aspect;
            transform.localScale = new Vector3(width, height, 1f);
        }
    }
}
```

---

## Option 3: Camera Background (Simplest)

This sets the background as the camera's background color/texture.

### Step 1: Set Camera Background

1. **Select** your `Main Camera`
2. **In Camera component**:
   - **Clear Flags**: `Solid Color` or `Skybox`
   - **Background**: 
     - If `Solid Color`: Set color to match your background
     - If `Skybox`: Create a Material with your background texture

### Step 2: Create Skybox Material (If Using Skybox)

1. **Right-click in Project** → **Create** → **Material**
2. **Rename** to `BackgroundSkybox`
3. **In Material**:
   - **Shader**: `Unlit/Texture` or `Sprites/Default`
   - **Main Texture**: Drag your background image
4. **Select Camera**:
   - **Clear Flags**: `Skybox`
   - **Skybox Material**: Drag `BackgroundSkybox` material

**Note**: This approach works best for 3D or if you want the background to rotate with camera.

---

## Recommended Approach for Neon Recall

**Use Option 1 (UI Canvas)** because:
- ✅ Easy to position and scale
- ✅ Automatically fills screen
- ✅ Renders behind all game elements
- ✅ Easy to show/hide
- ✅ Works with different screen sizes

---

## Quick Setup (Option 1 - Recommended)

1. **Import image** as `Sprite (2D and UI)`
2. **Create Canvas** → Rename to `BackgroundCanvas`
3. **Set Sort Order**: `-10`
4. **Add Image** child → Rename to `BackgroundImage`
5. **Assign sprite** to Image component
6. **Set RectTransform** to Stretch/Stretch (fill screen)
7. **Uncheck Raycast Target**

---

## Troubleshooting

### Background Too Small/Large:
- **UI Canvas**: Check RectTransform is set to Stretch/Stretch
- **2D Sprite**: Adjust Scale or use BackgroundScaler script
- **Camera**: Adjust orthographic size

### Background Not Visible:
- Check **Sort Order** is lower than other Canvases (e.g., -10)
- Check **Sorting Layer** and **Order in Layer** for 2D sprites
- Check **Z Position** for 2D sprites (should be behind camera or behind board)

### Background Blocks Clicks:
- **UI Canvas**: Uncheck **Raycast Target** on Image component
- **2D Sprite**: Make sure it's on a layer that doesn't block raycasts

### Background Doesn't Fill Screen:
- **UI Canvas**: Use Stretch/Stretch anchor preset
- **2D Sprite**: Use BackgroundScaler script or manually calculate scale

### Background Shows Above Game Board:
- Lower the **Sort Order** (e.g., -10 vs 0)
- Check **Sorting Layer** order (Background layer should be below Default)

---

## Final Hierarchy Structure

```
Scene Root
├─ BackgroundCanvas (Sort Order: -10)
│  └─ BackgroundImage (Stretch/Stretch, Raycast Target: OFF)
├─ Main Camera
├─ Gameplay
│  └─ BoardSpawner (spawns tiles)
├─ Canvas HUD (Sort Order: 0)
│  └─ HUD elements
└─ Menu Canvas (Sort Order: 0)
   └─ Difficulty buttons
```

---

**That's it!** Your background should now appear behind all game elements.

