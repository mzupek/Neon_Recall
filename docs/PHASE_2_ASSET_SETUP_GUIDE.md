# Phase 2 Asset Setup Guide

This guide provides step-by-step instructions for creating all assets and configuring Unity for Phase 2 features.

## Quick Summary: Theme/World System & Difficulty

**Themes are FIXED assets, NOT generated on the fly.**

- **Two Game Modes:**
  1. **Guided Level Progression** - Structured level-by-level mode (beat levels to unlock next world)
  2. **Endless Arcade** - High score mode (reach depth milestones to unlock themes)

- **Difficulty Levels:**
  - **Endless Arcade:** ✅ **YES** - Supports Easy/Normal/Hard difficulty selection
    - Player selects difficulty before starting (Easy, Normal, or Hard)
    - Uses DifficultyProfile ScriptableObjects
    - Each difficulty has different settings (speed, pattern length, etc.)
  
  - **Guided Level Progression:** ❌ **NO** - Does NOT use Easy/Normal/Hard selection
    - Uses LevelConfig ScriptableObjects instead
    - Each level has its own difficulty settings embedded in the LevelConfig
    - Difficulty is designed per level (e.g., Level 1 is easy, Level 10 is hard)
    - No player choice - difficulty scales with level progression

- **Worlds/Themes:** Create a **fixed set of WorldData ScriptableObject assets** (recommended: 5 worlds)
  - World 1: Always unlocked (Default/Neon theme)
  - World 2-5: Unlock through progression (Cyberpunk, Sunset, Matrix, Aurora themes)
  - Each world is a complete theme with colors, music, materials, and visual properties
  - **Themes work in BOTH modes** - you can switch themes regardless of game mode

- **Unlock System:**
  - **Guided Mode:** Completing levels in World N unlocks World N+1
  - **Endless Mode:** Reaching depth milestones can unlock themes (configurable)
  - Themes are **predefined assets** you create - they don't generate dynamically

**You need to create:** 
- 3 DifficultyProfile assets (Easy, Normal, Hard) - **for Endless Arcade mode only**
- Multiple LevelConfig assets (one per level) - **for Guided Level Progression mode**
- 5 WorldData assets (themes) - **works in both modes**
- **5 Background Music Loops** (one per world/theme):
  - World 1: Use your current `backbeat.mp3`
  - World 2: Cyberpunk music loop
  - World 3: Sunset music loop
  - World 4: Matrix music loop
  - World 5: Aurora music loop

**Important:** Music is tied to **Worlds/Themes** (WorldData), not individual levels. All levels within a world share that world's music. If you want different music per level, that would require adding a music field to LevelConfig (not currently implemented).

---

## Part 1: Required Assets to Build

### Power-Up Assets

**Icon Sprites for Each Power-Up:**

Create icon sprites for the following power-ups:
- **Reveal** - Shows replay icon/eye symbol
- **SlowMo** - Shows slow-motion/speed icon
- **Skip** - Shows skip/forward arrow icon
- **ExtraLife** - Shows heart/life icon
- **Undo** - Shows undo/back arrow icon
- **Predict** - Shows eye/preview icon

**Specifications:**
- **Size:** 128x128px minimum (256x256px recommended for retina displays)
- **Format:** PNG with transparency
- **Style:** Consistent with existing power-up icons (Shield, Rewind, TempoFreeze)
- **Naming Convention:** `PowerUpIcon_Reveal.png`, `PowerUpIcon_SlowMo.png`, etc.

**Save Location:** `Assets/Art/Icons/PowerUps/`

---

### Theme Assets

### Important: Fixed Set of Worlds/Themes

**Themes are NOT generated on the fly** - they are **fixed ScriptableObject assets** that you create in Unity. Each `WorldData` asset represents one theme/world.

**Two Game Modes:**
1. **Guided Level Progression** - Structured level-by-level mode where completing levels unlocks the next world/theme sequentially
2. **Endless Arcade** - High score mode where themes can unlock based on milestones (e.g., reaching depth 10, 20, 30, etc.)

**Recommended World/Theme List:**

Create these **fixed WorldData assets** (you can adjust the number and names):

1. **World 1: Default/Neon** (Always unlocked)
   - Base neon/synthwave aesthetic
   - Cyan/Magenta color scheme
   - Default theme for new players

2. **World 2: Cyberpunk** (Unlocks after completing World 1 levels)
   - Darker, more futuristic aesthetic
   - Purple/Blue color scheme
   - Unlock: Complete World 1 guided levels

3. **World 3: Sunset** (Unlocks after completing World 2 levels)
   - Warm orange/pink color scheme
   - Sunset/synthwave hybrid aesthetic
   - Unlock: Complete World 2 guided levels OR reach depth 15 in Endless Arcade

4. **World 4: Matrix** (Unlocks via progression)
   - Green/black color scheme
   - Digital/matrix aesthetic
   - Unlock: Reach depth 25 in Endless Arcade OR complete World 3 levels

5. **World 5: Aurora** (Unlocks via progression)
   - Blue/green northern lights aesthetic
   - Unlock: Reach depth 40 in Endless Arcade OR complete World 4 levels

**You can create more or fewer worlds** - the system supports any number. The first world is always unlocked, and subsequent worlds unlock through:
- **Guided Level Progression:** Completing levels in the previous world
- **Endless Arcade:** Reaching depth milestones (configurable in ProgressionManager)

---

**Background Materials/Textures:**

Create background textures for each world/theme:
- **World 1:** `ThemeBackground_World1.png` - Base neon/synthwave background
- **World 2:** `ThemeBackground_World2.png` - Cyberpunk background
- **World 3:** `ThemeBackground_World3.png` - Sunset background
- **World 4:** `ThemeBackground_World4.png` - Matrix background
- **World 5:** `ThemeBackground_World5.png` - Aurora background

**Specifications:**
- **Size:** Match screen resolution (e.g., 2048x2048px for mobile)
- **Format:** PNG or JPG
- **Naming:** `ThemeBackground_World1.png`, `ThemeBackground_World2.png`, etc.

**Save Location:** `Assets/Art/Backgrounds/Themes/`

**Theme Color Palettes:**

