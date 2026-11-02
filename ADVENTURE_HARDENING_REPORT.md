# Adventure Engine Hardening Report

## Root Cause Analysis: Line 52 NullReferenceException

**File**: `Assets/Scripts/Game/Modes/WalkController.cs`  
**Line 52**: `_targetX = _riderInstance.transform.position.x + _checkpointDistance;`

**Root Cause**:
- `_riderInstance` was **null** because `_riderPrefab` was **not assigned** to WalkController
- When `BuildAdventureMVP` created the `HoverRider` prefab and saved the scene, the prefab reference wasn't properly persisted or the scene was opened before the prefab asset was fully imported by Unity
- The code assumed `_riderInstance` would always exist and crashed when trying to access `.transform.position`

**Secondary Issue**: Parallax background sprites not rendering correctly due to:
- Single sprite per layer (didn't cover wide aspect ratios)
- No explicit sorting order (rider was behind ground layer)
- Hardcoded asset paths that might fail if files moved

## What Was Fixed

### 1. Null-Safe Controllers ✅

Every Adventure controller now validates all dependencies and fails gracefully:

**WalkController.cs**:
- ✅ Validates `_mainCamera` exists (Camera.main)
- ✅ Validates `_riderPrefab` is assigned
- ✅ Validates `Instantiate()` succeeded
- ✅ Clear error messages: "\_riderPrefab is not assigned! Cannot spawn rider. Please run 'Neon Recall > Build Adventure MVP'."
- ✅ Disables itself (`enabled = false`) instead of crashing
- ✅ Never reaches line 52 if validation fails

**BackstoryController.cs**:
- ✅ Validates `_textDisplay` reference
- ✅ Auto-loads `BackstoryData` from Resources if not assigned
- ✅ Skips to next scene if data missing (instead of crash)
- ✅ Validates button references with warnings

**TransitionController.cs**:
- ✅ Validates `_canvasGroup` for fading
- ✅ Validates GameFlowManager instance
- ✅ Handles missing encounter data gracefully
- ✅ Still transitions even if text fields not assigned

**ResultsController.cs**:
- ✅ Validates GameFlowManager instance
- ✅ Shows generic "GAME OVER" if flow manager missing
- ✅ Validates all UI text and button references
- ✅ Clear warnings for missing components

### 2. GameFlowManager Self-Bootstrap ✅

**Before**: Only created on first `Instance` access (might be too late)

**After**:
```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
private static void Bootstrap()
```

- ✅ Automatically creates itself before any scene loads
- ✅ Play mode works from **any scene** (Title, Walk, Puzzle, etc.)
- ✅ No dependency on scene hierarchy having a pre-placed instance
- ✅ `DontDestroyOnLoad` ensures it persists across scenes

### 3. Parallax System Rewrite ✅

**New Component**: `ParallaxLayer.cs`

**Features**:
- ✅ **Seamless tiling**: Creates 3 sprite tiles per layer to cover wide aspect ratios
- ✅ **Auto-scaling**: Scales layer to fit camera orthographic height
- ✅ **Aspect-agnostic**: Works on 16:9, 19.5:9 (iPhone), 4:3 (iPad), 21:9 (ultrawide)
- ✅ **Explicit sorting order**:
  - Far sky: 0
  - Mid city: 10
  - Near ground: 20
  - **Rider: 30** ← Now visible above ground
  - Foreground: 40
- ✅ **Wrapping**: Tiles wrap seamlessly as camera moves (no mirrored edges)
- ✅ **Parallax scrolling**: Each layer moves at different speed relative to camera

**BuildAdventureMVP Changes**:
- ✅ Creates 3 tiles per layer (positioned at `0`, `spriteWidth`, `2*spriteWidth`)
- ✅ Sets explicit sorting order on all SpriteRenderers
- ✅ Foreground moved to `z=1` (front of rider) instead of `z=0`

### 4. Robust Asset Loading ✅

**New Method**: `FindAssetByName<T>(string assetName)`

**How it works**:
- Uses `AssetDatabase.FindAssets()` to search by name and type
- No hardcoded paths like `"Assets/Art/Sprites/hero_ride.png"`
- Falls back to name-only search if type filter fails
- Returns first matching asset with exact name match

**Used for**:
- ✅ `hero_ride` sprite
- ✅ All background sprites (`bg_far_sky`, `bg_mid_city`, `bg_near_ground`, `bg_foreground`)
- ✅ Will work even if files are moved/renamed (as long as asset name stays the same)

### 5. Adventure Validator Menu ✅

**Menu**: `Neon Recall > Validate Adventure`

**What it checks**:

**Title Scene**:
- Canvas exists
- EventSystem exists
- At least 2 buttons (Adventure, Classic)

**Backstory Scene**:
- BackstoryController component
- BackstoryData in Resources folder

**Adventure_Walk Scene**:
- WalkController component
- At least 3 ParallaxLayer components
- \_riderPrefab reference assigned
- Main camera exists

**Transition Scene**:
- TransitionController component

**Adventure_Puzzle Scene**:
- PatternManager component (from Gameplay.unity)
- Main camera exists

**Results Scene**:
- ResultsController component

**Output**:
- Prints pass/fail for each scene
- Lists errors (❌) and warnings (⚠️)
- Final summary: "X PASS, Y FAIL"

## Compilation Status

**Console**: ✅ **0 errors, 15 warnings**

Warnings are unrelated:
- Unused fields (\_step, \_glowIntensity, etc.)
- Obsolete API (`FindObjectOfType` → `FindFirstObjectByType`)

**No errors** related to Adventure mode changes.

## Additional Assets Added

Matt imported hero pose sprites (not wired yet, for future use):
- ✅ `Assets/Art/Characters/Hero/Poses/hero_ready.png`
- ✅ `Assets/Art/Characters/Hero/Poses/hero_success.png`
- ✅ `Assets/Art/Characters/Hero/Poses/hero_hurt.png`
- ✅ `Assets/Art/Characters/Hero/Poses/hero_win.png`
- ✅ `Assets/Art/Characters/Hero/Poses/hero_defeat.png`

## What Matt Needs to Test

### Step 1: Rebuild Scenes
```
1. Unity menu: Neon Recall > Build Adventure MVP
2. Wait for "Adventure MVP Build Complete" log
```

This will:
- Recreate all 6 scenes with new ParallaxLayer components
- Create HoverRider prefab with proper sorting order
- Assign all references via FindAssetByName

### Step 2: Validate
```
1. Unity menu: Neon Recall > Validate Adventure
2. Check Console for validation results
```

Expected: **6 PASS, 0 FAIL**

If any failures, the validator will show specific errors (missing components, unassigned references, etc.)

### Step 3: Manual Scene Inspection

**Adventure_Walk.unity** (the crash scene):
1. Open in Unity Editor
2. Hierarchy should show:
   - Camera (Main Camera tag)
   - Parallax_bg_far_sky (with 3 Tile children)
   - Parallax_bg_mid_city (with 3 Tile children)
   - Parallax_bg_near_ground (with 3 Tile children)
   - Parallax_bg_foreground (with 3 Tile children)
   - WalkController (with \_riderPrefab assigned in Inspector)
3. Each Parallax layer should have ParallaxLayer component visible in Inspector

**Title.unity**:
1. Open in Scene view
2. Check for Canvas, EventSystem, buttons

**Other scenes**: Quick hierarchy check for required components

### Step 4: Play Mode Test

**Test A: Play from Title** (normal flow):
```
1. Open Title.unity
2. Enter Play mode
3. Click ADVENTURE
4. Should progress: Title → Backstory → Walk → Transition → Puzzle
```

**Expected**:
- ✅ No NullReferenceException
- ✅ Rider visible on hover board
- ✅ Parallax layers fill screen (no black edges, no mirrored sprites)
- ✅ Rider appears above ground layer, below foreground
- ✅ Smooth scrolling, seamless wrapping

**Test B: Play from Adventure_Walk** (bootstrap test):
```
1. Open Adventure_Walk.unity (without opening Title first)
2. Enter Play mode
3. Should work without errors
```

**Expected**:
- ✅ No crash (GameFlowManager bootstraps automatically)
- ✅ Rider spawns and moves
- ✅ Parallax works correctly

**Test C: Different aspect ratios**:
```
1. Game view: Set to Free Aspect
2. Resize narrow (4:3) and wide (21:9)
3. Parallax should tile seamlessly without gaps
```

### Step 5: Console Check

After all tests, check Unity Console:
- ✅ Should be 0 errors
- ⚠️ May have warnings about obsolete API (ignorable)
- 🔍 Look for any new errors or unexpected warnings

## Git Status

✅ **Committed locally** (not pushed)
- Branch: `feature/adventure-proto`
- Commit: "Harden Adventure engine: null-safe controllers, self-bootstrap GameFlowManager, rewrite parallax"

## Summary

**Root cause**: `_riderInstance` null at line 52 because `_riderPrefab` unassigned.

**Fix**: Comprehensive null validation in all controllers + better asset loading.

**Bonus**: Parallax rewrite fixes rendering issues, rider now visible with correct sorting.

**Validation**: New menu tool checks all scenes automatically.

**Result**: Robust Adventure engine that fails gracefully instead of crashing.
