# Adventure MVP Testing Guide

## Current Status
✅ **ZERO COMPILE ERRORS** (verified via Unity console logs)
✅ All 6 scenes exist in Build Settings (Title → Backstory → Walk → Transition → Puzzle → Results)
✅ All scripts fixed (TextAnchor instead of TextAlignmentOptions, proper namespaces)
✅ GameFlowManager singleton handles cross-scene state
✅ AutoPlaythroughTest component added to Title scene for automated verification

## Manual Testing

### Quick Test (Manual)
1. Open `Assets/Scenes/Title.unity` in Unity
2. Press Play
3. The `AutoPlaythroughTest` component will automatically:
   - Capture screenshots at each stage
   - Navigate through all scenes
   - Simulate encounters
   - Save screenshots to `AdventureScreenshots/` folder
   - Stop play mode when complete

### Alternative: Manual Playthrough
1. Open `Assets/Scenes/Title.unity`
2. Press Play
3. Click "ADVENTURE" button → should load Backstory
4. Click "SKIP" or "CONTINUE" → should load Walk scene
5. Watch hero walk to checkpoint → should transition to puzzle
6. In puzzle, GameFlowManager handles encounter logic
7. Complete/fail puzzle → returns to walk or results

### Screenshot Capture
- Press `S` key during play to manually capture screenshots (if ManualScreenshotCapture is active)
- Auto playthrough saves screenshots automatically

## Build All Scenes
If scenes need rebuilding:
1. Menu: `Neon Recall > Build Adventure MVP`
2. All scenes will be regenerated with proper components and references

## Technical Verification

### Scenes Created:
- ✅ Title.unity (NEON RECALL text, Adventure/Classic buttons)
- ✅ Backstory.unity (typewriter text, Continue/Skip buttons)
- ✅ Adventure_Walk.unity (parallax layers, WalkController, hero prefab ref)
- ✅ Transition.unity (glitchy encounter card)
- ✅ Adventure_Puzzle.unity (copied from Gameplay.unity with board/tiles)
- ✅ Results.unity (summary, Retry/Title buttons)

### Components Wired:
- GameFlowManager: DontDestroyOnLoad singleton, encounter progression
- WalkController: Hero spawning, scaling, camera follow, checkpoint detection
- TransitionController: Card animation, scene loading
- BackstoryController: Typewriter text from BackstoryData ScriptableObject
- ResultsController: Summary display, navigation buttons

### Assets Verified:
- ✅ Hero prefab: `Assets/Prefabs/Hero/Hacker_Hero_Rig.prefab`
- ✅ Parallax art: bg_far_sky, bg_mid_city, bg_near_ground, bg_foreground
- ✅ BackstoryData: `Assets/Resources/BackstoryData.asset`

## Expected Flow
1. **Title**: "NEON RECALL" logo, buttons visible
2. **Backstory**: Text panels display, Continue/Skip work
3. **Walk**: Hero walks from left, parallax scrolls, camera follows
4. **Transition**: Glitchy card "SECURITY GATE" appears
5. **Puzzle**: Full board visible & centered from Gameplay.unity
6. **Walk** (again): Hero continues from next checkpoint
7. **Transition**: "DRONE ENGAGED" card
8. **Puzzle** (combat): Drone encounter with HP/Energy HUD
9. **Results**: Victory/Game Over, score, HP, buttons

## Notes
- All UI uses legacy `UnityEngine.UI.Text` with `TextAnchor` (not TextMeshPro)
- EventSystem uses `StandaloneInputModule` (Input System package not installed)
- Canvas: Screen Space - Overlay, 1920x1080 reference resolution
- Screenshots use `ScreenCapture.CaptureScreenshot` to properly capture UI overlay
