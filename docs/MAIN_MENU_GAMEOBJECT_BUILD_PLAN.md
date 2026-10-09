# Main Menu GameObject Build Plan
## New Architecture Implementation Guide

**Purpose**: Complete step-by-step guide for setting up the new main menu UI architecture with mode selection, difficulty selection, and theme management.

**Prerequisites**: 
- All scripts compiled successfully (no errors)
- Scripts created: `ModeSelectionController`, `EndlessArcadeMenuController`, `LevelProgressionMenuController`, `LevelButtonController`
- Scripts updated: `ProgressionManager`, `GuidedLevelMode`, `DifficultyButtonController`

---

## Overview: New Menu Structure

```
Main Menu Flow:
1. Mode Selection (Endless Arcade vs Level Progression)
2. Mode-Specific Options:
   - Endless Arcade → Difficulty Selection (Easy/Normal/Hard) + Theme Display
   - Level Progression → Level Selection List
3. Theme Selection (available from main menu)
```

---

## Complete GameObject Hierarchy

```
MainMenuCanvas (Canvas, Sort Order: 0)
├─ EventSystem (Unity UI - auto-created)
│
├─ ModeSelectionPanel (Panel, initially ACTIVE)
│  ├─ ModeSelectionController (Script Component)
│  ├─ EndlessArcadeButton (Button)
│  │  └─ Wire OnClick → ModeSelectionController.OnEndlessArcadeSelected()
│  └─ LevelProgressionButton (Button)
│     └─ Wire OnClick → ModeSelectionController.OnLevelProgressionSelected()
│
├─ EndlessArcadePanel (Panel, initially DISABLED)
│  ├─ EndlessArcadeMenuController (Script Component)
│  ├─ DifficultySelectionContainer (Empty GameObject)
│  │  ├─ Horizontal Layout Group (Component)
│  │  ├─ EasyButton (Button)
│  │  │  └─ DifficultyButtonController (Script Component)
│  │  ├─ NormalButton (Button)
│  │  │  └─ DifficultyButtonController (Script Component)
│  │  └─ HardButton (Button)
│  │     └─ DifficultyButtonController (Script Component)
│  ├─ ThemeDisplayContainer (Empty GameObject)
│  │  ├─ ThemeIconImage (Image)
│  │  └─ ThemeNameText (TextMeshProUGUI or Text)
│  ├─ ChangeThemeButton (Button, optional)
│  │  └─ Wire OnClick → EndlessArcadeMenuController.OnChangeThemeClicked()
│  ├─ StartButton (Button, initially DISABLED)
│  │  └─ Wire OnClick → EndlessArcadeMenuController.OnStartClicked()
│  └─ BackButton (Button)
│     └─ Wire OnClick → EndlessArcadeMenuController.OnBackClicked()
│
├─ LevelProgressionPanel (Panel, initially DISABLED)
│  ├─ LevelProgressionMenuController (Script Component)
│  ├─ LevelSelectionContainer (Empty GameObject)
│  │  ├─ Vertical Layout Group (Component)
│  │  └─ (Level buttons auto-populated at runtime)
│  └─ BackButton (Button)
│     └─ Wire OnClick → LevelProgressionMenuController.OnBackClicked()
│
├─ ThemeSelectionPanel (Panel, initially DISABLED)
│  ├─ ThemeSelectionPanelController (Script Component, optional)
│  ├─ ThemeButton_World1 (Button)
│  │  └─ ThemeButtonController (Script Component)
│  ├─ ThemeButton_World2 (Button)
│  │  └─ ThemeButtonController (Script Component)
│  └─ ... (more theme buttons)
│
└─ ThemesButton (Button, on main menu)
   └─ Wire OnClick → Show ThemeSelectionPanel
```

---

## Step-by-Step Setup Instructions

### Phase 1: Create Main Menu Canvas Structure

#### Step 1.1: Create or Locate Main Menu Canvas

