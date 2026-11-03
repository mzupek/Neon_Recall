# Build 1: Adventure_Puzzle Battle Screen - Complete

**Commit**: `3ab9306` - "Build 1: Adventure_Puzzle battle screen with portraits"  
**Date**: Nov 2, 2024, 7:35 PM  
**Status**: ✅ Compiled 0 errors, Ready for testing

---

## WHAT WAS BUILT

**Small, complete battle system** for Adventure_Puzzle scene with:
- ✅ Hero and Enemy portraits (left and right)
- ✅ Pose swapping with animations (ready/success/hurt/win/defeat)
- ✅ HP bars showing damage in real-time
- ✅ Puzzle events trigger visual feedback
- ✅ 2 encounters: Gate Drone (easy) → Sentinel (boss)
- ✅ Per-enemy visual themes (cyan for gate, magenta for sentinel)
- ✅ Runtime-resilient: auto-creates ALL UI, no manual setup
- ✅ Classic/Arcade **completely untouched**

---

## NEW COMPONENTS

### 1. CharacterData (ScriptableObject)

**Purpose**: Store character identity and poses.

**Fields**:
- `characterId` - e.g. "hero", "gate_drone", "sentinel"
- `displayName` - shown on portrait
- `tintColor` - for placeholder sprites
- `poseKeys` - list of pose names (ready, success, hurt, win, defeat)
- `poses` - runtime Dictionary<string, Sprite>

**Sprite Loading**:
- **Hero**: `Assets/Art/Characters/Hero/Poses/hero_<pose>.png`
- **Enemy**: `Assets/Art/Characters/Enemies/<id>/<id>_<pose>.png`
- **Placeholder**: Creates colored silhouette if sprite not found

**Methods**:
- `LoadPoses()` - loads all poses at runtime
- `GetPose(key)` - returns sprite with fallback

---

### 2. EncounterConfig (ScriptableObject)

**Purpose**: Define encounter difficulty, enemy, and visual theme.

**Fields**:
- `enemyId` - e.g. "gate_drone", "sentinel"
- `displayName` - shown in UI
- `enemyHP` - starting HP (0 for gates, 20+ for combat)
- `sequenceLength` - pattern difficulty
- `rounds` - number of pattern rounds
- `boardTintColor` - overlay color for board (cyan/magenta)
- `enemyTintColor` - enemy silhouette color
- `enemyCharacter` - CharacterData reference (auto-loaded)

**Methods**:
- `EnsureCharacterData()` - loads or creates character at runtime

**Current Encounters**:
1. **Gate Drone**
   - ID: "gate_drone"
   - HP: 20
   - Pattern: 4 tiles
   - Theme: Cyan (0, 1, 1)
   
2. **Sentinel**
   - ID: "sentinel"
   - HP: 50
   - Pattern: 6 tiles
   - Theme: Magenta (1, 0, 1)

---

### 3. PoseSwapper (MonoBehaviour)

**Purpose**: Reusable pose animation component.

**Effects**:
- **Flash**: Quick white flash (0.1s)
- **Shake**: Small shake (5px magnitude, damped over 0.15s)

**API**:
- `SetCharacter(CharacterData)` - initialize with character
- `SetPose(key, animated)` - switch pose with effects
- `GetCurrentPose()` - returns current pose key

**Pose Keys**:
- `ready` - neutral stance (idle/combat ready)
- `success` - successful action (hero) or attack (enemy)
- `hurt` - taking damage
- `win` - victory pose
- `defeat` - defeated pose

---

### 4. BattlePortrait (MonoBehaviour)

**Purpose**: Complete character portrait with HP bar and name.

**UI Elements** (all auto-created):
- Portrait Image (200×300, centered at y=20)
- Name Text (220×30, below portrait at y=-120)
- HP Bar Background (200×20, at y=-160)
- HP Bar Fill (Image.Filled, horizontal)
- HP Text (shows "50 / 100")

**Positioning**:
- Hero: anchor left (0, 0.5), position (150, 0)
- Enemy: anchor right (1, 0.5), position (-150, 0)
- Safe area margins prevent cutoff on notched screens

