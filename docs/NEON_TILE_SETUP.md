# Neon Tile Board Setup Instructions

Complete setup guide for the neon rhythm-based Simon Says game system.

## 📋 Prerequisites

- Unity 6.3 LTS with URP 2D
- Universal Render Pipeline package installed
- 2D Renderer with Bloom enabled
- Addressables package installed (for tile prefab loading)
- Tile prefab with:
  - SpriteRenderer component
  - Freeform Light 2D child object
  - Collider2D component
  - Addressable asset reference

---

## 🎯 Step-by-Step Setup

### 1. Create the Game Scene

1. Create a new scene: `Assets/Scenes/Gameplay.unity`
2. Set up URP 2D Renderer:
   - Create a **Global Volume** GameObject
   - Add **Bloom** override
   - Enable Bloom and adjust intensity (recommended: 0.5-1.0)

### 2. Set Up Camera

1. Create a **Camera** GameObject (or use Main Camera)
2. Set **Projection** to **Orthographic**
3. Set **Size** to appropriate value (e.g., 10-15 depending on spacing)
4. Ensure camera can see the entire 9×9 grid

### 3. Create BeatSynchronizer

1. Create empty GameObject: `BeatSynchronizer`
2. Add component: `BeatSynchronizer` (from `NeonRecall.Game.Systems`)
3. Set **BPM** to desired value (default: 120)
4. Enable **Use Metronome** if you want automatic beat tracking

### 4. Create PatternManager

1. Create empty GameObject: `PatternManager`
2. Add component: `PatternManager` (from `NeonRecall.Game.Pattern`)
3. Set **Initial Pattern Length** (default: 3)
4. Set **Pattern Length Increment** (default: 1)

### 5. Create SequencePlayer

1. Create empty GameObject: `SequencePlayer`
2. Add component: `SequencePlayer` (from `NeonRecall.Game.Pattern`)
3. Assign **Beat Synchronizer** reference (drag BeatSynchronizer GameObject)
4. Set **Playback Speed** (default: 1.0)

### 6. Create InputManager

1. Create empty GameObject: `InputManager`
2. Add component: `InputManager` (from `NeonRecall.Game.Input`)
3. Assign **Main Camera** reference (or leave null to auto-find Camera.main)
4. Set **Tile Layer Mask** to the layer your tiles will be on

### 7. Create BoardSpawner

1. Create empty GameObject: `BoardSpawner`
2. Add component: `BoardSpawner` (from `NeonRecall.Game.Board`)
3. Set **Grid Size** to 9 (for 9×9 grid)
4. Set **Spacing** to desired tile spacing (default: 1.2)
5. Adjust **Grid Offset** if needed to center the board
6. **Assign Tile Prefab Reference** (see step 8)

### 8. Set Up Tile Prefab

#### Create Tile Prefab Structure:

```
Tile (GameObject)
├── SpriteRenderer (Component)
├── Collider2D (Component - BoxCollider2D recommended)
├── TileController (Component - will be added automatically)
├── TileAudio (Component)
├── TilePulse (Component)
└── Light2D (Child GameObject)
    └── Light2D (Component - Freeform Light 2D)
```

#### Steps:

1. Create a **Sprite** GameObject
2. Add **SpriteRenderer** component
3. Assign a neon-capable material (URP Lit material with emission)
4. Add **BoxCollider2D** component
5. Create child GameObject: `Light2D`
6. Add **Light2D** component to child
7. Set Light2D type to **Freeform**
8. Set Light2D **Intensity** to 1.0
9. Set Light2D **Falloff** to desired value (0.5-1.0)
10. Add **TileController** component to parent
11. Add **TileAudio** component to parent
12. Add **TilePulse** component to parent
13. In TileController, assign references:
    - Sprite Renderer (drag component)
    - Light 2D (drag child Light2D component)
    - Tile Audio (drag component)
    - Tile Pulse (drag component)

#### Make Prefab Addressable:

1. Select the Tile prefab
2. In Inspector, click **Addressable** checkbox
3. Set Addressable name (e.g., "TilePrefab")
4. Save prefab

#### Assign to BoardSpawner:

1. Select BoardSpawner GameObject
2. In Inspector, find **Tile Prefab Reference** field
3. Drag the Tile prefab from Project window
4. Unity will create an AssetReference automatically

---

## 🔧 Component Configuration

### TileController Configuration

- **Sprite Renderer**: Assigned automatically or drag reference
- **Light 2D**: Assign child Freeform Light 2D component
- **Tile Audio**: Assigned automatically or drag reference
- **Tile Pulse**: Assigned automatically or drag reference

### TileAudio Configuration

- **Audio Source**: Added automatically via RequireComponent
- **Volume**: Default 0.5 (adjust as needed)
- **Note Duration**: Default 0.2 seconds

**Note**: For best audio quality, assign a base audio clip (sine wave tone) to the AudioSource. The script will pitch-shift it. Alternatively, the script can generate tones programmatically.

### TilePulse Configuration

- **Light 2D**: Assigned automatically or drag reference
- **Sprite Renderer**: Optional, for scale punch effect
- **Pulse Duration**: Default 0.12 seconds
- **Max Intensity**: Default 3.0
- **Min Intensity**: Default 0.5
- **Use Scale Punch**: Enable for scale animation
- **Scale Punch Amount**: Default 0.15

### PatternManager Wiring