1. **In Hierarchy**, find or create:
   - **Canvas** named `MainMenuCanvas`
   - If it doesn't exist: Right-click Hierarchy → **UI** → **Canvas**
   - **Rename** to `MainMenuCanvas`

2. **Configure Canvas**:
   - **Render Mode**: `Screen Space - Overlay`
   - **Sort Order**: `0` (or adjust as needed)
   - **Pixel Perfect**: ✅ (optional, for crisp UI)

3. **Ensure EventSystem exists**:
   - Unity auto-creates this when you create a Canvas
   - If missing: Right-click Hierarchy → **UI** → **Event System**

---

### Phase 2: Create Mode Selection Panel

#### Step 2.1: Create ModeSelectionPanel

1. **Right-click** `MainMenuCanvas` → **UI** → **Panel**
2. **Rename** to `ModeSelectionPanel`
3. **Configure Panel**:
   - **Image Component**: 
     - **Color**: White (or transparent if you want no background)
     - **Raycast Target**: ✅ (checked - allows clicks)

#### Step 2.2: Add Mode Selection Buttons

1. **Right-click** `ModeSelectionPanel` → **UI** → **Button**
2. **Rename** to `EndlessArcadeButton`
3. **Set Button Text**:
   - Select `EndlessArcadeButton` → Find **Text** child GameObject
   - Set text to: "Endless Arcade"
   - Adjust font size, color as desired

4. **Repeat** for `LevelProgressionButton`:
   - Right-click `ModeSelectionPanel` → **UI** → **Button**
   - Rename to `LevelProgressionButton`
   - Set text to: "Level Progression"

#### Step 2.3: Add ModeSelectionController Script

1. **Select** `ModeSelectionPanel`
2. **Add Component** → `ModeSelectionController`
3. **Configure Inspector**:
   - **Mode Selection Panel**: Drag `ModeSelectionPanel` (self)
   - **Endless Arcade Panel**: Leave empty (will auto-find)
   - **Level Progression Panel**: Leave empty (will auto-find)

4. **Wire Button Clicks**:
   - **Select** `EndlessArcadeButton`
   - **In Button component**, click **+** under **OnClick()**
   - **Drag** `ModeSelectionPanel` GameObject into object field
   - **Select**: `ModeSelectionController` → `OnEndlessArcadeSelected()`

   - **Repeat** for `LevelProgressionButton`:
     - Click **+** under **OnClick()**
     - **Drag** `ModeSelectionPanel` GameObject
     - **Select**: `ModeSelectionController` → `OnLevelProgressionSelected()`

---

### Phase 3: Create Endless Arcade Panel

#### Step 3.1: Create EndlessArcadePanel

1. **Right-click** `MainMenuCanvas` → **UI** → **Panel**
2. **Rename** to `EndlessArcadePanel`
3. **Initially DISABLED**: Uncheck GameObject checkbox at top of Inspector
4. **Configure Panel**:
   - **Image Component**: 
     - **Color**: White or semi-transparent
     - **Raycast Target**: ✅ (checked)

#### Step 3.2: Create Difficulty Selection Container

1. **Right-click** `EndlessArcadePanel` → **Create Empty**
2. **Rename** to `DifficultySelectionContainer`
3. **Add Component** → **Horizontal Layout Group**
4. **Configure Horizontal Layout Group**:
   - **Spacing**: `50` (adjust as needed)
   - **Child Alignment**: `Middle Center`
   - **Child Controls Size**: 
     - ✅ **Width** (checked)
     - ✅ **Height** (checked)
   - **Child Force Expand**:
     - ❌ **Width** (unchecked)
     - ❌ **Height** (unchecked)

#### Step 3.3: Move/Create Difficulty Buttons

**Option A: Move Existing Difficulty Buttons** (if they exist in scene)

1. **Find** existing difficulty buttons (Easy, Normal, Hard)
2. **Drag** them under `DifficultySelectionContainer`
3. **Rename** if needed:
   - `EasyButton`
   - `NormalButton`
   - `HardButton`

**Option B: Create New Difficulty Buttons**

