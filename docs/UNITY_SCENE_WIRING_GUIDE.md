# Unity Scene & GameObject Wiring Guide
## Neon Recall - Full System Development Plan V2

**Purpose**: Connect all implemented systems in Unity Editor so the new architecture works.

**Prerequisites**: All scripts compiled successfully, no errors.

---

## 1. Required GameObjects (Exact List)

### NEW GameObjects to Create

| GameObject Name | Script(s) | Parent | Notes |
|----------------|-----------|--------|-------|
| **GameModeController** | `GameModeController` | Systems (or root) | **NEW** - Main entry point |
| **RunController** | `RunController` | Systems (or root) | **NEW** - Created at runtime, but needs prefab reference |
| **HUDController** | `HUDController` | UI/HUD Canvas | **NEW** - Observational HUD |
| **PowerUpManager** | `PowerUpManager` | Systems (or root) | **NEW** - Manages power-ups |

### EXISTING GameObjects to Update

| GameObject Name | Script(s) | Changes Required |
|----------------|-----------|------------------|
| **BoardSpawner** | `BoardSpawner` | Wire new references, ensure `_useFixedContainer = false` |
| **PatternManager** | `PatternManager` | Wire `RunController`, `ScoringSystem`, `PowerUpManager` |
| **SequencePlayer** | `SequencePlayer` | No changes (already compatible) |
| **InputManager** | `InputManager` | No changes (already compatible) |
| **BoardVisualsController** | `BoardVisualsController` | No changes (already compatible) |
| **AudioManager** | `AudioManager` | No changes (already compatible) |
| **ScoringSystem** | `ScoringSystem` | Wire `RunController`, assign configs |
| **ComboSystem** | `ComboSystem` | No changes (legacy, still works) |

### GameObjects to DISABLE or REMOVE

| GameObject Name | Action | Reason |
|----------------|--------|--------|
| **GameStarter** | **DISABLE** | Old entry point - replaced by GameModeController |
| **StartButton** | **KEEP** (but change handler) | Change button to call `GameModeController.StartEndlessArcadeRun()` instead |

---

## 2. Scene Hierarchy Layout (Recommended)

```
Gameplay (Scene Root)
├─ Systems
│  ├─ GameModeController ⭐ NEW
│  ├─ RunController (prefab reference) ⭐ NEW
│  ├─ PowerUpManager ⭐ NEW
│  ├─ ScoringSystem
│  ├─ ComboSystem (legacy, optional)
│  └─ EventBus (static, no GameObject needed)
│
├─ Board
│  ├─ BoardSpawner
│  ├─ BoardVisualsController
│  └─ Tiles (runtime spawned, parented to BoardSpawner)
│
├─ Gameplay Systems
│  ├─ PatternManager
│  ├─ SequencePlayer
│  ├─ InputManager
│  └─ BeatSynchronizer (if used)
│
├─ UI
│  ├─ Canvas (HUD)
│  │  ├─ HUDController ⭐ NEW
│  │  ├─ DepthText (Text/TextMeshPro)
│  │  ├─ StreakText (Text/TextMeshPro)
│  │  ├─ ScoreText (Text/TextMeshPro)
│  │  └─ PowerUpIconsContainer (empty GameObject)
│  │
│  └─ Canvas (Menus)
│     ├─ StartButton
│     └─ ... (other menu UI)
│
├─ Audio
│  └─ AudioManager
│
├─ Main Camera
│  └─ CameraAutoScaler (if used)
│
└─ EventSystem (Unity UI)
```

**Key Points**:
- `Systems` folder keeps core controllers organized
- `Board` folder contains board-related objects
- `UI` separated into HUD and Menus
- `RunController` is created at runtime, but GameModeController needs a prefab reference

---

## 3. Inspector Wiring Checklist

### GameModeController ⭐ CRITICAL

**Required Serialized Fields**:

