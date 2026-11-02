# Adventure Mode Prototype - Neon Recall

## Overview
A playable Adventure mode prototype has been added to Neon Recall. The character auto-walks through a side-scrolling neon world, stopping at encounters to solve pattern-based puzzles and turn-based combat.

## What's Been Built

### Core Components
- **AdventureMode.cs** - Manages hero auto-walking and camera following
- **EncounterController.cs** - Handles encounter flow, combat, and progression
- **AdventureHUD.cs** - Adventure-specific UI (HP, energy, encounter info, abilities, results)
- **AdventureStarter.cs** - Initializes the adventure when scene loads

### Scene
- **Adventure_Proto.unity** - Fully wired adventure scene, ready to play

### Level Flow (One Short Level)
1. **Security Gate** - Recall a 4-tile pattern to open
2. **Neon Bridge** - Cross via 5-tile pattern
3. **Security Drone** (30 HP) - Turn-based combat
   - Quick Strike: 3-tile pattern, 10 damage
   - Power Strike: 5-tile pattern, 25 damage
4. **Neon Sentinel** Boss (100 HP) - Turn-based combat
   - Quick Strike: 3 tiles, 10 damage
   - Power Strike: 6 tiles, 30 damage  
   - Burst Attack: 8 tiles, 45 damage
5. **Results Screen** - Victory/defeat with time, stats, retry button

## How to Play-Test

### Method 1: Direct Scene Load
1. Open Unity
2. Open `Assets/Scenes/Adventure_Proto.unity`
3. Press Play
4. Watch hero walk, complete patterns at encounters
5. Select abilities in combat encounters
6. Complete all encounters to see results

### Method 2: Build and Run
1. The scene is already in Build Settings
2. File → Build Settings → Build And Run
3. Select Adventure_Proto scene in build

### Method 3: Re-Run Setup (if needed)
1. Menu: Neon Recall → Setup Adventure Scene
2. This re-wires all components from scratch

## Current State

### ✅ Working
- Scene compiles with no errors
- Adventure mode components integrated with existing PatternManager
- Pattern recall system reused from classic mode
- Hero prefab wired (Hacker_Hero_Rig)
- Auto-walking with camera follow
- Encounter sequencing
- Turn-based combat with ability selection
- HP and energy tracking
- Results screen with retry

### ⚠️ Rough Edges / Tuning Knobs
The following are exposed as serialized fields and can be tuned in Unity Inspector:

#### AdventureMode Component
- `_walkSpeed` (default: 2f) - Hero walking speed
- `_heroPrefab` - Reference to Hacker_Hero_Rig

#### EncounterController Component
- `_playerMaxHP` (default: 100) - Player starting/max HP
- `_playerEnergy` (default: 100) - Player energy meter
- Individual encounters in `_encounters` list can be edited:
  - `patternLength` - How many tiles to recall
  - `enemyHP` - Enemy health
  - `abilities` - Combat abilities (name, pattern length, damage)

#### PatternManager Component (inherited from classic)
- `_initialPatternLength` (default: 3)
- `_patternLengthIncrement` (default: 1)
- `_inputDelayAfterPlayback` (default: 0.5s)
- `_delayBeforeNextPattern` (default: 2s)

#### AdventureStarter Component
- `_gridSize` (default: 3) - Tile board size

### Known Issues / Not Yet Implemented
1. **Hero Animation** - Hero_Walk animation plays, but no idle clip yet (animator speed pauses during encounters)
2. **Encounter Visuals** - Gates/platforms/drones/boss are conceptual; no specific sprites/prefabs yet (could use placeholder neon shapes)
3. **Partial Credit** - Not yet implemented for combat (spec says damage proportional to correct inputs)
4. **Energy System** - Energy bar UI exists but energy consumption not wired
5. **Walking Distance** - Hero walks for fixed time (2s) between encounters, not position-based
6. **Background Scrolling** - Static camera, no parallax background yet

## Integration with Classic Mode

Classic mode (Gameplay.unity) remains **completely unchanged**. Adventure mode:
- Reuses `PatternManager` for pattern generation and validation
- Reuses `TileController`, `InputManager`, `SequencePlayer` 
- Reuses `BoardSpawner` to create the tile grid
- Runs in its own scene with its own starter script

## Files Added/Modified

### New Files
```
Assets/Scenes/Adventure_Proto.unity
Assets/Scripts/Game/Modes/AdventureMode.cs
Assets/Scripts/Game/Modes/EncounterController.cs
Assets/Scripts/Game/Modes/AdventureStarter.cs
Assets/Scripts/UI/AdventureHUD.cs
Assets/Scripts/Editor/AdventureSceneSetup.cs
```

### Modified Files (Owner's Hero Work)
```
Assets/Prefabs/Hero/Hacker_Hero_Rig.prefab
Assets/Prefabs/Hero/Hacker_Hero_Rig.controller
Assets/Prefabs/Hero/Hero_Walk.anim
Assets/Art/Characters/Hero/Hacker_Hero_Rig.psb
```

## Git Branch
Branch: `feature/adventure-proto`  
Commits:
- `b88ee41` - Add hero rig and character art (owner's work)
- `dd96e04` - Add Adventure mode prototype

**NOTE:** No push has been made. Owner pushes manually.

## Next Steps (Future Enhancements)
1. Add hero idle animation clip
2. Create visual prefabs for gates, platforms, drones, sentinel
3. Implement partial credit damage calculation for combat
4. Wire energy consumption to abilities
5. Add position-based encounter triggers instead of time-based
6. Add scrolling parallax background
7. Add mode selection menu (Classic vs Adventure)
8. Polish HUD layout and visuals
9. Add sound effects for encounters
10. Add tutorial/intro sequence

## Technical Notes
- All component wiring uses **real GUIDs** from .meta files (no placeholder GUIDs)
- Editor scripts automate scene setup via `AdventureSceneSetup.cs`
- Menu command: `Neon Recall → Setup Adventure Scene`
- Unity 6000.3.0f1 (URP 2D) iOS target