1. **Right-click** `DifficultySelectionContainer` → **UI** → **Button**
2. **Rename** to `EasyButton`
3. **Set Button Text**: "Easy"
4. **Add Component** → `DifficultyButtonController`
5. **Configure DifficultyButtonController**:
   - **Difficulty Profile**: Drag `DifficultyProfile_Easy.asset` from Project window
   - **Endless Arcade Menu Controller**: Leave empty (will auto-find)

6. **Repeat** for `NormalButton` and `HardButton`:
   - `NormalButton` → `DifficultyProfile_Normal.asset`
   - `HardButton` → `DifficultyProfile_Hard.asset`

#### Step 3.4: Create Theme Display

1. **Right-click** `EndlessArcadePanel` → **Create Empty**
2. **Rename** to `ThemeDisplayContainer`
3. **Right-click** `ThemeDisplayContainer` → **UI** → **Image**
4. **Rename** to `ThemeIconImage`
5. **Configure Image**:
   - **Source Image**: Leave empty (set at runtime)
   - **Preserve Aspect**: ✅ (checked)
   - **RectTransform**: Set size (e.g., 100x100px)

6. **Right-click** `ThemeDisplayContainer` → **UI** → **Text - TextMeshPro** (or **Text**)
7. **Rename** to `ThemeNameText`
8. **Configure Text**:
   - **Text**: "Theme: [Auto]"
   - **Font Size**: 24
   - **Alignment**: Center

#### Step 3.5: Create Start and Back Buttons

1. **Right-click** `EndlessArcadePanel` → **UI** → **Button**
2. **Rename** to `StartButton`
3. **Set Button Text**: "Start"
4. **Initially DISABLED**: 
   - **In Button component**, uncheck **Interactable** checkbox
   - OR uncheck GameObject checkbox (disables entire button)

5. **Right-click** `EndlessArcadePanel` → **UI** → **Button**
6. **Rename** to `BackButton`
7. **Set Button Text**: "Back"

#### Step 3.6: Add EndlessArcadeMenuController Script

1. **Select** `EndlessArcadePanel`
2. **Add Component** → `EndlessArcadeMenuController`
3. **Configure Inspector**:

   **[Panel References]**
   - **Mode Selection Panel**: Drag `ModeSelectionPanel` GameObject
   - **Endless Arcade Panel**: Drag `EndlessArcadePanel` (self)

   **[Difficulty Selection]**
   - **Easy Button**: Drag `EasyButton`
   - **Normal Button**: Drag `NormalButton`
   - **Hard Button**: Drag `HardButton`
   - **Easy Profile**: Drag `DifficultyProfile_Easy.asset`
   - **Normal Profile**: Drag `DifficultyProfile_Normal.asset`
   - **Hard Profile**: Drag `DifficultyProfile_Hard.asset`

   **[Start Button]**
   - **Start Button**: Drag `StartButton`

   **[Theme Display]**
   - **Theme Icon Image**: Drag `ThemeIconImage`
   - **Theme Name Text**: Drag `ThemeNameText`
   - **Change Theme Button**: Drag `ChangeThemeButton` (if created) OR leave empty

   **[System References]**
   - **Game Mode Controller**: Leave empty (auto-finds)
   - **Progression Manager**: Leave empty (auto-finds)
   - **Theme Manager**: Leave empty (auto-finds)

4. **Wire Button Clicks**:
   - **Select** `StartButton`
   - **In Button component**, click **+** under **OnClick()**
   - **Drag** `EndlessArcadePanel` GameObject
   - **Select**: `EndlessArcadeMenuController` → `OnStartClicked()`

   - **Select** `BackButton`
   - **In Button component**, click **+** under **OnClick()**
   - **Drag** `EndlessArcadePanel` GameObject
   - **Select**: `EndlessArcadeMenuController` → `OnBackClicked()`

   - **If ChangeThemeButton exists**:
     - Click **+** under **OnClick()**
     - **Drag** `EndlessArcadePanel` GameObject
     - **Select**: `EndlessArcadeMenuController` → `OnChangeThemeClicked()`