```
[System References]
├─ BoardSpawner → drag BoardSpawner GameObject
├─ PatternManager → drag PatternManager GameObject
├─ BoardVisualsController → drag BoardVisualsController GameObject
├─ RunController Prefab → create empty GameObject, add RunController script, save as prefab, drag here
├─ GuidedLevelMode → create GameObject "GuidedLevelMode", add script, drag here
├─ EndlessArcadeMode → create GameObject "EndlessArcadeMode", add script, drag here
├─ HUDController → drag HUDController GameObject
└─ ScoringSystem → drag ScoringSystem GameObject

[Default Configs]
├─ Difficulty Profiles (array, size 3)
│  ├─ Element 0 → drag Easy DifficultyProfile asset
│  ├─ Element 1 → drag Normal DifficultyProfile asset
│  └─ Element 2 → drag Hard DifficultyProfile asset
└─ Level Configs (array, size N)
   └─ Drag all LevelConfig assets for Guided mode
```

**What Breaks If Not Wired**:
- ❌ Cannot start runs
- ❌ Board won't spawn
- ❌ No difficulty selection

---

### RunController (Prefab)

**Required Serialized Fields**:
- None (all set at runtime)

**Note**: This is a prefab template. GameModeController instantiates it at runtime.

---

### PatternManager

**Required Serialized Fields**:

```
[System References]
├─ SequencePlayer → drag SequencePlayer GameObject
├─ InputManager → drag InputManager GameObject
├─ BoardVisualsController → drag BoardVisualsController GameObject
├─ RunController → leave empty (set at runtime by GameModeController)
├─ ScoringSystem → drag ScoringSystem GameObject
└─ PowerUpManager → drag PowerUpManager GameObject

[Pattern Configuration]
├─ Initial Pattern Length → 3 (default, overridden by profile)
└─ Pattern Length Increment → 1 (default, overridden by profile)
```

**What Breaks If Not Wired**:
- ❌ Patterns won't generate
- ❌ No input validation
- ❌ No scoring integration

---

### ScoringSystem

**Required Serialized Fields**:

```
[Configuration]
├─ Scoring Config → drag ScoringConfig asset (or leave null for defaults)
└─ Streak Config → drag StreakConfig asset (or leave null for defaults)

[System References]
└─ RunController → leave empty (set at runtime)
```

**What Breaks If Not Wired**:
- ❌ Score won't calculate
- ❌ Streak multipliers won't work

---

### BoardSpawner

**Required Serialized Fields**:

```
[Prefab]
├─ Tile Prefab → drag Tile prefab (or Addressable reference)

[Configuration]
├─ Grid Size → 9 (default, overridden at runtime)
├─ Spacing → 1.2 (keep original value)

[Board Container Settings]
├─ Use Fixed Container → **UNCHECKED** (use original centering)
├─ Fixed Board Width → 10 (ignored if unchecked)
├─ Fixed Board Height → 10 (ignored if unchecked)
└─ Padding → 0.5 (ignored if unchecked)

[System References]
├─ PatternManager → drag PatternManager GameObject
└─ BoardVisualsController → drag BoardVisualsController GameObject
```

**What Breaks If Not Wired**:
- ❌ Board won't spawn
- ❌ Tiles won't register with PatternManager

---

### HUDController ⭐ NEW

**Required Serialized Fields**:

```
[HUD Elements]
├─ Depth Text → drag Text/TextMeshPro component showing depth
├─ Streak Text → drag Text/TextMeshPro component showing streak
├─ Score Text → drag Text/TextMeshPro component showing score
└─ Power Up Icons Container → drag empty GameObject for power-up icons

[Visual Feedback]
├─ HUD Canvas Group → drag CanvasGroup component (auto-created if missing)
├─ Milestone Pulse Duration → 0.3 (default)
└─ Milestone Pulse Scale → 1.2 (default)
```

**What Breaks If Not Wired**:
- ❌ HUD won't display
- ❌ No depth/streak/score updates

**Setup Steps**:
1. Create CanvasGroup component on HUDController GameObject (or parent Canvas)
2. Assign Text components for depth, streak, score
3. Create empty GameObject for power-up icons container

---

### PowerUpManager

**Required Serialized Fields**:
- None (manages power-ups at runtime)

