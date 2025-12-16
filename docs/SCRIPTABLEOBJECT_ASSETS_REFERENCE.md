# ScriptableObject Assets Reference Guide
## Exact Names and What Goes Where

---

## 📁 Folder: `Assets/ScriptableObjects/DifficultyProfiles/`

### Assets to Create (3 total):

1. **`DifficultyProfile_Easy`**
   - Menu: Create → Neon Recall → Config → Difficulty Profile
   - Settings:
     ```
     Grid Size: 5
     Initial Pattern Length: 3
     Pattern Length Increment: 1
     Playback Speed Base: 1.2
     Recall Trace Enabled By Default: ✓ CHECKED
     Recall Trace Min Pattern Length: 3
     HUD Intensity: 1.0
     Mistake Tolerance: 1
     Score Multiplier: 0.8
     ```

2. **`DifficultyProfile_Normal`**
   - Menu: Create → Neon Recall → Config → Difficulty Profile
   - Settings:
     ```
     Grid Size: 7
     Initial Pattern Length: 3
     Pattern Length Increment: 1
     Playback Speed Base: 1.0
     Recall Trace Enabled By Default: ✓ CHECKED
     Recall Trace Min Pattern Length: 6
     HUD Intensity: 1.0
     Mistake Tolerance: 0
     Score Multiplier: 1.0
     ```

3. **`DifficultyProfile_Hard`**
   - Menu: Create → Neon Recall → Config → Difficulty Profile
   - Settings:
     ```
     Grid Size: 9
     Initial Pattern Length: 3
     Pattern Length Increment: 1
     Playback Speed Base: 0.8
     Recall Trace Enabled By Default: ✗ UNCHECKED
     Recall Trace Min Pattern Length: 999
     HUD Intensity: 0.8
     Mistake Tolerance: 0
     Score Multiplier: 1.5
     ```

**Where Used**: 
- Drag into `EndlessArcadeMode` → Easy/Normal/Hard Profile fields
- Drag into `GameModeController` → Difficulty Profiles array

---

## 📁 Folder: `Assets/ScriptableObjects/LevelConfigs/`

### Assets to Create (Minimum 3, can add more):

1. **`LevelConfig_01_Tutorial`**
   - Menu: Create → Neon Recall → Config → Level Config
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
     Force Recall Trace: ✓ CHECKED
     Show Hints: ✗ UNCHECKED (optional)
     Use Timer: ✗ UNCHECKED
     Timer Duration: 60 (ignored if Use Timer is false)
     Timer Causes Failure: ✗ UNCHECKED (must be false)
     Base Score Reward: 100
     Unlocks Next Level: ✓ CHECKED
     ```

2. **`LevelConfig_02_Streak`**
   - Menu: Create → Neon Recall → Config → Level Config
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
     Force Recall Trace: ✗ UNCHECKED
     Show Hints: ✗ UNCHECKED
     Use Timer: ✗ UNCHECKED
     Timer Duration: 60
     Timer Causes Failure: ✗ UNCHECKED
     Base Score Reward: 150
     Unlocks Next Level: ✓ CHECKED
     ```

