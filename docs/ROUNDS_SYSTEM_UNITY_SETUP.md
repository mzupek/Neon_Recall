# Rounds System Unity Setup Guide

This guide explains how to set up all Unity assets and GameObjects needed for the rounds system implementation.

## Prerequisites

All scripts have been created. You need to:
1. Create ScriptableObject assets
2. Create UI prefabs
3. Wire up references in Unity Inspector
4. Update existing DifficultyProfile assets

---

## Step 1: Create ScriptableObject Assets

### 1.1: Create RoundProgressionConfig Asset

1. In Unity Project window, navigate to `Assets/ScriptableObjects/Config/` (create folder if needed)
2. Right-click → **Create** → **Neon Recall** → **Config** → **Round Progression Config**
3. Name: `RoundProgressionConfig_Default`
4. Configure settings:
   ```
   Easy Depths Per Round: 4
   Normal Depths Per Round: 5
   Hard Depths Per Round: 6
   Power-Up Milestone Interval: 5
   Easy Bonus Interval: 3
   Normal Bonus Interval: 2
   Hard Bonus Interval: 1
   Default Rounds Per Level: 3
   Reset Streak Per Round: false (unchecked)
   ```

### 1.2: Create FrequentBonusConfig Asset

1. Navigate to `Assets/ScriptableObjects/Bonuses/` (create folder if needed)
2. Right-click → **Create** → **Neon Recall** → **Config** → **Frequent Bonus Config**
3. Name: `FrequentBonusConfig_Default`
4. Configure settings:
   ```
   Point Multiplier Chance: 0.4
   Extra Life Chance: 0.3
   Score Boost Chance: 0.3
   Point Multipliers: [2.0, 3.0] (array with 2 elements)
   Score Boost Amounts: [100, 250, 500] (array with 3 elements)
   ```

### 1.3: Update DifficultyProfile Assets

Update existing difficulty profile assets with recommended grid sizes:

**DifficultyProfile_Easy**:
- Grid Size: **4** (change from current value)

**DifficultyProfile_Normal**:
- Grid Size: **5** (change from current value)

**DifficultyProfile_Hard**:
- Grid Size: **6** (change from current value)

---

## Step 2: Create UI Prefabs

### 2.1: Create DepthMeter Prefab

1. In Unity Hierarchy, create new GameObject under Canvas HUD (or create standalone)
2. Name: `DepthMeter`
3. Add components:
   - **RectTransform** (already added)
   - **DepthMeterController** script
   - **CanvasGroup** (optional, for fade effects)

4. Create child structure:
   ```
   DepthMeter (GameObject)
   ├── Background (Image) - Optional dark background
   ├── DepthText (TextMeshProUGUI) - "Depth: 3/5"
   └── ProgressBar (GameObject)
       ├── Background (Image) - Empty bar background
       └── Fill (Image) - Filled bar
           - Image Type: Filled
           - Fill Method: Horizontal
           - Fill Amount: 0 (will be set by script)
   ```

5. Configure RectTransform:
   - Anchor: Top-Left or Top-Center
   - Position: Near existing depth/streak text in HUD
   - Size: 200x40 (adjustable)

6. Wire up references in DepthMeterController:
   - Depth Text: Assign `DepthText` TextMeshProUGUI
   - Progress Bar Fill: Assign `Fill` Image
   - Progress Bar Background: Assign `Background` Image (optional)

7. Save as prefab: `Assets/Prefabs/UI/DepthMeter.prefab`

### 2.2: Create RoundMeter Prefab

1. Create new GameObject: `RoundMeter`
2. Add components:
   - **RectTransform**
   - **RoundMeterController** script
   - **CanvasGroup** (optional)

3. Create child structure:
   ```
   RoundMeter (GameObject)
   ├── Background (Image) - Optional badge background
   ├── RoundText (TextMeshProUGUI) - "Round: 7"
   └── MilestoneIndicator (GameObject - optional)
       ├── ProgressBar (Image) - Shows progress to next milestone
       └── MilestoneText (TextMeshProUGUI) - "Next Power-Up: 3 rounds"
   ```

4. Configure RectTransform:
   - Anchor: Top-Right or Top-Center
   - Position: Near round counter in HUD
   - Size: 200x40 (adjustable)

5. Wire up references in RoundMeterController:
   - Round Text: Assign `RoundText` TextMeshProUGUI
   - Milestone Progress Bar: Assign `ProgressBar` Image (optional)
   - Milestone Text: Assign `MilestoneText` TextMeshProUGUI (optional)
   - Power-Up Milestone Interval: 5 (default, will be set from config)

6. Save as prefab: `Assets/Prefabs/UI/RoundMeter.prefab`

### 2.3: Create BonusParticleEffect Prefab

1. Create new GameObject: `BonusParticleEffect`
2. Add components:
   - **ParticleSystem**
   - **BonusParticleController** script

3. Create child for text:
   ```
   BonusParticleEffect (GameObject)
   ├── ParticleSystem (ParticleSystem component)
   └── BonusText (TextMeshProUGUI) - Position above particle system
   ```