Document RGB values for each theme (example values - adjust to your art style):

**World 1 - Default/Neon:**
- Primary color: Cyan (0, 255, 255) or RGB(0, 1, 1)
- Secondary color: Magenta (255, 0, 255) or RGB(1, 0, 1)
- Background: **Use your current background** (the one you already have in the game)
  - If using UI Canvas: Keep your existing `BackgroundCanvas` setup
  - If using Material: Assign it to WorldData's `BackgroundMaterial` field
  - Background tint: Dark blue/purple (matches your current aesthetic)
- **Background Music:** Use your current `backbeat.mp3` (gameplay music)
  - This will be World 1's theme music
  - All levels in World 1 will use this music

**World 2 - Cyberpunk:**
- Primary color: Bright purple (200, 0, 255) or RGB(0.78, 0, 1)
- Secondary color: Electric blue (0, 200, 255) or RGB(0, 0.78, 1)
- Background tint: Dark purple/black
- **Background Music:** Create/assign a cyberpunk-themed music loop
  - All levels in World 2 will use this music

**World 3 - Sunset:**
- Primary color: Orange (255, 150, 0) or RGB(1, 0.59, 0)
- Secondary color: Pink (255, 100, 200) or RGB(1, 0.39, 0.78)
- Background tint: Dark orange/purple gradient
- **Background Music:** Create/assign a sunset/warm-themed music loop
  - All levels in World 3 will use this music

**World 4 - Matrix:**
- Primary color: Matrix green (0, 255, 100) or RGB(0, 1, 0.39)
- Secondary color: Dark green (0, 150, 50) or RGB(0, 0.59, 0.20)
- Background tint: Black/dark green
- **Background Music:** Create/assign a matrix/digital-themed music loop
  - All levels in World 4 will use this music

**World 5 - Aurora:**
- Primary color: Cyan (0, 255, 255) or RGB(0, 1, 1)
- Secondary color: Green (0, 255, 150) or RGB(0, 1, 0.59)
- Background tint: Dark blue/black
- **Background Music:** Create/assign an aurora/northern lights-themed music loop
  - All levels in World 5 will use this music

**Glow Intensity Presets:**

Document intensity values for each theme:
- Base glow intensity (0.0 - 1.0)
- Pulse intensity multiplier

**Example values:**
- World 1: Base glow 0.8, Pulse multiplier 1.2
- World 2: Base glow 0.9, Pulse multiplier 1.3 (more intense)
- World 3: Base glow 0.7, Pulse multiplier 1.1 (softer)
- World 4: Base glow 1.0, Pulse multiplier 1.5 (very intense)
- World 5: Base glow 0.75, Pulse multiplier 1.25 (moderate)

---

### Sound FX

**Power-Up Activation Sounds:**

Create one sound effect per power-up type:
- `SFX_PowerUp_Reveal.wav` - Replay/reveal sound
- `SFX_PowerUp_SlowMo.wav` - Slow-motion effect sound
- `SFX_PowerUp_Skip.wav` - Skip/forward sound
- `SFX_PowerUp_ExtraLife.wav` - Life gained sound
- `SFX_PowerUp_Undo.wav` - Undo/revert sound
- `SFX_PowerUp_Predict.wav` - Preview/predict sound

**Specifications:**
- **Format:** WAV or MP3, 44.1kHz, mono or stereo
- **Duration:** 0.5-2 seconds
- **Style:** Consistent with existing power-up sounds

**Save Location:** `Assets/Audio/SFX/PowerUps/`

**Additional Sound FX:**
- `SFX_PowerUp_CooldownReady.wav` - Sound when cooldown completes
- `SFX_ThemeTransition.wav` - Sound when switching themes
- `SFX_UnlockNotification.wav` - Sound when unlocking themes/power-ups

---

### Visual Effects Graphics

**Power-Up Activation VFX:**
- Particle effect sprites for power-up activation
- Cooldown timer UI elements (circular progress bar, countdown text)
- Theme transition fade overlays

**Save Location:** `Assets/Art/VFX/`

---

## Part 2: Unity Setup Steps

### ScriptableObject Asset Creation

#### 1. Power-Up Data Assets

**Steps:**
1. In Unity Project window, navigate to `Assets/ScriptableObjects/PowerUps/`
2. Right-click → Create → Neon Recall → PowerUps → Power Up Data
3. Name the asset: `RevealPowerUp.asset`
4. Configure the asset:
   - **Power Up Name:** "Reveal"
   - **Icon:** Assign `PowerUpIcon_Reveal.png`
   - **Duration:** 0 (instant use)
   - **Power Up Type:** Reveal
   - **Effect Strength:** 1.0

5. Repeat for each power-up:
   - `SlowMoPowerUp.asset` (Duration: 10s, Type: SlowMo)
   - `SkipPowerUp.asset` (Duration: 0, Type: Skip)
   - `ExtraLifePowerUp.asset` (Duration: 0, Type: ExtraLife)
   - `UndoPowerUp.asset` (Duration: 0, Type: Undo)
   - `PredictPowerUp.asset` (Duration: 0, Type: Predict)

**Save Location:** `Assets/ScriptableObjects/PowerUps/`

---

#### 2. Theme/World Data Assets

**Steps:**
1. Navigate to `Assets/ScriptableObjects/Themes/` (or `Assets/ScriptableObjects/Worlds/`)
2. Right-click → Create → Neon Recall → Progression → World Data
3. Name: `World1_Default.asset` (or `Theme_Default.asset`)
4. Configure:
   - **World Name:** "Default Neon"
   - **World Index:** 0 (first world, always unlocked)
   - **World Icon:** Assign theme icon sprite
   - **Is Unlocked:** ✅ (checked - first world always unlocked)
   - **Required Score:** 0 (no requirement)
   - **Required World Index:** -1 (no requirement)
   - **Primary Color:** Cyan RGB(0, 1, 1) (or match your current tile colors)
   - **Secondary Color:** Magenta RGB(1, 0, 1) (or match your current tile colors)
   - **Tile Material:** Assign material (if using custom materials, otherwise leave null)
   - **Background Music:** Assign your current gameplay music clip (backbeat.mp3)
   - **Glow Intensity Curve:** Create AnimationCurve (default: Linear 0→1, 100→1)
   - **Pulse Scale Curve:** Create AnimationCurve (default: Linear 0→1, 100→1)
   - **Background Material:** 
     - **Option A:** If you're using a Material for background, assign it here
     - **Option B:** If you're using UI Canvas background (recommended), leave this null - your existing BackgroundCanvas will remain as World 1's background
   - **Pattern Speed Modifier:** 1.0 (no change)
   - **SFX Pitch Table:** Array of pitch multipliers [1.0, 1.0]
   - **Difficulty Multiplier:** 1.0 (base difficulty)
   - **Playback Speed Multiplier:** 1.0 (base speed)