**What Breaks If Not Wired**:
- ❌ Power-ups won't activate
- ❌ SecondChancePowerUp won't work

---

### GuidedLevelMode

**Required Serialized Fields**:

```
[Level Configuration]
└─ Level Configs (array) → drag all LevelConfig assets
```

**What Breaks If Not Wired**:
- ❌ Guided mode won't work
- ❌ No level progression

---

### EndlessArcadeMode

**Required Serialized Fields**:

```
[Difficulty Profiles]
├─ Easy Profile → drag Easy DifficultyProfile asset
├─ Normal Profile → drag Normal DifficultyProfile asset
└─ Hard Profile → drag Hard DifficultyProfile asset
```

**What Breaks If Not Wired**:
- ❌ Endless mode won't work
- ❌ No difficulty selection

---

## 4. ScriptableObject Asset Creation

### Folder Structure

Create these folders in `Assets/`:
```
Assets/
└─ ScriptableObjects/
   ├─ DifficultyProfiles/
   ├─ LevelConfigs/
   ├─ ScoringConfigs/
   ├─ StreakConfigs/
   └─ PathTimingConfigs/
```

### Required Assets

#### DifficultyProfiles (Create 3)

**Easy DifficultyProfile**:
- Right-click → Create → Neon Recall → Config → Difficulty Profile
- Name: `DifficultyProfile_Easy`
- Settings:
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
- Name: `DifficultyProfile_Normal`
- Settings:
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
- Name: `DifficultyProfile_Hard`
- Settings:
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

#### LevelConfigs (Create at least 3 for Guided Mode)

**Level 1**:
- Right-click → Create → Neon Recall → Config → Level Config
- Name: `LevelConfig_01_Tutorial`
- Settings:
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
- Name: `LevelConfig_02_Streak`
- Settings:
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
- Name: `LevelConfig_03_Depth`
- Settings:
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

#### ScoringConfig (Optional, but Recommended)

- Right-click → Create → Neon Recall → Config → Scoring Config
- Name: `ScoringConfig_Default`
- Settings:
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

#### StreakConfig (Optional, but Recommended)

- Right-click → Create → Neon Recall → Config → Streak Config
- Name: `StreakConfig_Default`
- Settings:
  ```
  Tier Thresholds: [5, 10, 20, 50, 100]
  Tier Multipliers: [1.1, 1.3, 1.6, 2.0, 2.5]
  Max Streak Cap: 100
  ```

#### PathTimingConfig (Already Exists)

