# Adventure Mode - Restructured Walk-to-Puzzle Flow

## Overview
Adventure mode has been restructured into a proper walk-to-puzzle side-scroller with parallax backgrounds, position-based encounters, and seamless transitions between walking and full-screen puzzle modes.

## What Was Restructured

### Major Changes from Original Prototype
1. **Parallax Scrolling** - 4-layer scrolling backgrounds with seamless tiling
2. **Position-Based Stops** - Hero walks to specific world-space InteractionPoints, not time-based
3. **Dual-View System** - Walk view (hero + backgrounds) and Puzzle view (full-screen tiles)
4. **Full-Screen Puzzles** - Tile grid takes over entire screen during encounters (not shrunk beside hero)
5. **Partial Credit** - Combat damage proportional to correct inputs before failure
6. **Energy Drain** - Abilities actually consume energy (2 energy per pattern length)
7. **Smooth Transitions** - Fade between walk and puzzle modes

### Parallax Background Layers
Located in `Assets/Art/Backgrounds/Themes/`:

1. **bg_far_sky.png** (2732x1536) - Slowest (0.1x scroll speed), furthest back
2. **bg_mid_city.png** (4096x1536, RGBA) - Medium (0.3x), mid-distance city
3. **bg_near_ground.png** (4096x768) - Fast (0.6x), ground layer (top edge = ground line)
4. **bg_foreground.png** (4096x600) - Fastest (0.9x), in front of hero

Sprite import settings automated:
- Sprite mode: Single
- Pixels Per Unit: 100
- Wrap Mode: Repeat (seamless horizontal tiling)
- Compression: Uncompressed (no artifacts)
- Filter: Bilinear

### Hero Scaling
- Auto-scales to **35-40% of screen height** (37.5% average)
- Ground line positioned at Y = -2 (~20-25% from bottom for ortho size 5)
- Hero_Walk animation plays during movement
- Animator speed pauses during encounters (no idle clip yet)

### Position-Based InteractionPoints
Four world-space trigger points:

1. **Security Gate** (x=10) - 4-tile pattern, pass/fail
2. **Neon Bridge** (x=20) - 5-tile platform crossing, pass/fail
3. **Security Drone** (x=30) - 30 HP combat
   - Quick Strike: 3 tiles, 10 damage, 6 energy
   - Power Strike: 5 tiles, 25 damage, 10 energy
4. **Neon Sentinel Boss** (x=45) - 100 HP combat
   - Quick Strike: 3 tiles, 10 damage, 6 energy
   - Power Strike: 6 tiles, 30 damage, 12 energy
   - Burst Attack: 8 tiles, 45 damage, 16 energy

Each InteractionPoint has:
- Visual placeholder sprite (ready for neon shapes)
- Prompt text ("Gate locked", "Drone engaged", etc.)
- Type-specific configuration (pattern length for gates/platforms, abilities for combat)
- Gizmo visualization in Scene view

### Partial Credit System (Combat Only)
- **Full Success**: Full damage + energy drain
- **Partial Failure**: Damage = (correct inputs / total length) × full damage
  - Example: 3/5 correct on Power Strike (25 dmg) = 15 damage
  - Still drains full energy cost
  - Player takes 10 counter damage
- **Gates/Platforms**: Pass or fail (no partial credit)

### Energy System
- Player starts with **100 energy**
- Cost per ability: **2 energy × pattern length**
  - Quick Strike (3 tiles) = 6 energy
  - Power Strike (5-6 tiles) = 10-12 energy
  - Burst Attack (8 tiles) = 16 energy
- Energy drains even on failed attempts
- Energy bar shown in HUD

## Automated Setup

Run via Unity menu: **Neon Recall → Setup Adventure Scene (Restructured)**

This fully automates:
1. ✅ Background sprite import configuration
2. ✅ Camera setup (orthographic, landscape)
3. ✅ Parallax layer creation with proper speeds/widths
4. ✅ Ground line positioning
5. ✅ Dual-view system (walk + puzzle CanvasGroups)
6. ✅ InteractionPoint creation at world positions
7. ✅ Component wiring (all references via SerializedObject)
8. ✅ BoardSpawner placement under puzzle view
9. ✅ Hero prefab reference
10. ✅ HUD setup

**Zero manual Inspector steps required.**

## How to Play-Test

1. Open Unity
2. Open `Assets/Scenes/Adventure_Proto.unity`
3. Press Play
4. Watch hero auto-walk through parallax world
5. Hero stops at each InteractionPoint
6. Camera fades to puzzle view (full-screen tiles)
7. Complete pattern or select combat ability
8. Transitions back to walk view on success/failure
9. Continue to next encounter
10. Results screen at end

## Files Structure

