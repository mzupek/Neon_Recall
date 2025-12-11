# Neon Recall - Unity Mobile Puzzle Game

A retro-styled audiovisual puzzle game similar to Simon Says, played on a 9×9 interactive grid.

## Project Overview

Neon Recall is built with Unity (2022.3 LTS recommended) using the Universal Render Pipeline (URP) for mobile-optimized performance. The game features:

- **9×9 Interactive Grid**: 81 tiles arranged in a responsive grid layout
- **Growing Sequences**: Procedurally generated patterns that increase in complexity
- **Rhythm-Based Scoring**: Precision timing windows for bonus points
- **Power-Ups**: Shield, Rewind, Tempo Freeze, and more
- **Multiple Worlds**: Themed worlds with unique aesthetics and difficulty
- **Retro Synthwave Aesthetic**: Neon glow effects, scanlines, and retro visuals

## Project Structure

```
Assets/
├── Scripts/
│   ├── Core/              # Core game management (GameManager, GameStateManager)
│   ├── Grid/              # 9×9 grid system (GridManager, TileController)
│   ├── Sequence/          # Sequence generation and validation
│   ├── Input/             # Touch input handling (New Input System)
│   ├── Rhythm/            # Timing and beat detection
│   ├── Scoring/           # Score calculation and combos
│   ├── PowerUps/          # Power-up system
│   ├── Progression/       # World/level progression and save system
│   ├── Audio/             # Audio management and pooling
│   ├── VisualFX/          # Particle effects and shaders
│   ├── UI/                # UI controllers and displays
│   └── Utilities/         # Singleton, ObjectPool, EventBus, Extensions
├── Art/                   # Materials, textures, sprites, shaders
├── Audio/                 # Music and SFX assets
├── Prefabs/               # Prefab assets
├── Scenes/                # Unity scenes
└── ScriptableObjects/     # Data configuration assets
```

## Key Systems

### Grid System
- **GridManager**: Singleton managing all 81 tiles
- **TileController**: Individual tile behavior and interaction
- **GridLayout**: Responsive layout adapting to screen sizes

### Sequence System
- **SequenceManager**: Central coordinator for sequence operations
- **SequenceGenerator**: Procedural pattern generation with difficulty scaling
- **SequenceValidator**: Input validation against expected sequence
- **PatternPlaybackSystem**: Variable-speed sequence playback

### Input System
- **InputManager**: Central input coordinator
- **TouchInputHandler**: New Input System integration
- Supports both touch and mouse input (for editor testing)

### Scoring System
- **ScoringSystem**: Score calculation with combo multipliers
- **ComboSystem**: Combo tracking and bonuses
- **RhythmTimingManager**: Timing-based scoring (Perfect, Good, Miss)

### Power-Up System
- **PowerUpManager**: Power-up lifecycle management
- **ShieldPowerUp**: Prevents failure on wrong input
- **RewindPowerUp**: Replays last sequence step
- **TempoFreezePowerUp**: Slows playback speed

## Setup Instructions

### 1. Unity Version
- **Recommended**: Unity 2022.3 LTS
- **Alternative**: Unity 2023.2 LTS

### 2. Required Packages
**IMPORTANT**: Install these packages via **Window > Package Manager** before using the project:

1. **Unity UI (com.unity.ugui)** - **REQUIRED**
   - Open Package Manager > Click **+** > Add package by name
   - Enter: `com.unity.ugui`
   - This is required for all UI components (Button, Text, etc.)

2. **Universal Render Pipeline (URP)** - Recommended
   - For mobile-optimized rendering

3. **Input System (com.unity.inputsystem)** - Optional but Recommended
   - Better touch support for mobile
   - Code includes fallback to legacy Input if not installed

4. **TextMeshPro (com.unity.textmeshpro)** - Optional
   - Better text rendering (currently code uses Unity UI Text)

### 3. Recommended Packages (Optional)
- **DOTween**: For smooth animations
- **Addressables**: For asset loading/unloading
- **Cinemachine**: For camera management

### 4. Project Settings
1. **Render Pipeline**: Switch to URP in Graphics Settings
2. **Input System**: Enable "New Input System" in Project Settings > Player
3. **Scripting Backend**: IL2CPP recommended for mobile builds

### 5. Scene Setup
Create scenes in `Assets/Scenes/`:
- `MainMenu.unity`: Title screen and world selection
- `Gameplay.unity`: Core game scene with grid
- `WorldSelect.unity`: World/theme selection
- `Settings.unity`: Settings menu

### 6. Initial Setup Steps
1. Create a GameManager GameObject in the Gameplay scene
2. Add GridManager component to a GameObject
3. Create a Tile prefab with TileController component
4. Assign Tile prefab to GridManager
5. Set up UI Canvas with UI components
6. Configure ScriptableObjects for WorldData, TileData, AudioData

## Architecture Patterns

### Event-Driven Architecture
The project uses a centralized `EventBus` for decoupled communication:
```csharp
EventBus.PublishTileTapped(tileIndex);
EventBus.OnTileTapped += HandleTileTapped;
```

### Singleton Pattern
Core managers use the `Singleton<T>` base class:
```csharp
public class GridManager : Singleton<GridManager> { }
```

### Object Pooling
Performance-critical systems use object pooling:
- `AudioPool`: For tile sounds (81 potential simultaneous sources)
- `ParticleSystemPool`: For visual effects

### ScriptableObject Configuration
Data-driven design using ScriptableObjects:
- `WorldData`: World configuration and themes
- `TileData`: Tile appearance and behavior
- `PowerUpData`: Power-up configuration
- `AudioData`: Audio clip organization

## Development Roadmap

See the technical design plan for the complete 12-week development roadmap, including:
- Phase 1: Prototype MVP (Weeks 1-2)
- Phase 2: Core Systems (Weeks 3-4)
- Phase 3: Power-Ups (Week 5)
- Phase 4: Art/FX Integration (Weeks 6-7)
- Phase 5: Audio Integration (Week 8)
- Phase 6: Level Design Pipeline (Week 9)
- Phase 7: Polishing & Optimization (Weeks 10-11)
- Phase 8: Pre-Launch Checklist (Week 12)

## Code Conventions

- **Classes**: PascalCase (`GridManager`, `TileController`)
- **Methods**: PascalCase (`GenerateSequence()`, `ValidateInput()`)
- **Private fields**: camelCase with underscore (`_currentSequence`, `_isPlaying`)
- **Public properties**: PascalCase (`CurrentSequence`, `IsPlaying`)
- **Events**: PascalCase with "On" prefix (`OnTileActivated`, `OnSequenceComplete`)
- **ScriptableObjects**: PascalCase with "Data" suffix (`WorldData`, `PowerUpData`)

## Next Steps

1. **Create Unity Project**: Set up Unity 2022.3 LTS with URP
2. **Import Scripts**: Copy all scripts from `Assets/Scripts/` to your Unity project
3. **Create Prefabs**: Build Tile prefab and assign to GridManager
4. **Set Up Scenes**: Create and configure game scenes
5. **Configure ScriptableObjects**: Create data assets for worlds, tiles, audio
6. **Test Core Loop**: Verify grid generation, sequence playback, and input validation

## Notes

- All scripts are skeleton implementations with method signatures and basic structure
- Full logic implementation should be added based on specific gameplay requirements
- The codebase is designed to be modular and scalable
- Mobile performance optimizations are built into the architecture (object pooling, efficient lookups)

## Support

For detailed system documentation, see the technical design plan. Each system includes:
- Purpose and responsibilities
- Class relationships
- Event flow diagrams
- Integration points

