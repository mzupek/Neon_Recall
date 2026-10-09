# Master Setup Plan - Complete Game Implementation
## Step-by-Step Guide to a Fully Functional, Testable Game

**Purpose**: This is the **single source of truth** for setting up Neon Recall from scratch to a fully playable, testable game.

**Prerequisites**: 
- Unity project with all scripts compiled (no errors)
- Basic Unity knowledge (creating GameObjects, assigning components, wiring references)

---

## 📋 Overview: What We're Building

A complete game with:
- ✅ Main menu with mode selection (Endless Arcade vs Level Progression)
- ✅ Difficulty selection (Easy/Normal/Hard for Endless Arcade)
- ✅ Level selection (for Level Progression)
- ✅ Theme selection and unlocking system
- ✅ Full gameplay (board, patterns, input, scoring)
- ✅ In-game HUD (depth, streak, score)
- ✅ Game Over screen
- ✅ Save/load progression

---

## 🎯 Phase Order (Follow Sequentially)

1. **Phase 1: Create ScriptableObject Assets** (Foundation)
2. **Phase 2: Setup Core Gameplay Systems** (Game Logic)
3. **Phase 3: Setup Main Menu UI** (User Entry Point)
4. **Phase 4: Setup HUD** (In-Game Display)
5. **Phase 5: Setup Game Over Screen** (End Game Flow)
6. **Phase 6: Wire System References** (Connect Everything)
7. **Phase 7: Testing & Validation** (Verify It Works)

---

## Phase 1: Create ScriptableObject Assets

**Goal**: Create all data assets needed for the game to run.

**Time Estimate**: 30-45 minutes

### Step 1.1: Create Folder Structure

In Unity Project window, create these folders:
```
Assets/
├─ ScriptableObjects/
│  ├─ DifficultyProfiles/
│  ├─ LevelConfigs/
│  ├─ WorldData/
│  ├─ ScoringConfigs/
│  └─ StreakConfigs/
```

### Step 1.2: Create Difficulty Profiles (3 assets)

**Easy DifficultyProfile**:
1. Right-click `DifficultyProfiles/` → **Create** → **Neon Recall** → **Config** → **Difficulty Profile**
2. Name: `DifficultyProfile_Easy`
3. Configure:
   ```
   Grid Size: 5
   Initial Pattern Length: 3
   Pattern Length Increment: 1
   Playback Speed Base: 1.2
   Recall Trace Enabled By Default: ✓ true
   Recall Trace Min Pattern Length: 3
   HUD Intensity: 1.0
   Mistake Tolerance: 1
   Score Multiplier: 0.8
   ```

**Normal DifficultyProfile**:
1. Create → **Difficulty Profile**
2. Name: `DifficultyProfile_Normal`
3. Configure:
   ```
   Grid Size: 7
   Initial Pattern Length: 3
   Pattern Length Increment: 1
   Playback Speed Base: 1.0
   Recall Trace Enabled By Default: ✓ true
   Recall Trace Min Pattern Length: 6
   HUD Intensity: 1.0
   Mistake Tolerance: 0
   Score Multiplier: 1.0
   ```

**Hard DifficultyProfile**:
1. Create → **Difficulty Profile**
2. Name: `DifficultyProfile_Hard`
3. Configure:
   ```
   Grid Size: 9
   Initial Pattern Length: 3
   Pattern Length Increment: 1
   Playback Speed Base: 0.8
   Recall Trace Enabled By Default: ✗ false
   Recall Trace Min Pattern Length: 999
   HUD Intensity: 0.8
   Mistake Tolerance: 0
   Score Multiplier: 1.5
   ```

### Step 1.3: Create Level Configs (Minimum 5, one per world level)

**Level 1 (Tutorial)**:
1. Right-click `LevelConfigs/` → **Create** → **Neon Recall** → **Config** → **Level Config**
2. Name: `LevelConfig_01_Tutorial`
3. Configure:
   ```
   Level Name: "Tutorial"
   Level Index: 0
   Grid Size: 3
   Goal Type: Complete Rounds
   Goal Value: 3
   Initial Pattern Length: 2
   Pattern Length Increment: 1
   Playback Speed: 1.2
   Force Recall Trace: ✓ true
   Use Timer: ✗ false
   Base Score Reward: 100
   Unlocks Next Level: ✓ true
   ```