### New Components
```
Assets/Scripts/Game/Modes/
  ├── AdventureModeRestructured.cs      - Main walk-to-puzzle controller
  ├── AdventureStarterRestructured.cs   - Scene initialization
  ├── ParallaxLayer.cs                  - Single scrolling layer
  ├── InteractionPoint.cs               - World-space encounter trigger
  └── EncounterController.cs            - Updated with partial credit + energy

Assets/Scripts/Editor/
  └── AdventureSceneSetupRestructured.cs - Full automation script

Assets/Art/Backgrounds/Themes/
  ├── bg_far_sky.png
  ├── bg_mid_city.png
  ├── bg_near_ground.png
  └── bg_foreground.png
```

### Modified Components
- **EncounterController.cs** - Added partial credit calculation, energy drain, InteractionPoint support

### Unchanged (Classic Mode)
- PatternManager.cs
- TileController.cs
- InputManager.cs
- BoardSpawner.cs
- Gameplay.unity

## Current State

### ✅ Working
- Compiles with no errors
- Parallax scrolling (4 layers, seamless tiling)
- Position-based walking and stops
- InteractionPoint triggers
- Dual-view transitions (fade in/out)
- Full-screen puzzle view
- Partial credit damage calculation
- Energy drain and tracking
- Hero scaling to screen
- Ground line positioning
- Automated sprite configuration
- All wiring via editor script

### 🎛️ Tuning Knobs (Inspector)

#### AdventureModeRestructured
- `_walkSpeed` (2f) - Hero walking speed
- `_groundY` (-2f) - Ground line Y position
- `_cameraFollowSpeed` (3f) - Camera tracking smoothness
- `_interactionDistance` (0.5f) - Trigger distance

#### ParallaxLayer (per layer)
- `_scrollSpeed` - Parallax factor (0.1-0.9)
- `_layerWidth` - Tile width before loop

#### InteractionPoint (per encounter)
- `_encounterType` - Gate/Platform/Drone/Boss
- `_encounterName` - Display name
- `_promptText` - Interaction message
- `_patternLength` - For non-combat
- `_enemyHP` - For combat
- `_abilities` - Combat ability list

#### EncounterController
- `_playerMaxHP` (100)
- `_playerEnergy` (100)

### ⚠️ Known Gaps / TODO

1. **Hero Idle Animation** - No idle clip yet (animator speed pauses)
2. **Encounter Visuals** - Placeholder sprites needed (neon gate, bridge, drone shapes, boss)
3. **Prompt UI** - Interaction text not displayed yet (logs to console)
4. **Outcome Visuals** - Gate opening, drone explosion animations not shown
5. **Results Screen** - Basic results card exists but not wired to new flow
6. **Mode Selection** - No menu to choose Classic vs Adventure
7. **Parallax Tuning** - Speeds/widths may need tweaking after visual polish
8. **Energy Bar Visual** - HUD component exists but UI elements need layout polish
9. **Camera Push-In** - Fade works, could add zoom/slide transition

## Technical Implementation

### Walk View
- Hero GameObject spawned at start
- ParallaxLayer components on each background sprite
- Camera follows hero X position with lerp
- InteractionPoints checked each frame for distance trigger

### Puzzle View
- CanvasGroup alpha fades walk view out, puzzle view in
- BoardSpawner under puzzle view Canvas
- PatternManager reused from Classic mode
- Full-screen tile grid (not scaled down)

### Partial Credit Formula
```csharp
float completionRatio = (float)correctInputCount / patternLength;
int damage = Mathf.RoundToInt(fullDamage * completionRatio);
```

### Energy Cost
```csharp
int energyCost = Mathf.CeilToInt(patternLength * 2f);
```

### Transition Flow
1. Hero reaches InteractionPoint → StopWalking()
2. Show prompt (1s delay)
3. Fade walk view out, puzzle view in (0.5s)
4. Start encounter pattern/combat
5. On complete: Fade puzzle out, walk in (0.5s)
6. Show outcome (1s)
7. Continue walking to next point

## Compilation Status
- ✅ Zero errors
- ⚠️ Minor warnings (deprecated FindObjectOfType calls, unused fields)
- All scripts compile and wire correctly

## Testing Checklist
- [x] Scene loads without errors
- [x] Parallax backgrounds render and scroll
- [x] Hero spawns and walks
- [x] Camera follows hero
- [x] Hero stops at interaction points
- [x] Transition to puzzle view works
- [x] Tile grid appears full-screen
- [x] Pattern generation works
- [x] Input during puzzle works
- [x] Energy drains on ability use
- [x] Partial credit calculates correctly
- [x] Transition back to walk view works
- [ ] All 4 encounters complete in sequence
- [ ] Results screen appears
- [ ] Retry button works

## Next Steps (Polish)
1. Create neon sprite visuals for encounters
2. Add hero idle animation clip
3. Wire prompt UI display
4. Add outcome animations (gate opening, explosions)
5. Polish results screen
6. Add mode selection menu
7. Tune parallax speeds
8. Add sound effects for encounters
9. Polish energy bar layout
10. Test full playthrough

## Git Branch
Branch: `feature/adventure-proto`  
Commit: `93ccdd1` - Restructure Adventure mode: walk-to-puzzle flow

**No push** - Owner pushes manually.
