# PowerUpUI Setup Guide

**Purpose**: Set up the PowerUpUI component that displays active power-up icons with countdown timers during gameplay.

**Note**: This is different from PowerUpPanel (the buttons to activate power-ups). PowerUpUI shows which power-ups are currently active.

---

## Quick Setup Steps

### Step 1: Create PowerUpUI Container

1. **Find or create HUD Canvas** (where gameplay UI lives)
2. **Right-click HUD Canvas** → **Create Empty**
3. **Rename** to `PowerUpUIContainer`
4. **Position** where you want active power-up icons to appear (e.g., top-right corner)

### Step 2: Add PowerUpUI Component

1. **Select** `PowerUpUIContainer`
2. **Add Component** → `PowerUpUI`
3. **Configure Inspector**:
   - **Power Up Container**: Drag `PowerUpUIContainer` (self) - this is where icons will spawn
   - **Power Up Icon Prefab**: Leave empty for now (create in Step 3)

### Step 3: Create Power-Up Icon Prefab

**This prefab will be instantiated for each active power-up.**

1. **Right-click** in Hierarchy → **UI** → **Image**
2. **Rename** to `PowerUpIconPrefab`
3. **Configure Image**:
   - **RectTransform**: Set size (e.g., 80×80px)
   - **Image**: 
     - **Source Image**: Leave empty (will be set at runtime from power-up asset)
     - **Preserve Aspect**: ✅ (checked)

4. **Add Fill Image for Timer** (shows remaining duration):
   - **Right-click** `PowerUpIconPrefab` → **UI** → **Image**
   - **Rename** to `FillImage`
   - **Configure Image**:
     - **Source Image**: Assign a simple white sprite (or create one: Right-click in Project → Create → Sprite → White Square, or use Unity's built-in white texture)
     - **Image Type**: `Filled` ⚠️ **This dropdown appears after Source Image is assigned**
     - **Fill Method**: `Radial 360`
     - **Fill Origin**: `Top`
     - **Fill Amount**: `1` (full circle)
     - **Color**: Semi-transparent overlay (e.g., white with 50% alpha, or dark gray/black with 50% alpha)
   - **RectTransform**: 
     - **Anchor**: Stretch to fill parent (hold Alt+Shift, click stretch)
     - **Size**: Match parent (0,0,0,0 offsets)
   
   **Note**: If Image Type dropdown doesn't appear:
   - Make sure **Source Image** has a sprite assigned first
   - The dropdown should appear below "Source Image" in the Image component
   - If still not visible, try assigning any sprite (even a temporary one) to unlock the dropdown

5. **Make Prefab**:
   - **Drag** `PowerUpIconPrefab` from Hierarchy to `Assets/Prefabs/UI/` folder
   - **Delete** the instance from Hierarchy (keep prefab only)

6. **Assign to PowerUpUI**:
   - **Select** `PowerUpUIContainer`
   - **Power Up Icon Prefab**: Drag the prefab you just created

### Step 4: Configure Container Layout (Optional but Recommended)

1. **Select** `PowerUpUIContainer`
2. **Add Component** → **Horizontal Layout Group** (or Vertical Layout Group)
   - **Spacing**: `10` (space between icons)
   - **Child Alignment**: `Upper Right` (or your preferred position)
   - **Child Controls Size**: Width ✅, Height ✅
   - **Child Force Expand**: Width ❌, Height ❌

3. **Add Component** → **Content Size Fitter** (optional)
   - **Horizontal Fit**: `Preferred Size`
   - **Vertical Fit**: `Preferred Size`

### Step 5: Position Container

1. **Select** `PowerUpUIContainer`
2. **RectTransform**:
   - **Anchor**: Top-Right corner
   - **Position**: Offset from corner (e.g., -20, -20)
   - **Size**: Let Content Size Fitter handle it (or set fixed width/height)

---

## How It Works

- **When power-up activates**: `PowerUpUI` instantiates the icon prefab in the container
- **Icon displays**: Power-up's icon sprite (from ScriptableObject asset)
- **Timer shows**: Fill image decreases as power-up duration expires
- **When power-up expires**: Icon is automatically removed

---

## Visual Structure

```
PowerUpUIContainer (PowerUpUI component)
├─ PowerUpIconPrefab (instantiated at runtime)
│  ├─ Image (power-up icon sprite)
│  └─ FillImage (timer overlay - radial fill)
```

---

## Testing

1. **Start gameplay**
2. **Activate a power-up** (via PowerUpPanel button)
3. **Expected**: Icon appears in PowerUpUIContainer with timer overlay
4. **Wait**: Timer should decrease as power-up expires
5. **When expired**: Icon should disappear automatically

---

## Troubleshooting

### Icons Don't Appear
- ✅ Check `PowerUpUI` component has `Power Up Container` assigned
- ✅ Check `Power Up Icon Prefab` is assigned
- ✅ Check `PowerUpUIContainer` GameObject is **ENABLED** (checkbox checked)
- ✅ Check power-up ScriptableObject has `Icon` sprite assigned

### Timer Doesn't Show
- ✅ Check `FillImage` child exists in prefab
- ✅ Check `FillImage` has `Image Type: Filled` and `Fill Method: Radial 360`
- ✅ Check `PowerUpIcon` component is added (auto-added by PowerUpUI script)

### Icons Don't Remove When Expired
- ✅ Check `PowerUpUI` component is enabled (so it can subscribe to events)
- ✅ Check Console for errors

---

## Notes

- **PowerUpUI** should always be **ENABLED** (so it can subscribe to events)
- **PowerUpUIContainer** can be positioned anywhere on screen
- **Icon prefab** can be customized with additional UI elements (text labels, etc.)
- **Multiple active power-ups** will appear side-by-side (or stacked) based on Layout Group settings