---

### Phase 4: Create Level Progression Panel

#### Step 4.1: Create LevelProgressionPanel

1. **Right-click** `MainMenuCanvas` → **UI** → **Panel**
2. **Rename** to `LevelProgressionPanel`
3. **Initially DISABLED**: Uncheck GameObject checkbox
4. **Configure Panel**: Same as EndlessArcadePanel

#### Step 4.2: Create Level Selection Container

1. **Right-click** `LevelProgressionPanel` → **Create Empty**
2. **Rename** to `LevelSelectionContainer`
3. **Add Component** → **Vertical Layout Group**
4. **Configure Vertical Layout Group**:
   - **Spacing**: `20` (adjust as needed)
   - **Child Alignment**: `Upper Center`
   - **Child Controls Size**: 
     - ✅ **Width** (checked)
     - ✅ **Height** (checked)
   - **Child Force Expand**:
     - ❌ **Width** (unchecked)
     - ✅ **Height** (checked - for equal height buttons)

5. **Add Component** → **Content Size Fitter** (optional, for scrolling)
   - **Horizontal Fit**: `Unconstrained`
   - **Vertical Fit**: `Preferred Size`

6. **Add ScrollRect** (optional, if many levels):
   - **Add Component** → **Scroll Rect**
   - **Content**: Drag `LevelSelectionContainer`
   - **Vertical**: ✅ (checked)
   - **Horizontal**: ❌ (unchecked)

#### Step 4.3: Create Back Button

1. **Right-click** `LevelProgressionPanel` → **UI** → **Button**
2. **Rename** to `BackButton`
3. **Set Button Text**: "Back"

#### Step 4.4: Add LevelProgressionMenuController Script

1. **Select** `LevelProgressionPanel`
2. **Add Component** → `LevelProgressionMenuController`
3. **Configure Inspector**:
   - **Mode Selection Panel**: Drag `ModeSelectionPanel` GameObject
   - **Level Progression Panel**: Drag `LevelProgressionPanel` (self)
   - **Level Selection Container**: Drag `LevelSelectionContainer`
   - **Level Button Prefab**: Leave empty (buttons created at runtime)
   - **Game Mode Controller**: Leave empty (auto-finds)
   - **Guided Level Mode**: Leave empty (auto-finds)

4. **Wire Back Button**:
   - **Select** `BackButton` (under LevelProgressionPanel)
   - **In Button component**, click **+** under **OnClick()**
   - **Drag** `LevelProgressionPanel` GameObject
   - **Select**: `LevelProgressionMenuController` → `OnBackClicked()`

**Note**: Level buttons are auto-created at runtime by `LevelProgressionMenuController` based on LevelConfigs in `GuidedLevelMode`.

---

### Phase 5: Update Theme Selection Panel

#### Step 5.1: Locate or Create ThemeSelectionPanel

1. **Find** existing `ThemeSelectionPanel` (if it exists)
2. **OR create new**: Right-click `MainMenuCanvas` → **UI** → **Panel**
3. **Rename** to `ThemeSelectionPanel`
4. **Initially DISABLED**: Uncheck GameObject checkbox

#### Step 5.2: Ensure Theme Buttons Exist

1. **Verify** theme buttons exist (one per WorldData asset)
2. **Each button** should have:
   - `ThemeButtonController` component
   - **Theme Data** assigned (WorldData asset)
   - UI elements (icon, name text, lock overlay)

3. **If buttons don't exist**, create them:
   - Right-click `ThemeSelectionPanel` → **UI** → **Button**
   - Rename to `ThemeButton_World1`
   - Add `ThemeButtonController` component
   - Assign `World1_Default.asset` to **Theme Data**
   - Repeat for each world/theme

#### Step 5.3: Add Theme Selection Panel Controller (Optional)

1. **Select** `ThemeSelectionPanel`
2. **Add Component** → `ThemeSelectionPanelController` (if you want script-based control)
3. **Configure**:
   - **Theme Selection Panel**: Drag `ThemeSelectionPanel` (self)