**Level 2**:
1. Create → **Level Config**
2. Name: `LevelConfig_02_Streak`
3. Configure:
   ```
   Level Name: "Streak Challenge"
   Level Index: 1
   Grid Size: 4
   Goal Type: Reach Streak
   Goal Value: 5
   Initial Pattern Length: 3
   Pattern Length Increment: 1
   Playback Speed: 1.0
   Force Recall Trace: ✗ false
   Use Timer: ✗ false
   Base Score Reward: 150
   Unlocks Next Level: ✓ true
   ```

**Level 3**:
1. Create → **Level Config**
2. Name: `LevelConfig_03_Depth`
3. Configure:
   ```
   Level Name: "Depth Challenge"
   Level Index: 2
   Grid Size: 5
   Goal Type: Reach Depth
   Goal Value: 8
   Initial Pattern Length: 3
   Pattern Length Increment: 1
   Playback Speed: 1.0
   Force Recall Trace: ✗ false
   Use Timer: ✗ false
   Base Score Reward: 200
   Unlocks Next Level: ✓ true
   ```

**Level 4** (Optional but recommended):
1. Create → **Level Config**
2. Name: `LevelConfig_04_Advanced`
3. Configure:
   ```
   Level Name: "Advanced"
   Level Index: 3
   Grid Size: 6
   Goal Type: Complete Rounds
   Goal Value: 5
   Initial Pattern Length: 4
   Pattern Length Increment: 1
   Playback Speed: 0.9
   Force Recall Trace: ✗ false
   Use Timer: ✗ false
   Base Score Reward: 250
   Unlocks Next Level: ✓ true
   ```

**Level 5** (Optional but recommended):
1. Create → **Level Config**
2. Name: `LevelConfig_05_Expert`
3. Configure:
   ```
   Level Name: "Expert"
   Level Index: 4
   Grid Size: 7
   Goal Type: Reach Depth
   Goal Value: 10
   Initial Pattern Length: 4
   Pattern Length Increment: 1
   Playback Speed: 0.8
   Force Recall Trace: ✗ false
   Use Timer: ✗ false
   Base Score Reward: 300
   Unlocks Next Level: ✓ true
   ```

**Note**: Create at least 5 levels (one per world). You can create more if desired.

### Step 1.4: Create World Data Assets (5 themes)

**World 1 (Default/Neon)**:
1. Right-click `WorldData/` → **Create** → **Neon Recall** → **Progression** → **World Data**
2. Name: `World1_Default`
3. Configure:
   ```
   World Name: "Neon"
   World Index: 0
   World Icon: (assign sprite from Assets/Art/Icons/Worlds/)
   Is Unlocked: ✓ true (World 1 always unlocked)
   Primary Color: Cyan (#00FFFF)
   Secondary Color: Magenta (#FF00FF)
   Background Music: (assign audio clip)
   ```

**World 2**:
1. Create → **World Data**
2. Name: `World2_Cyberpunk`
3. Configure:
   ```
   World Name: "Cyberpunk"
   World Index: 1
   World Icon: (assign sprite)
   Is Unlocked: ✗ false (unlocks when World 1 completed)
   Primary Color: Green (#00FF00)
   Secondary Color: Blue (#0000FF)
   Background Music: (assign audio clip)
   ```

**World 3**:
1. Create → **World Data**
2. Name: `World3_Sunset`
3. Configure:
   ```
   World Name: "Sunset"
   World Index: 2
   World Icon: (assign sprite)
   Is Unlocked: ✗ false
   Primary Color: Orange (#FF6600)
   Secondary Color: Red (#FF0000)
   Background Music: (assign audio clip)
   ```

**World 4**:
1. Create → **World Data**
2. Name: `World4_Matrix`
3. Configure:
   ```
   World Name: "Matrix"
   World Index: 3
   World Icon: (assign sprite)
   Is Unlocked: ✗ false
   Primary Color: Green (#00FF00)
   Secondary Color: Dark Green (#008000)
   Background Music: (assign audio clip)
   ```