**Important for World 1:**
- **You can keep your current background setup** - you don't need to change anything!
- If you're using UI Canvas with BackgroundImage (as recommended in your setup docs), that's perfect for World 1
- The `BackgroundMaterial` field in WorldData is optional - it's for future theme switching
- For now, World 1 can use your existing BackgroundCanvas, and future worlds can have different backgrounds

5. Repeat for each world/theme:
   - `World2_Cyberpunk.asset` (World Index: 1, Required World Index: 0)
   - `World3_Sunset.asset` (World Index: 2, Required World Index: 1)
   - `World4_Matrix.asset` (World Index: 3, Required World Index: 2)
   - `World5_Aurora.asset` (World Index: 4, Required World Index: 3)

**Important:** 
- **World Index** must be sequential (0, 1, 2, 3, 4...)
- **Required World Index** should be the previous world's index (or -1 for first world)
- **Is Unlocked** should only be checked for World 1 (others unlock through progression)
- Each world can have different unlock requirements (score, depth milestone, or completing previous world)

**Save Location:** `Assets/ScriptableObjects/Themes/` or `Assets/ScriptableObjects/Worlds/`

---

#### 3. Power-Up Reward Config Asset

**Steps:**
1. Navigate to `Assets/ScriptableObjects/PowerUps/`
2. Right-click → Create → Neon Recall → PowerUps → Power Up Reward Config
3. Name: `PowerUpRewardConfig_Default.asset`
4. Configure the asset:

**Milestone Rewards:**
- Click "+" to add milestones:
  - **Milestone 1:** Depth = 5, PowerUpType = Reveal
  - **Milestone 2:** Depth = 10, PowerUpType = SlowMo
  - **Milestone 3:** Depth = 15, PowerUpType = Skip
  - **Milestone 4:** Depth = 20, PowerUpType = ExtraLife
  - **Milestone 5:** Depth = 25, PowerUpType = Undo
  - **Milestone 6:** Depth = 30, PowerUpType = Predict

**Level Completion Rewards:**
- Leave empty for now (or add specific level rewards)
- **Level Completion Reward Chance:** 0.1 (10% chance for random power-up)

**Round Completion Rewards:**
- **Round Completion Reward Chance:** 0.05 (5% chance)

**Visual Pickup Spawning:**
- **Visual Pickup Spawn Chance:** 0.03 (3% chance)
- **Max Concurrent Pickups:** 1
- **Pickup Lifetime:** 10 seconds

**Random Reward Pool:**
- Add power-up types: Reveal, SlowMo, Skip, ExtraLife, Undo, Predict
- (Only unlocked power-ups will be selected from this pool)

**Save Location:** `Assets/ScriptableObjects/PowerUps/`

**Note:** The system works with default milestones even without this config asset, but creating it allows you to customize reward chances and milestones.

---

#### 4. Difficulty Profile Assets (for Endless Arcade Mode)

**Important:** Difficulty profiles are **ONLY used in Endless Arcade mode**. Guided Level Progression uses LevelConfig assets instead.

**Steps:**
1. Navigate to `Assets/ScriptableObjects/DifficultyProfiles/`
2. Right-click → Create → Neon Recall → Config → Difficulty Profile
3. Create **three** difficulty profiles:

**Easy Profile (`DifficultyProfile_Easy.asset`):**
   - **Grid Size:** 9 (larger = easier)
   - **Initial Pattern Length:** 3
   - **Pattern Length Increment:** 1
   - **Playback Speed Base:** 1.2 (slower = easier)
   - **Playback Speed Curve:** Linear from (0, 1) to (100, 0.8) - gets slower over time
   - **Recall Trace Min Pattern Length:** 4 (shows path visualizer earlier)
   - **Music Pitch Multiplier:** 0.9 (slower music)
   - **Pattern Length Growth Curve:** Linear from (0, 1) to (100, 1.3) - slower growth
   - **Pause Duration Curve:** Linear from (0, 1) to (100, 0.7) - longer pauses
   - **Highlight Time Curve:** Linear from (0, 1) to (100, 0.8) - longer highlights
   - **Dim Intensity Curve:** Linear from (0, 1) to (100, 0.9) - less dimming

**Normal Profile (`DifficultyProfile_Normal.asset`):**
   - **Grid Size:** 9
   - **Initial Pattern Length:** 3
   - **Pattern Length Increment:** 1
   - **Playback Speed Base:** 1.0 (standard speed)
   - **Playback Speed Curve:** Linear from (0, 1) to (100, 1.0) - stays consistent
   - **Recall Trace Min Pattern Length:** 5 (standard)
   - **Music Pitch Multiplier:** 1.0 (standard pitch)
   - **Pattern Length Growth Curve:** Linear from (0, 1) to (100, 1.5) - standard growth
   - **Pause Duration Curve:** Linear from (0, 1) to (100, 0.5) - standard pauses
   - **Highlight Time Curve:** Linear from (0, 1) to (100, 0.7) - standard highlights
   - **Dim Intensity Curve:** Linear from (0, 1) to (100, 0.8) - standard dimming