---

### Phase 6: Create Themes Button (Main Menu Access)

#### Step 6.1: Create Themes Button

1. **Right-click** `ModeSelectionPanel` → **UI** → **Button**
2. **Rename** to `ThemesButton`
3. **Set Button Text**: "Themes" or "Select Theme"
4. **Wire OnClick**:
   - **In Button component**, click **+** under **OnClick()**
   - **Drag** `ThemeSelectionPanel` GameObject
   - **Select**: `GameObject` → `SetActive (bool)`
   - ✅ **Check the checkbox** (sets to `true` = show panel)

---

### Phase 7: Update System GameObjects

#### Step 7.1: Update ProgressionManager

1. **Find** `ProgressionManager` GameObject in scene
2. **Select** it
3. **In ProgressionManager component**, verify:
   - **Save System**: Assigned (or leave empty - auto-finds)
   - **All Themes**: Add all WorldData assets in order:
     - Element 0: `World1_Default.asset`
     - Element 1: `World2_Cyberpunk.asset`
     - Element 2: `World3_Sunset.asset`
     - Element 3: `World4_Matrix.asset` (or `World4_ArcadePulse.asset`)
     - Element 4: `World5_Aurora.asset` (or `World5_EtherealFlow.asset`)
   - **Important**: Order must match WorldIndex (0, 1, 2, 3, 4...)

#### Step 7.2: Update GuidedLevelMode

1. **Find** `GuidedLevelMode` GameObject in scene
2. **Select** it
3. **In GuidedLevelMode component**, configure:
   - **Level Configs**: Assign all LevelConfig assets
   - **Levels Per World**: Set to number of levels per world (e.g., `5`)
     - **Example**: If World 1 has levels 0-4, World 2 has levels 5-9, set to `5`
   - **World Data Assets**: Add WorldData assets in order:
     - Element 0: `World1_Default.asset`
     - Element 1: `World2_Cyberpunk.asset`
     - Element 2: `World3_Sunset.asset`
     - Element 3: `World4_Matrix.asset`
     - Element 4: `World5_Aurora.asset`

#### Step 7.3: Verify GameModeController

1. **Find** `GameModeController` GameObject
2. **Verify** it has:
   - **Difficulty Profiles** array (Easy, Normal, Hard)
   - **Level Configs** array (all levels)
   - All system references assigned

---

### Phase 8: Update ModeSelectionController References

#### Step 8.1: Wire Panel References

1. **Select** `ModeSelectionPanel`
2. **In ModeSelectionController component**:
   - **Mode Selection Panel**: Drag `ModeSelectionPanel` (self)
   - **Endless Arcade Panel**: Drag `EndlessArcadePanel`
   - **Level Progression Panel**: Drag `LevelProgressionPanel`

---

### Phase 9: Migration from Old Structure

#### Step 9.1: Move Difficulty Buttons (if they exist in old location)

1. **Find** old difficulty buttons (may be in separate Canvases or main menu)
2. **Drag** them under `EndlessArcadePanel` → `DifficultySelectionContainer`
3. **Verify** they have `DifficultyButtonController` components
4. **Update** DifficultyButtonController references:
   - **Endless Arcade Menu Controller**: Drag `EndlessArcadePanel` GameObject

#### Step 9.2: Update GameModeController Methods (if needed)

**Note**: `GameModeController.ShowDifficultyButtons()` and `HideStartButtons()` may need updates to work with new panel structure. These methods currently search by name, which should still work, but you may want to update them to work with panels.

**Optional Update**: Modify `GameModeController.ShowDifficultyButtons()` to show `ModeSelectionPanel` instead of searching for buttons.

---

## Complete Reference Checklist

### ModeSelectionPanel
- [ ] Panel created and active
- [ ] ModeSelectionController component added
- [ ] EndlessArcadeButton created and wired
- [ ] LevelProgressionButton created and wired
- [ ] Panel references assigned in ModeSelectionController