**World 5**:
1. Create → **World Data**
2. Name: `World5_Aurora`
3. Configure:
   ```
   World Name: "Aurora"
   World Index: 4
   World Icon: (assign sprite)
   Is Unlocked: ✗ false
   Primary Color: Cyan (#00FFFF)
   Secondary Color: Purple (#8000FF)
   Background Music: (assign audio clip)
   ```

### Step 1.5: Create Optional Config Assets

**ScoringConfig** (Optional but recommended):
1. Right-click `ScoringConfigs/` → **Create** → **Neon Recall** → **Config** → **Scoring Config**
2. Name: `ScoringConfig_Default`
3. Configure:
   ```
   Base Score Per Pattern: 100
   Depth Score Multiplier: 10
   Streak Tiers: [5, 10, 20, 50]
   Streak Multipliers: [1.2, 1.5, 2.0, 3.0]
   Max Streak Multiplier: 3.0
   Difficulty Multiplier Easy: 0.8
   Difficulty Multiplier Normal: 1.0
   Difficulty Multiplier Hard: 1.5
   ```

**StreakConfig** (Optional but recommended):
1. Right-click `StreakConfigs/` → **Create** → **Neon Recall** → **Config** → **Streak Config**
2. Name: `StreakConfig_Default`
3. Configure:
   ```
   Tier Thresholds: [5, 10, 20, 50, 100]
   Tier Multipliers: [1.1, 1.3, 1.6, 2.0, 2.5]
   Max Streak Cap: 100
   ```

**✅ Phase 1 Complete**: All assets created. Proceed to Phase 2.

---

## Phase 2: Setup Core Gameplay Systems

**Goal**: Create and wire all gameplay system GameObjects.

**Time Estimate**: 45-60 minutes

### Step 2.1: Create Systems Folder Structure

In Hierarchy, create this structure:
```
Gameplay (Scene Root)
├─ Systems
├─ Board
├─ Gameplay Systems
├─ UI
├─ Audio
└─ Main Camera
```

### Step 2.2: Create Core System GameObjects

**GameModeController**:
1. Right-click `Systems/` → **Create Empty**
2. Name: `GameModeController`
3. **Add Component** → `GameModeController`
4. **Configure** (leave empty for now, will wire in Phase 6)