The PatternManager automatically finds:
- `SequencePlayer` (via FindObjectOfType)
- `InputManager` (via FindObjectOfType)

Or assign manually in Inspector:
- **Sequence Player**: Drag SequencePlayer GameObject
- **Input Manager**: Drag InputManager GameObject

### SequencePlayer Wiring

- **Beat Synchronizer**: Assign BeatSynchronizer GameObject
- **Playback Speed**: Default 1.0 (1.0 = normal speed)

### InputManager Configuration

- **Main Camera**: Leave null to auto-find Camera.main
- **Tile Layer Mask**: Set to layer containing tiles
- **Input Enabled**: Controlled by PatternManager automatically

**Layer Setup**:
1. Create a new Layer: "Tiles"
2. Assign all tile GameObjects to "Tiles" layer
3. Set InputManager's **Tile Layer Mask** to "Tiles" layer

---

## 🚀 Runtime Initialization Flow

### Automatic Initialization:

1. **BoardSpawner.Start()** → Spawns 9×9 grid
2. Each tile is initialized with:
   - Random Classic Neon Pack color
   - Unique musical pitch (C3 → F6)
   - Tile index (0-80)
3. Tiles are registered with **PatternManager**
4. Board is ready for gameplay

### Starting the Game:

Call `PatternManager.StartNewRound()` to begin:
- Generates initial pattern
- Plays pattern back via SequencePlayer
- Waits for player input
- Validates input
- Advances on success, resets on failure

---

## 🎨 Classic Neon Pack Colors

Colors are assigned randomly to tiles at runtime:

- **Electric Pink**: #FF00C8
- **Neon Blue**: #00E5FF
- **Acid Green**: #39FF14
- **Hot Purple**: #B200FF
- **Laser Yellow**: #F6FF00

Each tile gets one random color from this set.

---

## 🎵 Musical Pitch System

- **Range**: C3 (130.81 Hz) to F6 (1396.91 Hz)
- **Distribution**: Evenly distributed across 81 tiles
- **Tile 0**: C3 (lowest pitch)
- **Tile 80**: F6 (highest pitch)
- **Calculation**: Linear interpolation across frequency range

---

## 🎮 Input Detection

### Method: Collider + Raycast

1. Tiles have **Collider2D** components
2. **InputManager** uses **Physics2D.Raycast** from camera
3. Detects both **mouse clicks** (editor) and **touch input** (mobile)
4. On tap:
   - Tile plays pulse animation
   - Tile plays note
   - Input is reported to PatternManager

### Layer Setup:

1. Create "Tiles" layer
2. Assign all tiles to this layer
3. Set InputManager's **Tile Layer Mask** to "Tiles"

---

## ⚙️ Beat Synchronization

### BeatSynchronizer Setup:

1. **BPM**: Set desired beats per minute (default: 120)
2. **Use Metronome**: Enable for automatic beat tracking
3. **Beat Interval**: Calculated automatically (60 / BPM)

### SequencePlayer Integration:

- SequencePlayer uses BeatSynchronizer's **BeatInterval** for timing
- Each tile in sequence plays at beat intervals
- Playback speed multiplier affects timing

---

## 🔄 Game Flow

1. **Board Spawns** → 81 tiles created with colors and pitches
2. **Pattern Generated** → Random sequence of tile indices
3. **Pattern Playback** → SequencePlayer plays tiles with rhythm
4. **Input Waiting** → Player must repeat the pattern
5. **Validation** → Each input compared to expected sequence
6. **Success** → Next round, pattern length increases
7. **Failure** → Game resets

---

## 🐛 Troubleshooting

### Tiles Not Spawning:

- Check Tile Prefab Reference is assigned in BoardSpawner
- Verify prefab is marked as Addressable
- Check Addressables Groups are set up correctly

### No Audio:

- Ensure AudioSource component exists on tiles
- Check TileAudio component is attached
- Verify AudioSource has a clip assigned (or script will generate one)

### No Light Pulse:

- Verify Freeform Light 2D component exists
- Check TilePulse component is attached
- Ensure Light2D reference is assigned in TileController

### Input Not Working:

- Verify Collider2D exists on tiles
- Check Tile Layer Mask is set correctly
- Ensure InputManager's Input Enabled is true during input phase

### Pattern Not Playing:

- Verify SequencePlayer reference in PatternManager
- Check BeatSynchronizer is assigned to SequencePlayer
- Ensure tiles are registered with PatternManager

---

## 📝 Example Scene Hierarchy

```
Gameplay Scene
├── Main Camera
├── Global Volume (Bloom enabled)
├── BeatSynchronizer
├── PatternManager
├── SequencePlayer
├── InputManager
└── BoardSpawner
    └── (81 Tile instances spawned at runtime)
```

---

## 🎯 Quick Start Checklist

- [ ] URP 2D Renderer with Bloom enabled
- [ ] Camera set to Orthographic
- [ ] BeatSynchronizer created and configured
- [ ] PatternManager created
- [ ] SequencePlayer created and wired to BeatSynchronizer
- [ ] InputManager created with correct Layer Mask
- [ ] BoardSpawner created
- [ ] Tile prefab created with all components
- [ ] Tile prefab marked as Addressable
- [ ] Tile prefab reference assigned to BoardSpawner
- [ ] "Tiles" layer created and assigned to tiles
- [ ] All component references assigned

Once complete, press Play and the board will spawn automatically!