### EndlessArcadePanel
- [ ] Panel created and initially disabled
- [ ] EndlessArcadeMenuController component added
- [ ] DifficultySelectionContainer with Horizontal Layout Group
- [ ] EasyButton, NormalButton, HardButton created/moved
- [ ] DifficultyButtonController on each button
- [ ] Difficulty profiles assigned to buttons
- [ ] ThemeDisplayContainer with ThemeIconImage and ThemeNameText
- [ ] StartButton created and initially disabled
- [ ] BackButton created and wired
- [ ] ChangeThemeButton (optional) created
- [ ] All references assigned in EndlessArcadeMenuController

### LevelProgressionPanel
- [ ] Panel created and initially disabled
- [ ] LevelProgressionMenuController component added
- [ ] LevelSelectionContainer with Vertical Layout Group
- [ ] BackButton created and wired
- [ ] References assigned in LevelProgressionMenuController

### ThemeSelectionPanel
- [ ] Panel exists (or created)
- [ ] Theme buttons created (one per WorldData)
- [ ] ThemeButtonController on each button
- [ ] WorldData assets assigned to buttons

### System GameObjects
- [ ] ProgressionManager has all WorldData assets in All Themes list
- [ ] GuidedLevelMode has Levels Per World configured
- [ ] GuidedLevelMode has World Data Assets assigned
- [ ] GameModeController has Difficulty Profiles and Level Configs

---

## Testing Checklist

### Test 1: Mode Selection
1. **Press Play**
2. **Verify** ModeSelectionPanel is visible
3. **Click** "Endless Arcade" button
4. **Expected**: EndlessArcadePanel shows, ModeSelectionPanel hides
5. **Click** "Back" button
6. **Expected**: Returns to ModeSelectionPanel

### Test 2: Endless Arcade Flow
1. **Select** "Endless Arcade"
2. **Verify** difficulty buttons are visible
3. **Click** Easy button
4. **Expected**: Start button becomes enabled
5. **Verify** theme display shows highest unlocked theme
6. **Click** Start button
7. **Expected**: Game starts with Easy difficulty

### Test 3: Level Progression Flow
1. **Select** "Level Progression"
2. **Verify** LevelProgressionPanel shows
3. **Verify** level buttons are auto-populated
4. **Click** a level button
5. **Expected**: Game starts with that level

### Test 4: Theme Selection
1. **Click** "Themes" button from main menu
2. **Expected**: ThemeSelectionPanel shows
3. **Verify** only unlocked themes are selectable
4. **Click** an unlocked theme
5. **Expected**: Theme applies (if in Endless Arcade mode)

### Test 5: World Completion
1. **Complete** all levels in World 1 (Level Progression mode)
2. **Expected**: World 2 theme unlocks
3. **Verify** World 2 theme available in Endless Arcade mode
4. **Verify** World 2 theme shows as highest unlocked

---

## Troubleshooting

### Issue: Panels don't show/hide correctly
**Solution**: 
- Verify panel GameObjects are assigned in controller components
- Check GameObject active states (ModeSelectionPanel should be active initially)
- Verify button OnClick events are wired correctly

### Issue: Difficulty buttons don't enable Start button
**Solution**:
- Verify DifficultyButtonController has EndlessArcadeMenuController reference
- Check that DifficultyButtonController calls `OnDifficultySelected()` (not `OnButtonClicked()`)
- Verify EndlessArcadeMenuController has StartButton reference

### Issue: Level buttons not appearing
**Solution**:
- Verify GuidedLevelMode has LevelConfigs assigned
- Check LevelProgressionMenuController has LevelSelectionContainer reference
- Verify GuidedLevelMode GameObject exists in scene

### Issue: Themes not unlocking
**Solution**:
- Verify ProgressionManager has all WorldData assets in All Themes list
- Check GuidedLevelMode has Levels Per World configured correctly
- Verify GuidedLevelMode has World Data Assets assigned
- Check that levels are being completed (CheckWorldCompletion is called)