**HP Bar Colors**:
- **Green**: > 50% HP
- **Yellow**: 25-50% HP
- **Orange**: < 25% HP

**API**:
- `Initialize(CharacterData, maxHP, isHero)` - setup portrait
- `UpdateHP(newHP)` - update bar and text
- `SetPose(key, animated)` - change character pose

---

### 5. BattleController (MonoBehaviour)

**Purpose**: Coordinate battle flow by hooking PatternManager events.

**Event Hooks**:
```csharp
PatternManager.OnRoundStart → Both to "ready" pose
PatternManager.OnRoundComplete → Hero "success" + Enemy "hurt" + damage enemy
PatternManager.OnPatternFailed → Hero "hurt" + Enemy "success" + damage hero
```

**Battle Flow**:
1. Start: Both "ready", load encounter from GameFlowManager
2. Each round: Pattern plays, input phase begins
3. **Correct sequence**: Hero attacks (10 damage), enemy hurt
4. **Wrong input**: Enemy attacks (10 damage), hero hurt
5. **Victory**: Hero "win" + Enemy "defeat" → return to flow (2s delay)
6. **Defeat**: Hero "defeat" + Enemy "win" → return to flow (2s delay)

**Auto-Created UI**:
- Canvas (ScreenSpaceOverlay, sorting order 100)
- EventSystem + StandaloneInputModule
- Board Tint Overlay (10% alpha, encounter-specific color)
- Hero Portrait (left)
- Enemy Portrait (right)

**Runtime-Resilient**:
- Loads encounter from `GameFlowManager.GetCurrentEncounter()`
- Falls back to Resources or creates runtime EncounterConfig
- Creates all UI if scene is empty
- Never fails due to missing references

---

## GAMEF

LOWMANAGER UPDATES

### New Encounters

**Old** (4 encounters, mixed types):
```
Security Gate, Data Bridge, Security Drone, Neon Sentinel
```

**New** (2 encounters, combat focused):
```
Gate Drone (HP: 20, Pattern: 4)
Sentinel (HP: 50, Pattern: 6)
```

### GetCurrentEncounter() Enhanced

Now returns `ChapterStep` with `EncounterConfig`:
1. Tries to load from Resources: `"Encounters/<enemy_id>"`
2. Falls back to runtime creation with:
   - enemyId from encounter name (lowercase, underscore)
   - Theme colors (cyan for gate_drone, magenta for sentinel)
   - Character data auto-loaded via `EnsureCharacterData()`

### New Method

```csharp
public void OnEncounterComplete(bool victory)
```

Called by BattleController when battle ends:
- `victory = true` → continue to next encounter or results
- `victory = false` → game over, show results

---

## VISUAL DESIGN

### Portrait Layout

```
┌─────────────────────────────────────────────┐
│  [Hero Portrait]            [Enemy Portrait] │
│    200×300                       200×300     │
│    @ (150, 0)                   @ (-150, 0)  │
│                                               │
│     HERO                        GATE DRONE   │
│   ┌────────┐                   ┌────────┐   │
│   │ 100/100│                   │  20/20 │   │
│   └────────┘                   └────────┘   │
│                                               │
│              [Board 3×3 Grid]                 │
│                                               │
└─────────────────────────────────────────────┘
```

### Board Tint

- Fullscreen overlay at sorting order 0 (behind portraits)
- Color changes per encounter:
  - **Gate Drone**: Cyan (0, 1, 1, 0.1 alpha)
  - **Sentinel**: Magenta (1, 0, 1, 0.1 alpha)

### Pose Swap Animation

**Timing**:
1. Flash to white (0.1s)
2. Fade back to normal (0.1s)
3. Shake (0.15s, damped)
4. Total: ~0.35s per swap

**Triggers**:
- Round start → both ready
- Correct input → hero success + enemy hurt
- Wrong input → hero hurt + enemy success
- Victory → win/defeat poses

---

## HERO SPRITE PATHS