3. **`LevelConfig_03_Depth`**
   - Menu: Create → Neon Recall → Config → Level Config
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
     Force Recall Trace: ✗ UNCHECKED
     Show Hints: ✗ UNCHECKED
     Use Timer: ✗ UNCHECKED
     Timer Duration: 60
     Timer Causes Failure: ✗ UNCHECKED
     Base Score Reward: 200
     Unlocks Next Level: ✓ CHECKED
     ```

**Optional Additional Levels** (if you want more):
- `LevelConfig_04_Timer` (Survive Time goal)
- `LevelConfig_05_Expert` (Harder challenge)
- etc.

**Where Used**: 
- Drag into `GuidedLevelMode` → Level Configs array
- Drag into `GameModeController` → Level Configs array

---

## 📁 Folder: `Assets/ScriptableObjects/ScoringConfigs/`

### Assets to Create (1 recommended):

1. **`ScoringConfig_Default`**
   - Menu: Create → Neon Recall → Config → Scoring Config
   - Settings:
     ```
     Base Score Per Pattern: 100
     Depth Score Multiplier: 10
     
     Streak Tiers (Array, Size: 4):
       Element 0: 5
       Element 1: 10
       Element 2: 20
       Element 3: 50
     
     Streak Multipliers (Array, Size: 4):
       Element 0: 1.2
       Element 1: 1.5
       Element 2: 2.0
       Element 3: 3.0
     
     Max Streak Multiplier: 3.0
     
     Difficulty Multiplier Easy: 0.8
     Difficulty Multiplier Normal: 1.0
     Difficulty Multiplier Hard: 1.5
     ```

**Where Used**: 
- Drag into `ScoringSystem` → Scoring Config field
- Optional: Can leave null, system will use defaults

---

## 📁 Folder: `Assets/ScriptableObjects/StreakConfigs/`

### Assets to Create (1 recommended):

1. **`StreakConfig_Default`**
   - Menu: Create → Neon Recall → Config → Streak Config
   - Settings:
     ```
     Tier Thresholds (Array, Size: 5):
       Element 0: 5
       Element 1: 10
       Element 2: 20
       Element 3: 50
       Element 4: 100
     
     Tier Multipliers (Array, Size: 5):
       Element 0: 1.1
       Element 1: 1.3
       Element 2: 1.6
       Element 3: 2.0
       Element 4: 2.5
     
     Max Streak Cap: 100
     ```

**Where Used**: 
- Drag into `ScoringSystem` → Streak Config field
- Optional: Can leave null, system will use defaults

---

## 📋 Quick Summary Table

| Folder | Asset Name | Menu Path | Required? |
|--------|-----------|-----------|-----------|
| **DifficultyProfiles/** | `DifficultyProfile_Easy` | Neon Recall → Config → Difficulty Profile | ✅ Yes |
| **DifficultyProfiles/** | `DifficultyProfile_Normal` | Neon Recall → Config → Difficulty Profile | ✅ Yes |
| **DifficultyProfiles/** | `DifficultyProfile_Hard` | Neon Recall → Config → Difficulty Profile | ✅ Yes |
| **LevelConfigs/** | `LevelConfig_01_Tutorial` | Neon Recall → Config → Level Config | ✅ Yes (for Guided mode) |
| **LevelConfigs/** | `LevelConfig_02_Streak` | Neon Recall → Config → Level Config | ✅ Yes (for Guided mode) |
| **LevelConfigs/** | `LevelConfig_03_Depth` | Neon Recall → Config → Level Config | ✅ Yes (for Guided mode) |
| **ScoringConfigs/** | `ScoringConfig_Default` | Neon Recall → Config → Scoring Config | ⚠️ Optional (recommended) |
| **StreakConfigs/** | `StreakConfig_Default` | Neon Recall → Config → Streak Config | ⚠️ Optional (recommended) |

---

## 🎯 Step-by-Step Creation Process

### For Each Asset:

1. **Navigate to the correct folder** in Project window
2. **Right-click** in the folder
3. **Select**: Create → Neon Recall → Config → [Asset Type]
4. **Rename** the asset to the exact name listed above
5. **Configure** all the settings listed
6. **Save** (Ctrl+S / Cmd+S)

### Array Fields (Streak Tiers, etc.):

When setting up arrays:
1. Find the array field (e.g., "Streak Tiers")
2. Click the **arrow** to expand it
3. Set **Size** to the number shown (e.g., 4)
4. Fill each **Element** with the value listed

---

## ✅ Verification Checklist

After creating all assets:

- [ ] `DifficultyProfile_Easy` exists in DifficultyProfiles folder
- [ ] `DifficultyProfile_Normal` exists in DifficultyProfiles folder
- [ ] `DifficultyProfile_Hard` exists in DifficultyProfiles folder
- [ ] `LevelConfig_01_Tutorial` exists in LevelConfigs folder
- [ ] `LevelConfig_02_Streak` exists in LevelConfigs folder
- [ ] `LevelConfig_03_Depth` exists in LevelConfigs folder
- [ ] `ScoringConfig_Default` exists in ScoringConfigs folder (optional)
- [ ] `StreakConfig_Default` exists in StreakConfigs folder (optional)

---

## 🚨 Common Mistakes

1. **Wrong folder**: Make sure assets are in the correct subfolder
2. **Wrong name**: Use exact names listed (case-sensitive)
3. **Arrays not sized**: Remember to set array Size before filling elements
4. **Menu not appearing**: Wait for Unity to finish compiling, then refresh

---

That's it! Once all assets are created, drag them into the appropriate Inspector fields as described in the wiring guide.