### Issue: Highest theme not showing
**Solution**:
- Verify ProgressionManager.GetHighestUnlockedTheme() works
- Check World 1 is unlocked (should be automatic)
- Verify EndlessArcadeMenuController has ProgressionManager reference

---

## Quick Reference: Component Field Assignments

### ModeSelectionController
```
Mode Selection Panel → ModeSelectionPanel GameObject
Endless Arcade Panel → EndlessArcadePanel GameObject
Level Progression Panel → LevelProgressionPanel GameObject
```

### EndlessArcadeMenuController
```
Mode Selection Panel → ModeSelectionPanel GameObject
Endless Arcade Panel → EndlessArcadePanel GameObject
Easy Button → EasyButton GameObject
Normal Button → NormalButton GameObject
Hard Button → HardButton GameObject
Easy Profile → DifficultyProfile_Easy.asset
Normal Profile → DifficultyProfile_Normal.asset
Hard Profile → DifficultyProfile_Hard.asset
Start Button → StartButton GameObject
Theme Icon Image → ThemeIconImage GameObject
Theme Name Text → ThemeNameText GameObject
Change Theme Button → ChangeThemeButton GameObject (optional)
```

### LevelProgressionMenuController
```
Mode Selection Panel → ModeSelectionPanel GameObject
Level Progression Panel → LevelProgressionPanel GameObject
Level Selection Container → LevelSelectionContainer GameObject
```

### DifficultyButtonController (on each difficulty button)
```
Difficulty Profile → DifficultyProfile asset (Easy/Normal/Hard)
Endless Arcade Menu Controller → EndlessArcadePanel GameObject (optional)
```

### ProgressionManager
```
Save System → SaveSystem GameObject (optional)
All Themes → [World1_Default, World2_Cyberpunk, World3_Sunset, ...] (in order)
```

### GuidedLevelMode
```
Level Configs → [All LevelConfig assets]
Levels Per World → 5 (or your number)
World Data Assets → [World1_Default, World2_Cyberpunk, ...] (in order)
```

---

## Notes

- **Auto-finding**: Most scripts auto-find references if not assigned, but explicit assignment is recommended for clarity
- **Panel States**: ModeSelectionPanel should be active initially, others disabled
- **Button States**: StartButton should be disabled initially, enabled after difficulty selection
- **Theme Display**: Updates automatically when panel is shown (OnEnable)
- **Level Buttons**: Created at runtime, no need to manually create them

---

**This completes the Unity GameObject build plan. Follow these steps in order to set up the new main menu architecture.**

---

## ⚠️ IMPORTANT: What This Plan Covers vs. Full Game Setup

### ✅ What This Plan Covers (Main Menu Only)
- Mode selection UI (Endless Arcade vs Level Progression)
- Endless Arcade menu (difficulty selection, theme display, start button)
- Level Progression menu (level selection)
- Theme selection panel
- Menu navigation and flow

### ❌ What's NOT Covered (Required for Full Game)
To get a **fully functional game**, you also need:

1. **Gameplay Systems Setup** (from `UNITY_SCENE_WIRING_GUIDE.md`):
   - GameModeController wiring
   - BoardSpawner setup
   - PatternManager wiring
   - InputManager setup
   - SequencePlayer setup
   - BoardVisualsController setup
   - ScoringSystem wiring
   - PowerUpManager setup
   - HUDController setup (Canvas, text fields)
   - GameOverController setup (Canvas, text fields, buttons)

2. **ScriptableObject Assets** (from `UNITY_SCENE_WIRING_GUIDE.md`):
   - DifficultyProfile assets (Easy, Normal, Hard)
   - LevelConfig assets (at least 3-5 levels)
   - WorldData assets (5 themes/worlds)
   - ScoringConfig asset (optional)
   - StreakConfig asset (optional)

3. **Scene Setup**:
   - Camera configuration
   - Lighting setup
   - AudioManager setup
   - EventSystem (usually auto-created)