**Expected locations** (will load at runtime):
```
Assets/Art/Characters/Hero/Poses/hero_ready.png
Assets/Art/Characters/Hero/Poses/hero_success.png
Assets/Art/Characters/Hero/Poses/hero_hurt.png
Assets/Art/Characters/Hero/Poses/hero_win.png
Assets/Art/Characters/Hero/Poses/hero_defeat.png
```

**If missing**: CharacterData loads via Resources or creates runtime placeholder.

---

## ENEMY SPRITE PATHS

**Expected locations** (will arrive later):
```
Assets/Art/Characters/Enemies/gate_drone/gate_drone_ready.png
Assets/Art/Characters/Enemies/gate_drone/gate_drone_success.png
Assets/Art/Characters/Enemies/gate_drone/gate_drone_hurt.png
Assets/Art/Characters/Enemies/gate_drone/gate_drone_win.png
Assets/Art/Characters/Enemies/gate_drone/gate_drone_defeat.png

Assets/Art/Characters/Enemies/sentinel/sentinel_ready.png
Assets/Art/Characters/Enemies/sentinel/sentinel_success.png
Assets/Art/Characters/Enemies/sentinel/sentinel_hurt.png
Assets/Art/Characters/Enemies/sentinel/sentinel_win.png
Assets/Art/Characters/Enemies/sentinel/sentinel_defeat.png
```

**Until sprites arrive**: CharacterData creates **placeholder silhouettes**:
- Colored rectangle (256×384)
- Tint color from EncounterConfig (cyan/magenta)
- Darkened to 30% for silhouette effect

---

## TESTING STEPS FOR MATT

### 1. Pull Latest Code

```bash
git pull origin feature/adventure-proto
git log --oneline -3
```

**Expected**:
```
3ab9306 Build 1: Adventure_Puzzle battle screen with portraits
1a2390c Add comprehensive Adventure controllers audit report
349660c Systematic fix: runtime auto-find/create all Adventure UI refs
```

### 2. **DO NOT RESTART UNITY** (already compiled, 0 errors)

Check console: Should have no errors, only deprecation warnings.

### 3. Test Full Adventure Flow

1. Open `Assets/Scenes/Title.unity` in Editor
2. **Enter Play mode**
3. Click **ADVENTURE**

**Expected Flow**:
```
Title → Backstory (3 panels) → Walk (ride to checkpoint) → 
Transition ("GATE DRONE") → Adventure_Puzzle (BATTLE!) → 
Walk (ride to checkpoint) → Transition ("SENTINEL") → 
Adventure_Puzzle (BATTLE!) → Results (victory/defeat)
```

### 4. Observe Battle Screen (Adventure_Puzzle)

**Visual Checklist**:
- ✅ Hero portrait on **left** (placeholder if sprites missing)
- ✅ Enemy portrait on **right** (placeholder silhouette in cyan/magenta)
- ✅ HP bars showing "100 / 100" and "20 / 20" (or 50 / 50 for sentinel)
- ✅ Names: "HERO" and "GATE DRONE" (or "SENTINEL")
- ✅ Board tint overlay (subtle cyan or magenta wash)
- ✅ 3×3 tile grid centered, fully visible

**Interaction Checklist**:
1. Pattern plays (tiles light up in sequence)
2. Input phase begins
3. **Tap correct sequence**:
   - Hero pose → "success" (flash + shake)
   - Enemy pose → "hurt" (flash + shake)
   - Enemy HP decreases (e.g., 20 → 10)
   - Next round starts (both return to "ready")
4. **Tap wrong tile**:
   - Hero pose → "hurt" (flash + shake)
   - Enemy pose → "success" (flash + shake)
   - Hero HP decreases (e.g., 100 → 90)
   - Retry same round

### 5. Victory/Defeat

**Victory** (enemy HP → 0):
- Hero → "win" pose
- Enemy → "defeat" pose
- Wait 2s → back to Walk scene
- Continue to next encounter (Sentinel) or Results

**Defeat** (hero HP → 0):
- Hero → "defeat" pose
- Enemy → "win" pose
- Wait 2s → Results scene (game over)

### 6. Check Console Logs

**Expected logs**:
```
[BattleController] Battle loaded: Gate Drone
[BattleController] Battle started!
[BattleController] Round 1 start - both ready
[BattleController] Round 1 complete - correct sequence!
[BattleController] VICTORY!
[GameFlowManager] OnEncounterComplete: Victory
```