- Should already exist from previous implementation
- If missing, create via `BoardVisualsController` Inspector (it's serialized there)

---

## 5. Legacy Cleanup Checklist ⚠️ CRITICAL

### Step 1: Disable Old Entry Points

**GameStarter GameObject**:
- ✅ Find `GameStarter` in Hierarchy
- ✅ **DISABLE** the GameObject (uncheck checkbox)
- ✅ **OR** remove the component (keep GameObject if needed)

**Why**: GameStarter calls `boardSpawner.SpawnBoard()` directly, bypassing GameModeController.

---

### Step 2: Update Start Button

**StartButton**:
- ✅ Find `StartButton` in Hierarchy (under Canvas)
- ✅ Open Button component
- ✅ **REMOVE** `GameStarter.StartGame()` from OnClick()
- ✅ **ADD** `GameModeController.StartEndlessArcadeRun(DifficultyProfile)` 
- ✅ **OR** create a simple UI script that calls:
  ```csharp
  GameModeController controller = FindObjectOfType<GameModeController>();
  DifficultyProfile normalProfile = // load from Resources or assign in Inspector
  controller.StartEndlessArcadeRun(normalProfile);
  ```

**Why**: New entry point is GameModeController, not GameStarter.

---

### Step 3: Remove Auto-Start Logic

**PatternManager**:
- ✅ Check `PatternManager` script
- ✅ Ensure `StartNewRound()` is **NOT** called in `Start()` or `Awake()`
- ✅ Should only be called by GameModeController or after board spawns

**BoardSpawner**:
- ✅ Check `BoardSpawner` script
- ✅ Ensure `SpawnBoard()` is **NOT** called in `Start()` or `Awake()`
- ✅ Should only be called by GameModeController

**Why**: Systems should wait for GameModeController to initialize them.

---

### Step 4: Check for Hardcoded Values

**BoardSpawner**:
- ✅ Ensure `_gridSize` is not hardcoded to 9
- ✅ Should be set at runtime via `SpawnBoard(gridSize)` parameter

**PatternManager**:
- ✅ Ensure `_initialPatternLength` can be overridden
- ✅ Should read from DifficultyProfile or LevelConfig

**Why**: New system is data-driven, not hardcoded.

---

## 6. Step-by-Step Setup Instructions

### Phase 1: Create Core GameObjects (15 minutes)

1. **Create Systems Folder**:
   - Right-click Hierarchy → Create Empty → Name: "Systems"

2. **Create GameModeController**:
   - Right-click Systems → Create Empty → Name: "GameModeController"
   - Add Component → `GameModeController`

3. **Create RunController Prefab**:
   - Right-click Hierarchy → Create Empty → Name: "RunController"
   - Add Component → `RunController`
   - Drag to `Assets/Prefabs/` folder to create prefab
   - Delete from Hierarchy (we'll use prefab reference)

4. **Create PowerUpManager**:
   - Right-click Systems → Create Empty → Name: "PowerUpManager"
   - Add Component → `PowerUpManager`

5. **Create GuidedLevelMode**:
   - Right-click Systems → Create Empty → Name: "GuidedLevelMode"
   - Add Component → `GuidedLevelMode`

6. **Create EndlessArcadeMode**:
   - Right-click Systems → Create Empty → Name: "EndlessArcadeMode"
   - Add Component → `EndlessArcadeMode`

---

### Phase 2: Create ScriptableObject Assets (10 minutes)

1. **Create Folder Structure**:
   - `Assets/ScriptableObjects/DifficultyProfiles/`
   - `Assets/ScriptableObjects/LevelConfigs/`
   - `Assets/ScriptableObjects/ScoringConfigs/`
   - `Assets/ScriptableObjects/StreakConfigs/`

2. **Create DifficultyProfiles**:
   - Create Easy, Normal, Hard (see Section 4)

3. **Create LevelConfigs**:
   - Create at least 3 levels (see Section 4)

4. **Create ScoringConfig and StreakConfig**:
   - Create default configs (see Section 4)

---

### Phase 3: Wire GameModeController (10 minutes)

1. **Select GameModeController** in Hierarchy

2. **Wire System References**:
   - BoardSpawner → drag BoardSpawner
   - PatternManager → drag PatternManager
   - BoardVisualsController → drag BoardVisualsController
   - RunController Prefab → drag RunController prefab
   - GuidedLevelMode → drag GuidedLevelMode GameObject
   - EndlessArcadeMode → drag EndlessArcadeMode GameObject
   - HUDController → drag HUDController (create if needed)
   - ScoringSystem → drag ScoringSystem

3. **Wire Config Arrays**:
   - Difficulty Profiles (Size: 3)
     - Element 0 → drag `DifficultyProfile_Easy`
     - Element 1 → drag `DifficultyProfile_Normal`
     - Element 2 → drag `DifficultyProfile_Hard`
   - Level Configs (Size: N)
     - Drag all LevelConfig assets

---

### Phase 4: Wire PatternManager (5 minutes)

1. **Select PatternManager** in Hierarchy

2. **Wire New References**:
   - RunController → leave empty (set at runtime)
   - ScoringSystem → drag ScoringSystem
   - PowerUpManager → drag PowerUpManager

3. **Keep Existing References**:
   - SequencePlayer → already wired
   - InputManager → already wired
   - BoardVisualsController → already wired

---

### Phase 5: Wire ScoringSystem (3 minutes)

1. **Select ScoringSystem** in Hierarchy

2. **Wire Configs**:
   - Scoring Config → drag `ScoringConfig_Default`
   - Streak Config → drag `StreakConfig_Default`

3. **Wire RunController**:
   - RunController → leave empty (set at runtime)

---

### Phase 6: Wire GuidedLevelMode and EndlessArcadeMode (5 minutes)

**GuidedLevelMode**:
- Level Configs → drag all LevelConfig assets

**EndlessArcadeMode**:
- Easy Profile → drag `DifficultyProfile_Easy`
- Normal Profile → drag `DifficultyProfile_Normal`
- Hard Profile → drag `DifficultyProfile_Hard`

---

### Phase 7: Create HUDController (10 minutes)

1. **Create HUD Canvas** (if not exists):
   - Right-click Hierarchy → UI → Canvas
   - Name: "HUD Canvas"
   - Add Component → CanvasGroup

2. **Create HUDController GameObject**:
   - Right-click HUD Canvas → Create Empty → Name: "HUDController"
   - Add Component → `HUDController`

3. **Create UI Text Elements**:
   - Right-click HUD Canvas → UI → Text (or TextMeshPro)
   - Name: "DepthText"
   - Repeat for "StreakText" and "ScoreText"

4. **Create Power-Up Icons Container**:
   - Right-click HUD Canvas → Create Empty → Name: "PowerUpIconsContainer"

5. **Wire HUDController**:
   - Depth Text → drag DepthText
   - Streak Text → drag StreakText
   - Score Text → drag ScoreText
   - Power Up Icons Container → drag PowerUpIconsContainer
   - HUD Canvas Group → drag CanvasGroup component

---

### Phase 8: Disable Legacy Systems (5 minutes)

1. **Disable GameStarter**:
   - Find GameStarter in Hierarchy
   - Uncheck GameObject checkbox (or remove component)

2. **Update StartButton**:
   - Find StartButton
   - Remove `GameStarter.StartGame()` from OnClick()
   - Add new handler (see Section 5, Step 2)

3. **Verify No Auto-Start**:
   - Check PatternManager → no `StartNewRound()` in Start()
   - Check BoardSpawner → no `SpawnBoard()` in Start()

---

### Phase 9: BoardSpawner Settings (2 minutes)

1. **Select BoardSpawner** in Hierarchy

2. **Verify Settings**:
   - Use Fixed Container → **UNCHECKED**
   - Grid Size → 9 (default, will be overridden)
   - Spacing → 1.2 (keep original)

---

## 7. "Smoke Test" Validation Steps

### Test 1: Grid Size Changes ✅

**Steps**:
1. Select `DifficultyProfile_Normal` asset
2. Change `Grid Size` from 7 to 5
3. Press Play
4. Call `GameModeController.StartEndlessArcadeRun(normalProfile)`

**Expected**: Board spawns as 5×5 grid

**If Fails**: Check GameModeController → BoardSpawner reference

---

### Test 2: Recall Trace Disabled ✅

**Steps**:
1. Select `DifficultyProfile_Hard` asset
2. Verify `Recall Trace Enabled By Default` is **false**
3. Press Play
4. Start Hard mode run
5. Watch pattern playback

**Expected**: No neon connection lines appear (even at depth 5+)

**If Fails**: Check BoardVisualsController → PathTimingConfig settings

---

### Test 3: HUD Updates ✅

**Steps**:
1. Press Play
2. Start a run
3. Complete a pattern

**Expected**: 
- Depth text updates
- Streak text updates
- Score text updates

**If Fails**: 
- Check HUDController → Text references
- Check EventBus events are firing (check Console logs)

---

### Test 4: Easy Mode Has Recall Trace ✅

**Steps**:
1. Select `DifficultyProfile_Easy` asset
2. Verify `Recall Trace Enabled By Default` is **true**
3. Verify `Recall Trace Min Pattern Length` is 3
4. Press Play
5. Start Easy mode run
6. Complete patterns until depth 3

**Expected**: Neon connection lines appear at depth 3+

**If Fails**: Check BoardVisualsController → SetPathVisualizerEnabled() call

---

### Test 5: Scoring Works ✅

**Steps**:
1. Press Play
2. Start a run
3. Complete multiple patterns
4. Watch score increase

**Expected**: 
- Score increases with each pattern
- Higher depth = more score
- Streak increases score multiplier

**If Fails**: 
- Check ScoringSystem → RunController reference
- Check ScoringSystem → ScoringConfig assignment
- Check Console for scoring logs

---

## 8. Common Issues & Solutions

### Issue: "Board still spawns 9×9"

**Cause**: BoardSpawner not receiving gridSize parameter

**Solution**:
- Check GameModeController → BoardSpawner reference
- Verify `SpawnBoard(gridSize)` is called with profile.gridSize
- Check BoardSpawner → `_useFixedContainer` is unchecked

---

### Issue: "HUD doesn't update"

**Cause**: HUDController not initialized or Text references missing

**Solution**:
- Check HUDController → Text references assigned
- Check HUDController → CanvasGroup exists
- Verify RunController exists (HUDController needs it)
- Check Console for HUDController initialization logs

---

### Issue: "Recall Trace always shows"

**Cause**: BoardVisualsController not respecting profile settings

**Solution**:
- Check GameModeController → InitializeSystems() calls SetPathVisualizerEnabled()
- Verify DifficultyProfile → recallTraceEnabledByDefault is correct
- Check PathTimingConfig → minPatternLengthForPath matches profile

---

### Issue: "Game doesn't start"

**Cause**: Old entry points still active or GameModeController not called

**Solution**:
- Verify GameStarter is disabled
- Check StartButton calls GameModeController method
- Verify GameModeController has all required references
- Check Console for initialization errors

---

### Issue: "Score is always 0"

**Cause**: ScoringSystem not receiving events or RunController missing

**Solution**:
- Check ScoringSystem → RunController reference (set at runtime)
- Verify PatternManager calls `ScoringSystem.OnSequenceCompleted()`
- Check ScoringSystem → ScoringConfig assigned
- Verify RunController exists when scoring

---

## 9. Final Checklist Before Testing

- [ ] GameModeController created and wired
- [ ] RunController prefab created
- [ ] All DifficultyProfiles created (Easy, Normal, Hard)
- [ ] All LevelConfigs created (at least 3)
- [ ] ScoringConfig and StreakConfig created
- [ ] HUDController created with Text references
- [ ] GameStarter disabled
- [ ] StartButton updated to call GameModeController
- [ ] BoardSpawner → Use Fixed Container = unchecked
- [ ] PatternManager → RunController left empty (runtime)
- [ ] ScoringSystem → RunController left empty (runtime)
- [ ] All system references wired in GameModeController
- [ ] PowerUpManager created
- [ ] GuidedLevelMode and EndlessArcadeMode created and wired

---

## 10. Quick Start Script (Optional)

If you want a quick test entry point, create this script:

```csharp
// QuickTestStarter.cs
using NeonRecall.Game.Config;
using NeonRecall.Game.Modes;
using UnityEngine;

public class QuickTestStarter : MonoBehaviour
{
    [SerializeField] private GameModeController gameModeController;
    [SerializeField] private DifficultyProfile testProfile;

    private void Start()
    {
        if (gameModeController != null && testProfile != null)
        {
            gameModeController.StartEndlessArcadeRun(testProfile);
        }
    }
}
```

Attach to a GameObject, wire references, and it will auto-start a run on Play.

---

## Success Criteria

After completing this guide, you should be able to:

✅ Change DifficultyProfile.gridSize → board size changes instantly  
✅ Disable Recall Trace in profile → no path visuals appear  
✅ Switch difficulties → board scales correctly  
✅ HUD updates via events (no polling)  
✅ Score calculates with tiered streaks  
✅ Old hardcoded behavior is gone  

**You're done when**: Changing a ScriptableObject value immediately affects gameplay without code changes.

---

**Next Steps After Wiring**:
1. Test all smoke tests
2. Create more LevelConfigs for Guided mode
3. Tune ScoringConfig values
4. Adjust DifficultyProfile curves
5. Polish HUD layout

Good luck! 🚀