**RunController Prefab**:
1. Right-click `Systems/` → **Create Empty**
2. Name: `RunController`
3. **Add Component** → `RunController`
4. **Drag** to `Assets/Prefabs/` folder to create prefab
5. **Delete** from scene (we'll use prefab reference)

**PowerUpManager**:
1. Right-click `Systems/` → **Create Empty**
2. Name: `PowerUpManager`
3. **Add Component** → `PowerUpManager`

**ScoringSystem**:
1. Right-click `Systems/` → **Create Empty**
2. Name: `ScoringSystem`
3. **Add Component** → `ScoringSystem`
4. **Configure**:
   - **Scoring Config**: Drag `ScoringConfig_Default` (if created)
   - **Streak Config**: Drag `StreakConfig_Default` (if created)

**ProgressionManager**:
1. Right-click `Systems/` → **Create Empty**
2. Name: `ProgressionManager`
3. **Add Component** → `ProgressionManager`
4. **Configure**:
   - **All Themes**: Add array of 5 elements
     - Element 0: `World1_Default`
     - Element 1: `World2_Cyberpunk`
     - Element 2: `World3_Sunset`
     - Element 3: `World4_Matrix`
     - Element 4: `World5_Aurora`

**GuidedLevelMode**:
1. Right-click `Systems/` → **Create Empty**
2. Name: `GuidedLevelMode`
3. **Add Component** → `GuidedLevelMode`
4. **Configure**:
   - **Level Configs**: Add all LevelConfig assets (5+)
   - **Levels Per World**: `5` (or number of levels per world)
   - **World Data Assets**: Add all WorldData assets in order

**EndlessArcadeMode**:
1. Right-click `Systems/` → **Create Empty**
2. Name: `EndlessArcadeMode`
3. **Add Component** → `EndlessArcadeMode`
4. **Configure**:
   - **Easy Profile**: `DifficultyProfile_Easy`
   - **Normal Profile**: `DifficultyProfile_Normal`
   - **Hard Profile**: `DifficultyProfile_Hard`

**ThemeManager**:
1. Right-click `Systems/` → **Create Empty**
2. Name: `ThemeManager`
3. **Add Component** → `ThemeManager`
4. **Configure**:
   - **Default Theme**: `World1_Default`
   - **All Themes**: Add all WorldData assets

### Step 2.3: Create Board System GameObjects

**BoardSpawner**:
1. Right-click `Board/` → **Create Empty**
2. Name: `BoardSpawner`
3. **Add Component** → `BoardSpawner`
4. **Configure** (will wire in Phase 6):
   - **Use Fixed Container**: ✗ **UNCHECKED**
   - **Grid Size**: `9` (default, overridden at runtime)

**BoardVisualsController**:
1. Right-click `Board/` → **Create Empty`
2. Name: `BoardVisualsController`
3. **Add Component** → `BoardVisualsController`
4. **Configure** (will wire in Phase 6)

### Step 2.4: Create Gameplay System GameObjects

**PatternManager**:
1. Right-click `Gameplay Systems/` → **Create Empty**
2. Name: `PatternManager`
3. **Add Component** → `PatternManager`
4. **Configure** (will wire in Phase 6)

**SequencePlayer**:
1. Right-click `Gameplay Systems/` → **Create Empty`
2. Name: `SequencePlayer`
3. **Add Component** → `SequencePlayer`
4. **Configure** (will wire in Phase 6)

**InputManager**:
1. Right-click `Gameplay Systems/` → **Create Empty`
2. Name: `InputManager`
3. **Add Component** → `InputManager`
4. **Configure** (will wire in Phase 6)

### Step 2.5: Create Audio System

**AudioManager**:
1. Right-click `Audio/` → **Create Empty`
2. Name: `AudioManager`
3. **Add Component** → `AudioManager`
4. **Configure** (assign audio clips if available)

**✅ Phase 2 Complete**: Core systems created. Proceed to Phase 3.

---

## Phase 3: Setup Main Menu UI

**Goal**: Create the main menu with mode selection, difficulty selection, and theme selection.

**Time Estimate**: 60-90 minutes

**Follow the complete guide**: `docs/MAIN_MENU_GAMEOBJECT_BUILD_PLAN.md`

### Quick Summary:

1. **Create MainMenuCanvas** (Canvas, Sort Order: 0)
2. **Create ModeSelectionPanel** with:
   - ModeSelectionController component
   - EndlessArcadeButton
   - LevelProgressionButton
3. **Create EndlessArcadePanel** (initially disabled) with:
   - EndlessArcadeMenuController component
   - DifficultySelectionContainer (Horizontal Layout Group)
   - EasyButton, NormalButton, HardButton (with DifficultyButtonController)
   - ThemeDisplayContainer (ThemeIconImage, ThemeNameText)
   - StartButton (initially disabled)
   - BackButton
4. **Create LevelProgressionPanel** (initially disabled) with:
   - LevelProgressionMenuController component
   - LevelSelectionContainer (Vertical Layout Group)
   - BackButton
5. **Create ThemeSelectionPanel** (initially disabled) with:
   - Theme buttons (one per WorldData)
   - ThemeButtonController on each button

**✅ Phase 3 Complete**: Main menu UI created. Proceed to Phase 4.

---

## Phase 4: Setup HUD (In-Game Display)

**Goal**: Create the in-game HUD that shows depth, streak, and score.

**Time Estimate**: 20-30 minutes

### Step 4.1: Create HUD Canvas

1. Right-click `UI/` → **UI** → **Canvas**
2. Name: `HUDCanvas`
3. **Configure Canvas**:
   - **Render Mode**: `Screen Space - Overlay`
   - **Sort Order**: `1` (above menu canvas)
   - **Pixel Perfect**: ✅ (optional)

### Step 4.2: Create HUD Elements

**HUDController GameObject**:
1. Right-click `HUDCanvas/` → **Create Empty**
2. Name: `HUDController`
3. **Add Component** → `HUDController`
4. **Add Component** → **Canvas Group** (for intensity scaling)

**Depth Text**:
1. Right-click `HUDCanvas/` → **UI** → **Text - TextMeshPro** (or **Text**)
2. Name: `DepthText`
3. **Position**: Top-left corner (use RectTransform anchors)
4. **Configure Text**:
   - **Text**: "Depth: 0"
   - **Font Size**: 24
   - **Color**: White (or theme color)

**Streak Text**:
1. Right-click `HUDCanvas/` → **UI** → **Text - TextMeshPro** (or **Text**)
2. Name: `StreakText`
3. **Position**: Below DepthText
4. **Configure Text**:
   - **Text**: "Streak: 0x"
   - **Font Size**: 24
   - **Color**: White (or theme color)

**Score Text**:
1. Right-click `HUDCanvas/` → **UI** → **Text - TextMeshPro** (or **Text**)
2. Name: `ScoreText`
3. **Position**: Top-right corner (use RectTransform anchors)
4. **Configure Text**:
   - **Text**: "Score: 0"
   - **Font Size**: 24
   - **Color**: White (or theme color)
   - **Alignment**: Right

**PowerUp Icons Container**:
1. Right-click `HUDCanvas/` → **Create Empty**
2. Name: `PowerUpIconsContainer`
3. **Position**: Top-center or top-right area

### Step 4.3: Wire HUDController

**Select HUDController GameObject**:
1. **In HUDController component**:
   - **Depth Text**: Drag `DepthText` (Unity Text field)
   - **Depth Text TMP**: Drag `DepthText` (TextMeshPro field, if using TMP)
   - **Streak Text**: Drag `StreakText`
   - **Streak Text TMP**: Drag `StreakText` (if using TMP)
   - **Score Text**: Drag `ScoreText`
   - **Score Text TMP**: Drag `ScoreText` (if using TMP)
   - **Power Up Icons Container**: Drag `PowerUpIconsContainer`
   - **HUD Canvas Group**: Drag `HUDCanvas` (or create CanvasGroup on HUDController)

2. **Initially DISABLE** HUDCanvas (will be enabled when game starts)

**✅ Phase 4 Complete**: HUD created. Proceed to Phase 5.

---

## Phase 5: Setup Game Over Screen

**Goal**: Create the game over screen that shows final stats and allows restart/menu.

**Time Estimate**: 20-30 minutes

### Step 5.1: Create Game Over Canvas

1. Right-click `UI/` → **UI** → **Canvas**
2. Name: `GameOverCanvas`
3. **Configure Canvas**:
   - **Render Mode**: `Screen Space - Overlay`
   - **Sort Order**: `2` (above HUD and menu)
   - **Pixel Perfect**: ✅ (optional)

### Step 5.2: Create Game Over Panel

1. Right-click `GameOverCanvas/` → **UI** → **Panel**
2. Name: `GameOverPanel`
3. **Configure Panel**:
   - **Image Color**: Semi-transparent black (for overlay effect)
   - **RectTransform**: Stretch to fill screen

### Step 5.3: Create Game Over Elements

**GameOverController GameObject**:
1. Right-click `GameOverPanel/` → **Create Empty**
2. Name: `GameOverController`
3. **Add Component** → `GameOverController`
4. **Add Component** → **Canvas Group** (for fade effects)

**Game Over Title**:
1. Right-click `GameOverPanel/` → **UI** → **Text - TextMeshPro** (or **Text**)
2. Name: `GameOverTitle`
3. **Configure Text**:
   - **Text**: "Game Over"
   - **Font Size**: 48
   - **Alignment**: Center
   - **Position**: Top-center

**Score Text**:
1. Right-click `GameOverPanel/` → **UI** → **Text - TextMeshPro** (or **Text**)
2. Name: `ScoreText`
3. **Configure Text**:
   - **Text**: "Score: 0"
   - **Font Size**: 32
   - **Alignment**: Center
   - **Position**: Center (below title)

**Depth Text**:
1. Right-click `GameOverPanel/` → **UI** → **Text - TextMeshPro** (or **Text**)
2. Name: `DepthText`
3. **Configure Text**:
   - **Text**: "Depth: 0"
   - **Font Size**: 32
   - **Alignment**: Center
   - **Position**: Below ScoreText

**Streak Text**:
1. Right-click `GameOverPanel/` → **UI** → **Text - TextMeshPro** (or **Text**)
2. Name: `StreakText`
3. **Configure Text**:
   - **Text**: "Streak: 0"
   - **Font Size**: 32
   - **Alignment**: Center
   - **Position**: Below DepthText

**Play Again Button**:
1. Right-click `GameOverPanel/` → **UI** → **Button**
2. Name: `PlayAgainButton`
3. **Set Button Text**: "Play Again"
4. **Position**: Below stats, left side

**Main Menu Button**:
1. Right-click `GameOverPanel/` → **UI** → **Button**
2. Name: `MainMenuButton`
3. **Set Button Text**: "Main Menu"
4. **Position**: Below stats, right side

### Step 5.4: Wire GameOverController

**Select GameOverController GameObject**:
1. **In GameOverController component**:
   - **Game Over Canvas**: Drag `GameOverCanvas`
   - **Score Text**: Drag `ScoreText`
   - **Score Text TMP**: Drag `ScoreText` (if using TMP)
   - **Depth Text**: Drag `DepthText`
   - **Depth Text TMP**: Drag `DepthText` (if using TMP)
   - **Streak Text**: Drag `StreakText`
   - **Streak Text TMP**: Drag `StreakText` (if using TMP)
   - **Play Again Button**: Drag `PlayAgainButton`
   - **Main Menu Button**: Drag `MainMenuButton`
   - **Canvas Group**: Drag `GameOverController` (or GameOverCanvas)

2. **Wire Button Clicks**:
   - **Select** `PlayAgainButton`
   - **In Button component**, click **+** under **OnClick()**
   - **Drag** `GameOverController` GameObject
   - **Select**: `GameOverController` → `OnPlayAgainClicked()` (or method name)

   - **Select** `MainMenuButton`
   - **In Button component**, click **+** under **OnClick()**
   - **Drag** `GameOverController` GameObject
   - **Select**: `GameOverController` → `OnMainMenuClicked()` (or method name)

3. **Initially DISABLE** GameOverCanvas (will be enabled when game ends)

**✅ Phase 5 Complete**: Game Over screen created. Proceed to Phase 6.

---

## Phase 6: Wire System References

**Goal**: Connect all systems together so they can communicate.

**Time Estimate**: 30-45 minutes

### Step 6.1: Wire GameModeController

**Select GameModeController GameObject**:

1. **System References**:
   - **Board Spawner**: Drag `BoardSpawner`
   - **Pattern Manager**: Drag `PatternManager`
   - **Board Visuals Controller**: Drag `BoardVisualsController`
   - **Run Controller Prefab**: Drag `RunController` prefab from Assets/Prefabs/
   - **Guided Level Mode**: Drag `GuidedLevelMode`
   - **Endless Arcade Mode**: Drag `EndlessArcadeMode`
   - **HUD Controller**: Drag `HUDController`
   - **Scoring System**: Drag `ScoringSystem`

2. **Default Configs**:
   - **Difficulty Profiles** (array, size 3):
     - Element 0: `DifficultyProfile_Easy`
     - Element 1: `DifficultyProfile_Normal`
     - Element 2: `DifficultyProfile_Hard`
   - **Level Configs** (array, size 5+):
     - Add all LevelConfig assets

### Step 6.2: Wire PatternManager

**Select PatternManager GameObject**:

1. **System References**:
   - **Sequence Player**: Drag `SequencePlayer`
   - **Input Manager**: Drag `InputManager`
   - **Board Visuals Controller**: Drag `BoardVisualsController`
   - **Run Controller**: Leave empty (set at runtime)
   - **Scoring System**: Drag `ScoringSystem`
   - **Power Up Manager**: Drag `PowerUpManager`

### Step 6.3: Wire BoardSpawner

**Select BoardSpawner GameObject**:

1. **Prefab**:
   - **Tile Prefab**: Drag tile prefab (or create one if missing)

2. **Configuration**:
   - **Use Fixed Container**: ✗ **UNCHECKED**
   - **Grid Size**: `9` (default, overridden at runtime)
   - **Spacing**: `1.2`

3. **System References**:
   - **Pattern Manager**: Drag `PatternManager`
   - **Board Visuals Controller**: Drag `BoardVisualsController`

### Step 6.4: Wire BoardVisualsController

**Select BoardVisualsController GameObject**:

1. **System References**:
   - **Board Spawner**: Drag `BoardSpawner`
   - **Pattern Manager**: Drag `PatternManager`

2. **Configuration**:
   - **Path Timing Config**: Create or assign PathTimingConfig asset

### Step 6.5: Wire SequencePlayer

**Select SequencePlayer GameObject**:

1. **System References**:
   - **Board Visuals Controller**: Drag `BoardVisualsController`
   - **Pattern Manager**: Drag `PatternManager`

### Step 6.6: Wire InputManager

**Select InputManager GameObject**:

1. **System References**:
   - **Pattern Manager**: Drag `PatternManager`
   - **Board Visuals Controller**: Drag `BoardVisualsController`

### Step 6.7: Wire ScoringSystem

**Select ScoringSystem GameObject**:

1. **Configuration**:
   - **Scoring Config**: Drag `ScoringConfig_Default` (if created)
   - **Streak Config**: Drag `StreakConfig_Default` (if created)

2. **System References**:
   - **Run Controller**: Leave empty (set at runtime)

### Step 6.8: Verify ProgressionManager

**Select ProgressionManager GameObject**:

1. **Verify**:
   - **All Themes**: Should have 5 WorldData assets in order
   - **Save System**: Leave empty (optional, auto-finds)

### Step 6.9: Verify GuidedLevelMode

**Select GuidedLevelMode GameObject**:

1. **Verify**:
   - **Level Configs**: Should have all LevelConfig assets
   - **Levels Per World**: Should be set (e.g., `5`)
   - **World Data Assets**: Should have all WorldData assets in order

### Step 6.10: Verify EndlessArcadeMode

**Select EndlessArcadeMode GameObject**:

1. **Verify**:
   - **Easy Profile**: `DifficultyProfile_Easy`
   - **Normal Profile**: `DifficultyProfile_Normal`
   - **Hard Profile**: `DifficultyProfile_Hard`

**✅ Phase 6 Complete**: All systems wired. Proceed to Phase 7.

---

## Phase 7: Testing & Validation

**Goal**: Verify everything works end-to-end.

**Time Estimate**: 30-60 minutes

### Step 7.1: Pre-Test Checklist

Before testing, verify:
- [ ] All scripts compiled (no errors in Console)
- [ ] All GameObjects exist in scene
- [ ] All references assigned (no null references)
- [ ] All panels have correct initial states:
  - [ ] ModeSelectionPanel: **ACTIVE**
  - [ ] EndlessArcadePanel: **DISABLED**
  - [ ] LevelProgressionPanel: **DISABLED**
  - [ ] ThemeSelectionPanel: **DISABLED**
  - [ ] HUDCanvas: **DISABLED**
  - [ ] GameOverCanvas: **DISABLED**

### Step 7.2: Test Main Menu Flow

**Test 1: Mode Selection**
1. **Press Play**
2. **Expected**: ModeSelectionPanel visible with two buttons
3. **Click** "Endless Arcade"
4. **Expected**: EndlessArcadePanel shows, ModeSelectionPanel hides
5. **Click** "Back"
6. **Expected**: Returns to ModeSelectionPanel

**Test 2: Endless Arcade Flow**
1. **Select** "Endless Arcade"
2. **Expected**: Difficulty buttons visible (Easy, Normal, Hard)
3. **Click** Easy button
4. **Expected**: Start button becomes enabled
5. **Expected**: Theme display shows highest unlocked theme (World 1)
6. **Click** Start button
7. **Expected**: 
   - Menu panels hide
   - HUD shows
   - Board spawns
   - Game starts

**Test 3: Level Progression Flow**
1. **Select** "Level Progression"
2. **Expected**: LevelProgressionPanel shows
3. **Expected**: Level buttons auto-populated (one per LevelConfig)
4. **Click** first level button
5. **Expected**: 
   - Menu panels hide
   - HUD shows
   - Board spawns
   - Game starts with that level

**Test 4: Theme Selection**
1. **Click** "Themes" button (if exists on main menu)
2. **Expected**: ThemeSelectionPanel shows
3. **Expected**: Only World 1 theme is unlocked (others show lock overlay)
4. **Click** World 1 theme
5. **Expected**: Theme applies (if in Endless Arcade mode)

### Step 7.3: Test Gameplay

**Test 5: Gameplay Basics**
1. **Start** a game (Endless Arcade or Level Progression)
2. **Expected**: 
   - Board spawns correctly
   - Pattern plays
   - Input works (tiles respond to clicks)
   - HUD updates (depth, streak, score)
   - Patterns get longer over time

**Test 6: Scoring**
1. **Play** a few rounds
2. **Expected**: 
   - Score increases
   - Streak increases with correct inputs
   - Depth increases each round
   - HUD updates in real-time

**Test 7: Game Over**
1. **Fail** a pattern (click wrong tile)
2. **Expected**: 
   - Game Over screen shows
   - Final stats displayed (score, depth, streak)
   - Play Again and Main Menu buttons visible

**Test 8: Play Again**
1. **Click** "Play Again" button
2. **Expected**: 
   - Game Over screen hides
   - New game starts with same difficulty/mode
   - Board resets
   - HUD resets

**Test 9: Main Menu from Game Over**
1. **Click** "Main Menu" button
2. **Expected**: 
   - Game Over screen hides
   - Main menu shows (ModeSelectionPanel)
   - HUD hides

### Step 7.4: Test Progression System

**Test 10: World Completion**
1. **Complete** all levels in World 1 (Level Progression mode)
2. **Expected**: 
   - World 2 theme unlocks
   - World 2 theme available in Endless Arcade mode
   - World 2 theme shows as highest unlocked

**Test 11: Theme Persistence**
1. **Select** a theme in Endless Arcade mode
2. **Start** a game
3. **Expected**: Theme applies (colors, music)

### Step 7.5: Common Issues & Fixes

**Issue**: Menu panels don't show/hide
- **Fix**: Check panel GameObjects are assigned in controller components
- **Fix**: Verify button OnClick events are wired correctly

**Issue**: Difficulty buttons don't enable Start button
- **Fix**: Verify DifficultyButtonController has EndlessArcadeMenuController reference
- **Fix**: Check DifficultyButtonController calls `OnDifficultySelected()` method

**Issue**: Board doesn't spawn
- **Fix**: Verify GameModeController has BoardSpawner reference
- **Fix**: Check BoardSpawner has Tile Prefab assigned

**Issue**: HUD doesn't update
- **Fix**: Verify HUDController has text field references
- **Fix**: Check HUDCanvas is enabled when game starts
- **Fix**: Verify EventBus events are firing (check Console logs)

**Issue**: Game Over screen doesn't show
- **Fix**: Verify GameOverController has Canvas reference
- **Fix**: Check GameOverCanvas is enabled when run fails/completes
- **Fix**: Verify EventBus.OnRunFailed/OnRunCompleted events are firing

**Issue**: Themes don't unlock
- **Fix**: Verify ProgressionManager has all WorldData assets
- **Fix**: Check GuidedLevelMode has Levels Per World configured
- **Fix**: Verify GuidedLevelMode has World Data Assets assigned
- **Fix**: Check that levels are being completed (CheckWorldCompletion is called)

**✅ Phase 7 Complete**: Game is fully functional and testable!

---

## 🎉 Completion Checklist

- [ ] Phase 1: All ScriptableObject assets created
- [ ] Phase 2: All core gameplay systems created
- [ ] Phase 3: Main menu UI complete
- [ ] Phase 4: HUD setup complete
- [ ] Phase 5: Game Over screen complete
- [ ] Phase 6: All system references wired
- [ ] Phase 7: All tests passing

---

## 📚 Related Documentation

- **`MAIN_MENU_GAMEOBJECT_BUILD_PLAN.md`** - Detailed main menu setup
- **`UNITY_SCENE_WIRING_GUIDE.md`** - Detailed gameplay systems wiring
- **`PHASE_2_ASSET_SETUP_GUIDE.md`** - Detailed asset creation guide
- **`SCRIPTABLEOBJECT_ASSETS_REFERENCE.md`** - Asset reference guide

---

## 🚀 Next Steps

Once all phases are complete:
1. **Polish**: Add visual effects, animations, sound effects
2. **Balance**: Tune difficulty profiles and level configs
3. **Content**: Add more levels, themes, power-ups
4. **Optimization**: Profile and optimize performance
5. **Build**: Create builds for target platforms

---

**This master plan provides a complete, sequential guide to building a fully functional, testable game. Follow each phase in order, and you'll have a working game!**