4. **HUD Canvas Setup**:
   - Create HUD Canvas (separate from menu canvas)
   - Add HUDController component
   - Create text fields (Depth, Streak, Score)
   - Wire text fields to HUDController

5. **Game Over Screen Setup**:
   - Create GameOverCanvas
   - Add GameOverController component
   - Create text fields (Score, Depth, Streak)
   - Create buttons (Play Again, Main Menu)
   - Wire buttons to GameOverController

### 📋 Complete Setup Checklist

**Phase 1: Main Menu (This Plan)**
- [ ] Complete MAIN_MENU_GAMEOBJECT_BUILD_PLAN.md steps

**Phase 2: Gameplay Systems**
- [ ] Follow `UNITY_SCENE_WIRING_GUIDE.md` for:
  - [ ] GameModeController setup
  - [ ] BoardSpawner setup
  - [ ] PatternManager wiring
  - [ ] InputManager setup
  - [ ] SequencePlayer setup
  - [ ] BoardVisualsController setup
  - [ ] ScoringSystem wiring
  - [ ] PowerUpManager setup

**Phase 3: HUD Setup**
- [ ] Create HUD Canvas (Sort Order: 1, above menu)
- [ ] Add HUDController component
- [ ] Create DepthText (TextMeshPro or Text)
- [ ] Create StreakText (TextMeshPro or Text)
- [ ] Create ScoreText (TextMeshPro or Text)
- [ ] Create PowerUpIconsContainer (empty GameObject)
- [ ] Wire all fields to HUDController
- [ ] Add CanvasGroup to HUD Canvas (for intensity scaling)

**Phase 4: Game Over Screen**
- [ ] Create GameOverCanvas (Sort Order: 2, above HUD)
- [ ] Add GameOverController component
- [ ] Create ScoreText (TextMeshPro or Text)
- [ ] Create DepthText (TextMeshPro or Text)
- [ ] Create StreakText (TextMeshPro or Text)
- [ ] Create PlayAgainButton
- [ ] Create MainMenuButton
- [ ] Wire all fields to GameOverController
- [ ] Initially DISABLE GameOverCanvas

**Phase 5: Assets**
- [ ] Create DifficultyProfile_Easy.asset
- [ ] Create DifficultyProfile_Normal.asset
- [ ] Create DifficultyProfile_Hard.asset
- [ ] Create LevelConfig assets (minimum 3, recommended 5+)
- [ ] Create WorldData assets (minimum 5 themes)
- [ ] Create ScoringConfig asset (optional)
- [ ] Create StreakConfig asset (optional)

**Phase 6: System References**
- [ ] Assign all DifficultyProfiles to GameModeController
- [ ] Assign all LevelConfigs to GameModeController
- [ ] Assign all LevelConfigs to GuidedLevelMode
- [ ] Assign all WorldData assets to ProgressionManager
- [ ] Assign WorldData assets to GuidedLevelMode (World Data Assets array)
- [ ] Configure GuidedLevelMode.LevelsPerWorld

**Phase 7: Testing**
- [ ] Test mode selection flow
- [ ] Test Endless Arcade difficulty selection
- [ ] Test Level Progression level selection
- [ ] Test theme selection
- [ ] Test gameplay (board spawns, patterns work)
- [ ] Test HUD updates (depth, streak, score)
- [ ] Test game over screen
- [ ] Test Play Again functionality
- [ ] Test world completion and theme unlocking

---

## Quick Reference: Related Documentation

- **`UNITY_SCENE_WIRING_GUIDE.md`** - Complete gameplay systems setup
- **`PHASE_2_ASSET_SETUP_GUIDE.md`** - ScriptableObject asset creation
- **`HUD_POSITIONING_IN_UNITY.md`** - HUD layout guide
- **`SCRIPTABLEOBJECT_ASSETS_REFERENCE.md`** - Asset reference guide

---

**Summary**: This plan gets you a **functional menu system**. For a **fully playable game**, you must also complete the gameplay systems setup from `UNITY_SCENE_WIRING_GUIDE.md` and create all required assets.

