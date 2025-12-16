# Game Logo Setup Guide

This guide will help you add your game logo to the difficulty selection menu (Easy, Normal, Hard buttons).

## Step 1: Import Your Logo

1. **In Unity Project window**, navigate to your `Assets` folder (or create `Assets/UI/Logo/` folder)
2. **Drag your logo PNG file** into Unity
3. **Select the logo** in the Project window
4. **In Inspector**, set:
   - **Texture Type**: `Sprite (2D and UI)`
   - **Sprite Mode**: `Single`
   - **Pixels Per Unit**: `100` (adjust if logo is too large/small)
   - Click **Apply**

## Step 2: Create Logo GameObject

### Option A: Add to Existing Difficulty Buttons Canvas

If your buttons are under a single Canvas (recommended):

1. **Select** your `DifficultyButtonsCanvas` (or whatever Canvas contains your buttons)
2. **Right-click** on the Canvas → **UI** → **Image**
3. **Rename** to `GameLogo`
4. **In Image component**:
   - **Source Image**: Drag your logo sprite
   - **Set Image Type**: `Simple`
   - **Preserve Aspect**: ✅ (checked)

### Option B: Create Separate Logo Canvas

If your buttons are in separate Canvases:

1. **Right-click in Hierarchy** → **UI** → **Canvas**
2. **Rename** to `LogoCanvas`
3. **In Canvas component**:
   - **Render Mode**: `Screen Space - Overlay`
   - **Sort Order**: `-1` (so it appears behind buttons, or `1` to appear in front)
4. **Right-click** on `LogoCanvas` → **UI** → **Image**
5. **Rename** to `GameLogo`
6. **In Image component**:
   - **Source Image**: Drag your logo sprite
   - **Set Image Type**: `Simple`
   - **Preserve Aspect**: ✅ (checked)

## Step 3: Position the Logo

### Option A: Top Center (Recommended)

1. **Select** `GameLogo`
2. **In RectTransform**:
   - **Anchor Presets**: `Top Center` (hold Alt+Shift to set pivot too)
   - **Position**: X = 0, Y = -50 (50px from top, adjust as needed)
   - **Width/Height**: 
     - Set to match your logo's aspect ratio
     - Or set **Width** to desired size (e.g., 400) and **Preserve Aspect** will handle height
   - **Pivot**: X = 0.5, Y = 1 (top center)

### Option B: Top-Left Corner

1. **Select** `GameLogo`
2. **In RectTransform**:
   - **Anchor Presets**: `Top Left`
   - **Position**: X = 20, Y = -20 (20px from top-left)
   - **Width/Height**: Adjust to your preference

### Option C: Center Above Buttons

1. **Select** `GameLogo`
2. **In RectTransform**:
   - **Anchor Presets**: `Middle Center`
   - **Position**: X = 0, Y = 100 (100px above center, adjust based on button position)
   - **Width/Height**: Adjust to your preference

## Step 4: Adjust Logo Size

1. **Select** `GameLogo`
2. **In RectTransform**:
   - **Width**: Start with 300-500 pixels (adjust based on your logo)
   - **Height**: Will auto-adjust if **Preserve Aspect** is checked
   - **OR** manually set both if you want specific dimensions

**Tip**: Use the **Game view** to see how it looks on screen while adjusting.

## Step 5: Set Logo Order (If Needed)

If the logo appears behind or in front of buttons:

1. **Select** the Canvas containing the logo
2. **In Canvas component**:
   - **Sort Order**: 
     - `-1` = Behind buttons
     - `0` = Same layer as buttons (order by Hierarchy)
     - `1` = In front of buttons

**OR** adjust the **Hierarchy order**:
- Objects higher in Hierarchy render on top
- Drag logo above/below buttons in Hierarchy

## Step 6: Add Animation (Optional)

If you want the logo to fade in or animate:

1. **Select** `GameLogo`
2. **Add Component** → **Canvas Group** (if not already present)
3. **Create a simple script** or use Unity Animator:
   - Fade in on scene start
   - Pulse animation
   - Scale animation

## Quick Setup Checklist

- [ ] Logo imported as Sprite (2D and UI)
- [ ] Logo GameObject created (Image component)
- [ ] Logo sprite assigned to Image
- [ ] Logo positioned (top center recommended)
- [ ] Logo size adjusted
- [ ] Logo appears above buttons
- [ ] Logo shows/hides correctly with menu

## Recommended Layout Structure

```
Canvas (Main Menu Canvas)
├─ GameLogo (Image - Top Center)
└─ DifficultyButtonsCanvas
   ├─ EasyModeButton
   ├─ NormalModeButton
   └─ HardModeButton
```

**OR** (if using separate Canvases):

```
LogoCanvas (Sort Order: -1)
└─ GameLogo (Image - Top Center)

Canvas Easy
└─ StartButton

Canvas Normal
└─ StartButton

Canvas Hard
└─ StartButton
```

## Troubleshooting

### Logo Too Large/Small:
- Adjust **Width** in RectTransform
- Check **Pixels Per Unit** in sprite import settings (try 50-200)
- Use **Preserve Aspect** to maintain proportions

### Logo Not Visible:
- Check **Image** component is enabled
- Check **Canvas** is enabled
- Check **Source Image** is assigned
- Check **Color** alpha is 255 (not transparent)

### Logo Behind/In Front of Buttons:
- Adjust Canvas **Sort Order**
- Reorder objects in Hierarchy (higher = on top)
- Check if buttons have their own Canvas with different Sort Order

### Logo Position Wrong:
- Check **Anchor Presets** are set correctly
- Check **Pivot** matches anchor (e.g., Top Center = pivot 0.5, 1)
- Use **Game view** to see actual position while editing

---

**That's it!** Your logo should now appear on the menu above the difficulty buttons.