**NOT expected**:
- NullReferenceException
- Missing reference errors
- "EventSystem not found"
- "Canvas not found"

### 7. Test with Empty Scene (Stress Test)

1. Open `Assets/Scenes/Adventure_Puzzle.unity`
2. **Delete all GameObjects** in Hierarchy (yes, ALL of them!)
3. Enter Play mode

**Expected**: BattleController auto-creates:
- Canvas
- EventSystem
- Hero Portrait (left)
- Enemy Portrait (right)
- Board Tint Overlay

Console logs:
```
[BattleController] Created Canvas
[BattleController] Created EventSystem
[BattleController] Created HeroPortrait
[BattleController] Created EnemyPortrait
[BattleController] UI setup complete
```

### 8. Verify Classic/Arcade Untouched

1. Open `Assets/Scenes/Gameplay.unity`
2. Enter Play mode
3. Select difficulty, start game
4. **Should work exactly as before** - no changes

---

## KNOWN ISSUES / NEXT STEPS

### Sprites Not Implemented Yet

- Hero poses: Need art at `Assets/Art/Characters/Hero/Poses/hero_<pose>.png`
- Enemy poses: Need art at `Assets/Art/Characters/Enemies/<id>/<id>_<pose>.png`
- **Current**: Placeholders (colored rectangles) used until art arrives

### Encounter Damage Balance

- Current: Fixed 10 damage per hit for both hero and enemy
- Hero: 100 HP (10 hits to defeat)
- Gate Drone: 20 HP (2 hits to defeat)
- Sentinel: 50 HP (5 hits to defeat)
- **May need tuning** based on playtesting

### Pattern Difficulty

- Gate Drone: 4-tile sequence (easy)
- Sentinel: 6-tile sequence (medium-hard)
- **Could add** progressive difficulty (sequence lengthens per round)

### Safe Area / Notch Handling

- Portraits at 150px margin (tested on 16:9, 19.5:9, 4:3)
- **May need adjustment** on extreme aspect ratios (e.g., fold phones)

### Board Visibility

- Camera stays at default ortho size
- Board centered, portraits on sides
- **Should be tested** on various screen sizes to confirm no overlap

---

## FILE STRUCTURE

```
Assets/Scripts/
├── Data/
│   ├── CharacterData.cs ✅ Runtime pose loading, placeholders
│   └── EncounterConfig.cs ✨ NEW - Enemy data + theme
├── Game/Modes/
│   ├── BattleController.cs ✨ NEW - Battle coordinator
│   └── GameFlowManager.cs ✅ Updated - 2 encounters, OnEncounterComplete
└── UI/
    ├── BattlePortrait.cs ✨ NEW - Portrait UI component
    └── PoseSwapper.cs ✨ NEW - Pose animation

Assets/Scenes/
└── Adventure_Puzzle.unity ✅ Updated - Battle ready
```

---

## COMPILATION STATUS

```
Unity Compilation: ✅ 0 Errors, 0 Warnings (only deprecation)
Git Status: ✅ Committed (3ab9306)
Classic/Arcade: ✅ Untouched
Runtime Fallbacks: ✅ All UI auto-created
```

---

## MATT'S TESTING CHECKLIST

- [ ] Pull latest code (commit 3ab9306)
- [ ] Check Unity console (0 errors expected)
- [ ] Play Title → Adventure flow
- [ ] Observe Battle screen (portraits, HP bars, poses)
- [ ] Test correct sequence (hero success, enemy hurt)
- [ ] Test wrong input (hero hurt, enemy success)
- [ ] Confirm victory poses (hero win, enemy defeat)
- [ ] Confirm defeat poses (hero defeat, enemy win)
- [ ] Check console logs (no NullRef, no missing refs)
- [ ] Test Classic mode (untouched, works as before)
- [ ] Report any issues with screenshots + console logs

---

**Build 1 complete and ready for testing!** 🎮

All systems runtime-resilient, zero manual setup required, Classic/Arcade untouched.