**Hard Profile (`DifficultyProfile_Hard.asset`):**
   - **Grid Size:** 9 (can be smaller for harder, but 9 is standard)
   - **Initial Pattern Length:** 4 (starts longer)
   - **Pattern Length Increment:** 1
   - **Playback Speed Base:** 0.8 (faster = harder)
   - **Playback Speed Curve:** Linear from (0, 1) to (100, 1.2) - gets faster over time
   - **Recall Trace Min Pattern Length:** 6 (shows path visualizer later)
   - **Music Pitch Multiplier:** 1.15 (faster music)
   - **Pattern Length Growth Curve:** Linear from (0, 1) to (100, 1.8) - faster growth
   - **Pause Duration Curve:** Linear from (0, 1) to (100, 0.3) - shorter pauses
   - **Highlight Time Curve:** Linear from (0, 1) to (100, 0.5) - shorter highlights
   - **Dim Intensity Curve:** Linear from (0, 1) to (100, 0.6) - more dimming

**Save Location:** `Assets/ScriptableObjects/DifficultyProfiles/`

**Note:** Guided Level Progression mode uses LevelConfig assets instead, which have their own difficulty settings per level. Difficulty profiles are only for Endless Arcade mode.

---

### UI Prefab Setup

#### 1. Power-Up UI Panel

**Steps:**
1. Create Canvas → UI → Panel (name: "PowerUpPanel")
2. Create Button for each power-up:
   - Right-click PowerUpPanel → UI → Button
   - Name: "PowerUpButton_Reveal"
   - Add Image component for icon
   - Add Text component for cooldown timer (optional)
   - Assign icon sprite to Image
3. Create script component or wire button click:
   - Add `PowerUpButtonController` script (to be created) OR
   - Wire button OnClick() to `PowerUpManager.ActivatePowerUpByType(PowerUpType.Reveal)`
4. Create cooldown overlay:
   - Add Image with circular fill type for cooldown progress
   - Add Text for countdown display
5. Make prefab: Drag to `Assets/Prefabs/UI/PowerUpButtons/PowerUpButton_Reveal.prefab`
6. Repeat for each power-up type

**Save Location:** `Assets/Prefabs/UI/PowerUpButtons/`

---

#### 2. Theme Selection UI

**Detailed Step-by-Step:**

**Step 1: Create the Panel Structure**