4. Configure ParticleSystem:
   - Start Lifetime: 1.5
   - Start Speed: 5
   - Start Size: 0.5
   - Emission: Burst (50 particles on start)
   - Shape: Circle
   - Color over Lifetime: Gradient (gold/yellow)
   - Material: Use `BonusParticleMaterial` (create in Step 2.4)

5. Wire up references in BonusParticleController:
   - Particle System: Assign ParticleSystem component
   - Bonus Text: Assign `BonusText` TextMeshProUGUI
   - Target Position: Leave null (will use world offset)
   - World Offset: (0, 2, 0) - Position above board

6. Save as prefab: `Assets/Prefabs/FX/BonusParticleEffect.prefab`

### 2.4: Create BonusParticleMaterial

1. In Unity Project window, navigate to `Assets/Materials/`
2. Right-click → **Create** → **Material**
3. Name: `BonusParticleMaterial`
4. Configure:
   - Shader: Particles/Standard Unlit
   - Color: Gold/Yellow gradient (or use color picker)
   - Texture: Optional sparkle/star texture (if available)

---

## Step 3: Wire Up System References

### 3.1: Update EndlessArcadeMode GameObject

1. Find `EndlessArcadeMode` GameObject in scene
2. Select it
3. In Inspector, find **Round Progression Configuration** section
4. Assign `RoundProgressionConfig_Default` asset to **Round Progression Config** field

### 3.2: Update GuidedLevelMode GameObject

1. Find `GuidedLevelMode` GameObject in scene
2. Select it
3. In Inspector, find **Round Progression Configuration** section
4. Assign `RoundProgressionConfig_Default` asset to **Round Progression Config** field

### 3.3: Update PowerUpRewardSystem GameObject

1. Find `PowerUpRewardSystem` GameObject in scene
2. Select it
3. In Inspector, find **Configuration** section
4. Assign `RoundProgressionConfig_Default` asset to **Round Progression Config** field (new field)

### 3.4: Update RoundSystem Component (if exists in scene)

1. Find GameObject with `RoundSystem` component (or it will be auto-created)
2. In Inspector, assign:
   - **Config**: `RoundProgressionConfig_Default`
   - **Difficulty Profile**: Will be set automatically at runtime
   - **Bonus Config**: `FrequentBonusConfig_Default` (optional, can be set at runtime)

### 3.5: Update FrequentBonusSystem Component

1. Find or create `FrequentBonusSystem` GameObject
2. In Inspector, assign:
   - **Bonus Config**: `FrequentBonusConfig_Default`

### 3.6: Update HUDController

1. Find `HUDController` GameObject (usually on Canvas HUD)
2. In Inspector, find **Round System Meters** section
3. Assign:
   - **Depth Meter Controller**: Drag `DepthMeter` prefab instance from scene
   - **Round Meter Controller**: Drag `RoundMeter` prefab instance from scene

### 3.7: Add Meters to HUD Canvas

1. Find `Canvas HUD` in scene
2. Drag `DepthMeter.prefab` into Canvas HUD as child
3. Drag `RoundMeter.prefab` into Canvas HUD as child
4. Position meters near existing depth/streak text
5. Ensure meters are on correct Canvas layer (above board, below notifications)

---

## Step 4: Configure BonusParticleController

1. Find `BonusParticleEffect` prefab instance in scene (or create one)
2. Position it above the game board (or set Target Position in Inspector)
3. Configure World Offset: (0, 2, 0) or adjust as needed
4. Ensure it's on a Canvas with high sorting order (above game board)

---

## Step 5: Testing Checklist

After setup, test the following:

- [ ] RoundSystem initializes correctly in Endless Arcade mode
- [ ] RoundSystem initializes correctly in Level Progression mode
- [ ] Depth resets to 1 when round completes (Easy=4, Normal=5, Hard=6)
- [ ] Round counter increments correctly
- [ ] Depth meter shows correct progress (X/4, X/5, or X/6 based on difficulty)
- [ ] Round meter displays current round number
- [ ] Power-ups awarded every 5 rounds (configurable)
- [ ] Bonuses awarded at difficulty-based intervals
- [ ] Particle effects play for bonuses
- [ ] Meters animate on updates
- [ ] Level Progression mode: rounds count toward level goals
- [ ] Streak persists across rounds (only resets on failure)

---

## Troubleshooting

**RoundSystem not initializing:**
- Check that `RoundProgressionConfig` is assigned to `EndlessArcadeMode` and `GuidedLevelMode`
- Check console for initialization errors

**Depth not resetting:**
- Verify `RoundSystem` component exists and is initialized
- Check that `EventBus.OnDepthChanged` is being published
- Verify `RoundSystem.OnDepthChanged` is subscribed

**Meters not updating:**
- Check that `DepthMeterController` and `RoundMeterController` are assigned in `HUDController`
- Verify meters are active in scene
- Check console for event subscription errors

**Bonuses not awarding:**
- Verify `FrequentBonusConfig` is assigned to `FrequentBonusSystem`
- Check that `RoundSystem` has `Bonus Config` assigned
- Verify bonus intervals are correct in `RoundProgressionConfig`

**Power-ups not awarding at milestones:**
- Check that `RoundProgressionConfig` is assigned to `PowerUpRewardSystem`
- Verify `powerUpMilestoneInterval` is set correctly (default: 5)
- Check console for round milestone logs