1. In your scene, find or create a Canvas (if you don't have one for menus)
2. Right-click Canvas → UI → Panel
3. Name: `ThemeSelectionPanel`
4. Position/size as needed (e.g., full screen or centered panel)

**Step 2: Create Theme Button Prefab Structure**

For each theme (World 1, World 2, etc.), create a button:

1. **Create Button:**
   - Right-click `ThemeSelectionPanel` → UI → Button
   - Name: `ThemeButton_World1` (or `ThemeButton_Default`)

2. **Add Theme Icon:**
   - Right-click `ThemeButton_World1` → UI → Image
   - Name: `ThemeIcon`
   - Set Image component:
     - Source Image: Drag your theme icon sprite (from WorldData asset)
     - Set RectTransform size (e.g., 100x100px)
     - Position: Top or center of button

3. **Add Theme Name Text:**
   - Right-click `ThemeButton_World1` → UI → Text (or TextMeshPro)
   - Name: `ThemeNameText`
   - Set Text component:
     - Text: "World 1" (or theme name)
     - Font size: 24-32px
     - Alignment: Center
     - Position: Below icon or bottom of button

4. **Add Lock Icon Overlay (for locked themes):**
   - Right-click `ThemeButton_World1` → UI → Image
   - Name: `LockOverlay`
   - Set Image component:
     - **Source Image:** Drag `lock-overlay.png` sprite from `Assets/Art/Icons/Worlds/` (or create one if needed)
     - **Image Type:** Simple
     - **Preserve Aspect:** ✅ (checked)
     - Set RectTransform to cover entire button (stretch to fill parent)
     - Initially **DISABLED** (uncheck GameObject checkbox)
   - Add CanvasGroup component (for fade effect when unlocking)

5. **Add Disabled Overlay (optional - visual feedback for locked):**
   - Right-click `ThemeButton_World1` → UI → Image
   - Name: `DisabledOverlay`
   - Set Image component:
     - **Source Image:** Drag `lock-disable-overlay.png` sprite from `Assets/Art/Icons/Worlds/` (or leave empty for solid color)
     - **Color:** Dark gray/black with alpha ~0.7 (if not using sprite)
     - **Image Type:** Simple
     - Set RectTransform to cover entire button (stretch to fill parent)
     - Initially **DISABLED** (uncheck GameObject checkbox)

**Step 3: Create Theme Button Controller Script**

Create a script to handle theme button logic:

**Create:** `Assets/Scripts/UI/ThemeButtonController.cs`

```csharp
using NeonRecall.Game.Theme;
using NeonRecall.Progression;
using UnityEngine;
using UnityEngine.UI;

#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.UI
{
    /// <summary>
    /// Controller for theme selection buttons.
    /// Handles unlock status display and theme selection.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ThemeButtonController : MonoBehaviour
    {
        [Header("Theme Configuration")]
        [Tooltip("The WorldData asset for this theme.")]
        [SerializeField] private WorldData _themeData;

        [Header("UI References")]
        [SerializeField] private Image _themeIcon;
        [SerializeField] private Image _lockOverlay;
        [SerializeField] private Image _disabledOverlay;
        
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        [SerializeField] private TextMeshProUGUI _themeNameText;
#else
        [SerializeField] private Text _themeNameText;
#endif

        [Header("System References")]
        [SerializeField] private ThemeManager _themeManager;
        [SerializeField] private ProgressionManager _progressionManager;

        private Button _button;
        private bool _isUnlocked = false;

        private void Awake()
        {
            // Get button component
            _button = GetComponent<Button>();

            // Auto-find system references if not assigned
            if (_themeManager == null)
                _themeManager = FindObjectOfType<ThemeManager>();

            if (_progressionManager == null)
                _progressionManager = FindObjectOfType<ProgressionManager>();

            // Auto-find UI elements if not assigned
            if (_themeIcon == null)
                _themeIcon = transform.Find("ThemeIcon")?.GetComponent<Image>();

            if (_lockOverlay == null)
                _lockOverlay = transform.Find("LockOverlay")?.GetComponent<Image>();

            if (_disabledOverlay == null)
                _disabledOverlay = transform.Find("DisabledOverlay")?.GetComponent<Image>();

            if (_themeNameText == null)
            {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                _themeNameText = transform.Find("ThemeNameText")?.GetComponent<TextMeshProUGUI>();
#else
                _themeNameText = transform.Find("ThemeNameText")?.GetComponent<Text>();
#endif
            }

            // Subscribe to button click
            if (_button != null)
            {
                _button.onClick.AddListener(OnButtonClicked);
            }

            // Update unlock status
            UpdateUnlockStatus();
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(OnButtonClicked);
            }
        }

        /// <summary>
        /// Updates the unlock status display for this theme.
        /// </summary>
        public void UpdateUnlockStatus()
        {
            if (_themeData == null || _progressionManager == null)
            {
                Debug.LogWarning("[ThemeButtonController] Theme data or ProgressionManager is null!");
                return;
            }

            // Check if theme is unlocked
            _isUnlocked = _progressionManager.IsThemeUnlocked(_themeData);

            // Update button interactability
            if (_button != null)
            {
                _button.interactable = _isUnlocked;
            }

            // Show/hide lock overlay
            if (_lockOverlay != null)
            {
                _lockOverlay.gameObject.SetActive(!_isUnlocked);
            }

            // Show/hide disabled overlay
            if (_disabledOverlay != null)
            {
                _disabledOverlay.gameObject.SetActive(!_isUnlocked);
            }

            // Update theme name text
            if (_themeNameText != null && _themeData != null)
            {
                _themeNameText.text = _themeData.WorldName;
            }

            // Update theme icon
            if (_themeIcon != null && _themeData != null)
            {
                _themeIcon.sprite = _themeData.WorldIcon;
            }
        }

        /// <summary>
        /// Called when button is clicked.
        /// </summary>
        private void OnButtonClicked()
        {
            if (_themeData == null)
            {
                Debug.LogWarning("[ThemeButtonController] Theme data is null!");
                return;
            }

            if (!_isUnlocked)
            {
                Debug.Log($"[ThemeButtonController] Theme {_themeData.WorldName} is locked!");
                // Optionally show unlock requirement message
                return;
            }

            if (_themeManager != null)
            {
                _themeManager.SelectTheme(_themeData);
                Debug.Log($"[ThemeButtonController] Theme selected: {_themeData.WorldName}");
            }
            else
            {
                Debug.LogError("[ThemeButtonController] ThemeManager not found!");
            }
        }

        /// <summary>
        /// Sets the theme data for this button.
        /// </summary>
        public void SetThemeData(WorldData themeData)
        {
            _themeData = themeData;
            UpdateUnlockStatus();
        }
    }
}
```

**Step 3.5: Assign World Icons to WorldData Assets (IMPORTANT!)**

**Before setting up buttons, you need to assign your world icon sprites to the WorldData ScriptableObject assets:**

1. **Select** `World1_Default.asset` in Project window (or `Assets/ScriptableObjects/Worlds/World1_Default.asset`)
2. **In Inspector**, find the **World Icon** field
3. **Drag** your world icon sprite from `Assets/Art/Icons/Worlds/` (e.g., `Cyber_Neon_Arcade_World_1.png`)
4. **Repeat** for each WorldData asset:
   - `World2_Cyberpunk.asset` → `Cyberpunk_World_2.png`
   - `World3_Sunset.asset` → `Synth _Sunset_World_3.png`
   - `World4_Matrix.asset` → `Arcade_Pulse_World 4.png`
   - `World5_Aurora.asset` → `Ethereal_Flow_World_5.png`

**Important:** The `ThemeButtonController` gets the icon from `WorldData.WorldIcon`, NOT directly from sprite files. You must assign sprites to WorldData assets first!

---

**Step 3.6: Create ProgressionManager GameObject (REQUIRED)**

**Before setting up ThemeButtonController, you need a ProgressionManager GameObject in your scene:**

1. **In Hierarchy**, right-click → **Create Empty**
2. **Name:** `ProgressionManager`
3. **Select** it → **Add Component** → `ProgressionManager`
4. **Configure Inspector:**
   - **Save System:** Drag SaveSystem GameObject (or leave empty - auto-finds)
   - **All Themes:** Click **+** to add all WorldData assets in order:
     - `World1_Default.asset`
     - `World2_Cyberpunk.asset`
     - `World3_Sunset.asset`
     - `World4_Matrix.asset` (or `World4_ArcadePulse.asset`)
     - `World5_Aurora.asset` (or `World5_EtherealFlow.asset`)
   - **Highest Round Reached:** (auto-tracked, leave at 0)

**Note:** The `ThemeButtonController` will auto-find ProgressionManager if you leave the field empty, but it must exist in the scene!

---

**Step 4: Add Script to Button**

1. Select `ThemeButton_World1` GameObject
2. Add Component → `ThemeButtonController`
3. In Inspector, configure:
   - **Theme Data:** Drag `World1_Default.asset` from Project window
   - **Theme Icon:** Drag the `ThemeIcon` Image component (or leave null - auto-finds)
     - **Note:** The icon sprite will be automatically set from `WorldData.WorldIcon` when you assign Theme Data
   - **Lock Overlay:** Drag the `LockOverlay` Image component (or leave null - auto-finds)
     - **For Lock Overlay Image:** Assign `lock-overlay.png` sprite from `Assets/Art/Icons/Worlds/` to the Image component's **Source Image** field
   - **Disabled Overlay:** Drag the `DisabledOverlay` Image component (or leave null - auto-finds)
     - **For Disabled Overlay Image:** Assign `lock-disable-overlay.png` sprite from `Assets/Art/Icons/Worlds/` to the Image component's **Source Image** field
   - **Theme Name Text:** Drag the `ThemeNameText` Text component (or leave null - auto-finds)
   - **Theme Manager:** Leave empty (auto-finds) OR drag ThemeManager GameObject
   - **Progression Manager:** Leave empty (auto-finds) OR drag ProgressionManager GameObject
     - **Important:** ProgressionManager GameObject must exist in scene (see Step 3.6 above)

**Step 5: Create Prefab**

1. Drag `ThemeButton_World1` from Hierarchy to `Assets/Prefabs/UI/ThemeSelection/`
2. Name: `ThemeButton_World1.prefab`
3. Delete the original from scene (or keep it if you want to use it)

**Step 6: Create Buttons for All Themes**

1. Drag `ThemeButton_World1.prefab` into scene (under `ThemeSelectionPanel`)
2. Name: `ThemeButton_World2`
3. Select it, in Inspector:
   - **Theme Button Controller** → **Theme Data:** Drag `World2_Cyberpunk.asset`
   - The script will auto-update icon, name, and unlock status
4. Repeat for World 3, World 4, World 5, etc.

**Step 7: Layout Buttons**

Arrange buttons in a grid or list:
- Use Horizontal Layout Group or Vertical Layout Group on `ThemeSelectionPanel`
- Or manually position buttons using RectTransform
- Recommended: 2-3 columns, scrollable if needed

**Step 8: Troubleshooting Common Issues**

**Issue: Theme icons not showing up**
- **Solution:** Make sure you assigned sprites to WorldData assets (Step 3.5), NOT directly to ThemeButtonController
- The `ThemeButtonController` reads icons from `WorldData.WorldIcon` property
- Check that your WorldData asset has a sprite assigned in the **World Icon** field

**Issue: ProgressionManager not found**
- **Solution:** Create ProgressionManager GameObject in scene (Step 3.6)
- The ThemeButtonController will auto-find it, but it must exist in the scene
- Make sure ProgressionManager has all WorldData assets added to its **All Themes** list

**Issue: Lock overlay not showing**
- **Solution:** Make sure the LockOverlay Image component has `lock-overlay.png` assigned to its **Source Image** field
- Check that the LockOverlay GameObject is a child of the button (not a sibling)
- Verify the Image component is enabled (even if GameObject is disabled initially)

---

**Step 9: Show/Hide Panel**

You have two options to show/hide the theme selection panel:

**Option 1: Use Unity's Built-in Button (RECOMMENDED - Simplest)**

1. **For "Show Themes" Button:**
   - Select your button (e.g., "Themes" button in main menu)
   - In Button component, click **+** under **OnClick()**
   - Drag `ThemeSelectionPanel` GameObject into the object field
   - Select: **GameObject** → **SetActive (bool)**
   - ✅ **Check the checkbox** (sets to `true` = show panel)

2. **For "Close" Button (optional):**
   - Create a close button inside `ThemeSelectionPanel`
   - Same steps, but ❌ **uncheck the checkbox** (sets to `false` = hide panel)

**Option 2: Create a Script (Optional - if you need animations or extra logic)**

If you want more control (animations, sound effects, etc.), create a script:

**Create:** `Assets/Scripts/UI/ThemeSelectionPanelController.cs`

```csharp
using UnityEngine;

namespace NeonRecall.UI
{
    /// <summary>
    /// Controls showing/hiding the theme selection panel.
    /// </summary>
    public class ThemeSelectionPanelController : MonoBehaviour
    {
        [SerializeField] private GameObject _themeSelectionPanel;

public void ShowThemeSelection()
{
            if (_themeSelectionPanel != null)
            {
                _themeSelectionPanel.SetActive(true);
            }
}

public void HideThemeSelection()
{
            if (_themeSelectionPanel != null)
            {
                _themeSelectionPanel.SetActive(false);
            }
        }
    }
}
```

Then wire buttons to call `ShowThemeSelection()` or `HideThemeSelection()` methods.

**Important Notes:**

- **Unlock Status:** The `ThemeButtonController` automatically checks `ProgressionManager.IsThemeUnlocked()` and updates the UI
- **Button Clicks:** When clicked, unlocked buttons call `ThemeManager.SelectTheme(themeData)`
- **Locked Buttons:** Locked buttons are non-interactable and show lock overlay
- **Auto-Update:** Call `UpdateUnlockStatus()` when themes unlock (ProgressionManager events handle this)

**Save Location:** `Assets/Prefabs/UI/ThemeSelection/`

---

#### 3. Difficulty Selection UI (if not already complete)

**Steps:**
1. Ensure difficulty buttons exist in scene
2. Wire buttons to `DifficultyManager.SetDifficultyMode(DifficultyMode.Easy/Normal/Hard)`
3. Update button states based on current difficulty mode

---

### Scene Configuration

#### 1. Add ThemeManager GameObject

**Steps:**
1. In Gameplay scene, create empty GameObject: "ThemeManager"
2. Add `ThemeManager` component
3. Configure Inspector:
   - **Default Theme:** Drag `World1_Default.asset` (first world, always unlocked)
   - **Current Theme:** (auto-set to default)
   - **Visuals Controller:** Drag BoardVisualsController GameObject
   - **Audio Manager:** Drag AudioManager GameObject
   - **Sequence Player:** Drag SequencePlayer GameObject

**Note:** Players can switch themes in-game if they're unlocked. The default theme is the starting theme.

---

#### 2. Add DifficultyManager GameObject

**Steps:**
1. Create empty GameObject: "DifficultyManager"
2. Add `DifficultyManager` component
3. Configure Inspector:
   - **Easy Profile:** Drag `DifficultyProfile_Easy.asset`
   - **Normal Profile:** Drag `DifficultyProfile_Normal.asset`
   - **Hard Profile:** Drag `DifficultyProfile_Hard.asset`
   - **Current Profile:** (auto-set to Normal)
   - **Current Mode:** Normal

**Important Notes:**
- **Difficulty profiles are ONLY used in Endless Arcade mode**
- **Guided Level Progression mode** uses LevelConfig assets (which have their own difficulty settings per level)
- Difficulty is separate from themes - players can select any unlocked theme with any difficulty
- Themes are visual/aesthetic choices that unlock through progression
- Difficulty affects gameplay mechanics (speed, pattern length, etc.)

---

#### 3. Add ProgressionManager GameObject

**Steps:**
1. Create empty GameObject: "ProgressionManager"
2. Add `ProgressionManager` component
3. Configure Inspector:
   - **Save System:** Drag SaveSystem GameObject
   - **All Themes:** Add **ALL** theme WorldData assets to list in order:
     - `World1_Default.asset`
     - `World2_Cyberpunk.asset`
     - `World3_Sunset.asset`
     - `World4_Matrix.asset`
     - `World5_Aurora.asset`
   - **Highest Round Reached:** (auto-tracked)

**Important:** The order in the "All Themes" list should match World Index order (0, 1, 2, 3, 4...)

---

#### 4. Add PowerUpRewardSystem to Scene

**Steps:**
1. In Gameplay scene, create empty GameObject: "PowerUpRewardSystem"
2. Add `PowerUpRewardSystem` component
3. Configure Inspector:
   - **Reward Config:** Drag `PowerUpRewardConfig_Default.asset` (optional - system works with defaults if null)
   - **Power Up Manager:** Drag PowerUpManager GameObject (auto-finds if not assigned)
   - **Progression Manager:** Drag ProgressionManager GameObject (auto-finds if not assigned)

**Note:** The system will automatically:
- Check milestone rewards when runs complete
- Reward power-ups for level completion
- Reward power-ups after round completion (random chance)

---

#### 5. Add PowerUpSpawner to Scene

**Steps:**
1. Create empty GameObject: "PowerUpSpawner"
2. Add `PowerUpSpawner` component
3. Configure Inspector:
   - **Reward Config:** Drag `PowerUpRewardConfig_Default.asset` (optional - uses defaults if null)
   - **Pickup Prefab:** (Create this next - see step 6)
   - **Spawn Offset:** (0, 0, 0) - Adjust if needed

**Note:** The spawner will automatically spawn visual pickups after round completion based on spawn chance.

---

#### 6. Create Power-Up Pickup Prefab

**Steps:**
1. Create empty GameObject: "PowerUpPickup"
2. Add components:
   - `SpriteRenderer` - For visual icon
   - `CircleCollider2D` - Set as Trigger, Radius = 0.5
   - `PowerUpPickup` component
3. Configure `PowerUpPickup` component:
   - **Power Up Type:** Reveal (default, will be set at spawn)
   - **Power Up Icon:** (Leave null - will be set at spawn)
   - **Rotation Speed:** 90 (degrees per second)
   - **Pulse Speed:** 2 (pulses per second)
   - **Pulse Scale:** 1.2
   - **Collection Radius:** 0.5
   - **Auto Collect On Proximity:** false (tap to collect)
4. Make prefab: Drag to `Assets/Prefabs/PowerUps/PowerUpPickup.prefab`
5. Assign prefab to `PowerUpSpawner.Pickup Prefab` field

**Save Location:** `Assets/Prefabs/PowerUps/PowerUpPickup.prefab`

**Note:** Pickups will spawn at random tile positions and can be tapped to collect. They despawn after lifetime expires if not collected.

---

#### 7. Add Power-Up Reward Notification UI

**Steps:**
1. Create UI Canvas (if not exists): Right-click → UI → Canvas
2. Create Panel: Right-click Canvas → UI → Panel
3. Name: "PowerUpRewardNotification"
4. Add components:
   - `PowerUpRewardNotification` component
   - `CanvasGroup` component (for fade animations)
5. Add child UI elements:
   - **Image** (for power-up icon): Name = "PowerUpIcon"
   - **TextMeshProUGUI** (for power-up name): Name = "PowerUpNameText"
   - **TextMeshProUGUI** (for message): Name = "MessageText"
6. Configure `PowerUpRewardNotification` component:
   - **Notification Panel:** Drag the Panel GameObject
   - **Power Up Icon:** Drag PowerUpIcon Image
   - **Power Up Name Text:** Drag PowerUpNameText
   - **Message Text:** Drag MessageText
   - **Display Duration:** 2.5 seconds
   - **Fade In Duration:** 0.3 seconds
   - **Fade Out Duration:** 0.3 seconds

**Save Location:** `Assets/Prefabs/UI/PowerUpRewardNotification.prefab` (optional - can be in scene)

**Note:** Notification will automatically show when power-ups are rewarded or collected.

---

#### 8. Update PowerUpManager in Scene

**Steps:**
1. Find existing PowerUpManager GameObject
2. Configure Inspector:
   - **Power Up Inventory:** Add all power-up ScriptableObject assets:
     - `RevealPowerUp.asset`
     - `SlowMoPowerUp.asset`
     - `SkipPowerUp.asset`
     - `ExtraLifePowerUp.asset`
     - `UndoPowerUp.asset`
     - `PredictPowerUp.asset`
   - **Default Cooldown Duration:** 10 seconds

**Note:** Power-ups added to inventory here will be available for activation. The collection system will add more power-ups to inventory automatically.

---

#### 9. Update GameStateManager

**Steps:**
1. Find GameStateManager GameObject (should already exist)
2. Configure Inspector:
   - **Pattern Manager:** Drag PatternManager GameObject
   - **Scoring System:** Drag ScoringSystem GameObject

---

## Asset Organization Structure

```
Assets/
├── ScriptableObjects/
│   ├── PowerUps/
│   │   ├── RevealPowerUp.asset
│   │   ├── SlowMoPowerUp.asset
│   │   ├── SkipPowerUp.asset
│   │   ├── ExtraLifePowerUp.asset
│   │   ├── UndoPowerUp.asset
│   │   ├── PredictPowerUp.asset
│   │   └── PowerUpRewardConfig_Default.asset
│   ├── Themes/ (or Worlds/)
│   │   ├── World1_Default.asset
│   │   ├── World2_Cyberpunk.asset
│   │   ├── World3_Sunset.asset
│   │   ├── World4_Matrix.asset
│   │   └── World5_Aurora.asset
│   └── DifficultyProfiles/
│       ├── DifficultyProfile_Easy.asset
│       ├── DifficultyProfile_Normal.asset
│       └── DifficultyProfile_Hard.asset
├── Art/
│   ├── Icons/
│   │   └── PowerUps/
│   │       ├── PowerUpIcon_Reveal.png
│   │       ├── PowerUpIcon_SlowMo.png
│   │       ├── PowerUpIcon_Skip.png
│   │       ├── PowerUpIcon_ExtraLife.png
│   │       ├── PowerUpIcon_Undo.png
│   │       └── PowerUpIcon_Predict.png
│   ├── Backgrounds/
│   │   └── Themes/
│   │       ├── ThemeBackground_World1.png
│   │       └── ThemeBackground_World2.png
│   └── VFX/
│       └── PowerUpActivation.prefab
├── Audio/
│   ├── SFX/
│   │   └── PowerUps/
│   │       ├── SFX_PowerUp_Reveal.wav
│   │       ├── SFX_PowerUp_SlowMo.wav
│   │       ├── SFX_PowerUp_Skip.wav
│   │       ├── SFX_PowerUp_ExtraLife.wav
│   │       ├── SFX_PowerUp_Undo.wav
│   │       └── SFX_PowerUp_Predict.wav
│   └── Music/
│       └── Themes/
│           ├── ThemeMusic_World1.mp3
│           └── ThemeMusic_World2.mp3
└── Prefabs/
    ├── PowerUps/
    │   └── PowerUpPickup.prefab
    └── UI/
        ├── PowerUpButtons/
        │   ├── PowerUpButton_Reveal.prefab
        │   ├── PowerUpButton_SlowMo.prefab
        │   ├── PowerUpButton_Skip.prefab
        │   ├── PowerUpButton_ExtraLife.prefab
        │   ├── PowerUpButton_Undo.prefab
        │   └── PowerUpButton_Predict.prefab
        └── PowerUpRewardNotification.prefab
```

---

## Testing Checklist

### Power-Up System
- [ ] Each power-up icon displays correctly in UI
- [ ] Power-up activation triggers correct sound FX
- [ ] Cooldown timers display and count down correctly
- [ ] Power-up effects work as expected:
  - [ ] Reveal replays pattern
  - [ ] SlowMo slows playback by 40%
  - [ ] Skip completes round instantly
  - [ ] ExtraLife forgives one mistake
  - [ ] Undo reverts last input
  - [ ] Predict highlights next tile

### Power-Up Collection System
- [ ] **Milestone Rewards:** Play to depth 5 → Verify Reveal power-up unlocked and added to inventory
- [ ] **Milestone Rewards:** Play to depth 10 → Verify SlowMo power-up unlocked and added to inventory
- [ ] **Level Completion:** Complete a level → Verify level completion reward (10% chance)
- [ ] **Round Completion:** Complete rounds → Verify automatic reward chance (5% chance)
- [ ] **Visual Pickups:** Complete rounds → Verify visual pickup spawns (3% chance)
- [ ] **Visual Pickups:** Tap visual pickup → Verify adds to inventory
- [ ] **Notifications:** Power-up rewarded → Verify notification shows "Power-Up Collected!"
- [ ] **Notifications:** Power-up unlocked → Verify notification shows "Power-Up Unlocked!"
- [ ] **Inventory:** Check UI → Verify power-up buttons show correct inventory counts
- [ ] **Pickup Despawn:** Wait 10 seconds → Verify pickup despawns if not collected

### Theme System
- [ ] Theme switching applies colors, materials, and music correctly
- [ ] Theme unlock status displays correctly in UI

### Difficulty System
- [ ] Difficulty scaling curves work beyond Round 30

### Progression System
- [ ] Progression data saves and loads correctly
- [ ] All ScriptableObject assets serialize properly

### UI & Visuals
- [ ] UI buttons are wired correctly and respond to clicks
- [ ] Visual effects play on power-up activation
- [ ] Game state transitions work correctly (Menu → Game → Game Over)
- [ ] System resets work when starting new game

---

## Notes

- All power-up ScriptableObjects should be created as `PowerUpBase` derived classes (RevealPowerUp, SlowMoPowerUp, etc.), not `PowerUpData` instances
- Theme assets use `WorldData` ScriptableObjects
- Difficulty profiles should have AnimationCurves configured for scaling beyond Round 30
- Save data versioning is handled automatically (version 1)
- Power-up cooldowns are tracked per type, not per instance
- Theme switching is non-destructive (can switch back and forth)
- **Power-Up Collection System:**
  - Milestone rewards work automatically (default milestones: depths 5, 10, 15, 20, 25, 30)
  - System works without `PowerUpRewardConfig` asset (uses defaults)
  - Visual pickups spawn at random tile positions
  - Pickups can be tapped like tiles (uses InputManager collision detection)
  - All rewards add to inventory (don't auto-activate unless using `CollectPowerUp()`)
  - Unlocking a power-up also adds first instance to inventory

---

## Troubleshooting

**Power-ups not activating:**
- Check that PowerUpManager has power-ups in inventory
- Verify button OnClick() is wired to `PowerUpManager.ActivatePowerUpByType()`
- Check cooldown status in PowerUpManager

**Power-ups not collecting:**
- Check `PowerUpRewardSystem` has `Reward Config` assigned (or uses defaults)
- Check `ProgressionManager` exists in scene
- Check milestone depths are correct (5, 10, 15, etc.)
- Verify `PowerUpRewardSystem` is subscribed to events (check console logs)

**Visual pickups not spawning:**
- Check `PowerUpSpawner` has `Pickup Prefab` assigned
- Check `Reward Config` has `Visual Pickup Spawn Chance` > 0 (or uses default 3%)
- Check `PatternManager` exists (needed for tile positions)
- Verify `PowerUpSpawner` is subscribed to PatternManager.OnRoundComplete

**Pickups not collectible:**
- Check `PowerUpPickup` has `CircleCollider2D` (set as Trigger)
- Check `InputManager` exists (handles tap detection)
- Check pickup is on correct layer (same as tiles)
- Verify pickup prefab has `PowerUpPickup` component

**Notifications not showing:**
- Check `PowerUpRewardNotification` has UI references assigned
- Check `PowerUpRewardSystem` exists in scene
- Check notification panel is on correct Canvas (above game elements)
- Verify notification subscribes to reward events

**Themes not switching:**
- Verify ThemeManager has system references assigned
- Check that WorldData assets have all required fields set
- Ensure theme is unlocked in ProgressionManager

**Difficulty scaling not working:**
- Verify DifficultyManager has profiles assigned
- Check that AnimationCurves are configured in DifficultyProfile assets
- Ensure PatternManager queries DifficultyManager for scaled values

**Save data not persisting:**
- Check SaveSystem has write permissions
- Verify SaveData structure matches (version 1)
- Check console for save/load errors

---

**End of Guide**


