# Power-Up Collection System Setup Guide

Quick setup guide for the power-up collection system to enable testing during Unity setup.

---

## Quick Setup (5 Minutes)

### 1. Create Default Reward Config Asset

**Steps:**
1. In Unity Project window, navigate to `Assets/ScriptableObjects/PowerUps/`
2. Right-click → Create → Neon Recall → PowerUps → Power Up Reward Config
3. Name: `PowerUpRewardConfig_Default.asset`
4. Configure the asset:

**Milestone Rewards:**
- Click "+" to add milestones:
  - **Milestone 1:** Depth = 5, PowerUpType = Reveal
  - **Milestone 2:** Depth = 10, PowerUpType = SlowMo
  - **Milestone 3:** Depth = 15, PowerUpType = Skip
  - **Milestone 4:** Depth = 20, PowerUpType = ExtraLife
  - **Milestone 5:** Depth = 25, PowerUpType = Undo
  - **Milestone 6:** Depth = 30, PowerUpType = Predict

**Level Completion Rewards:**
- Leave empty for now (or add specific level rewards)
- **Level Completion Reward Chance:** 0.1 (10% chance for random power-up)

**Round Completion Rewards:**
- **Round Completion Reward Chance:** 0.05 (5% chance)

**Visual Pickup Spawning:**
- **Visual Pickup Spawn Chance:** 0.03 (3% chance)
- **Max Concurrent Pickups:** 1
- **Pickup Lifetime:** 10 seconds

**Random Reward Pool:**
- Add power-up types: Reveal, SlowMo, Skip, ExtraLife, Undo, Predict
- (Only unlocked power-ups will be selected from this pool)

---

### 2. Add PowerUpRewardSystem to Scene

**Steps:**
1. In Gameplay scene, create empty GameObject: "PowerUpRewardSystem"
2. Add `PowerUpRewardSystem` component
3. Configure Inspector:
   - **Reward Config:** Drag `PowerUpRewardConfig_Default.asset`
   - **Power Up Manager:** Drag PowerUpManager GameObject (auto-finds if not assigned)
   - **Progression Manager:** Drag ProgressionManager GameObject (auto-finds if not assigned)

---

### 3. Add PowerUpSpawner to Scene

**Steps:**
1. Create empty GameObject: "PowerUpSpawner"
2. Add `PowerUpSpawner` component
3. Configure Inspector:
   - **Reward Config:** Drag `PowerUpRewardConfig_Default.asset`
   - **Pickup Prefab:** (Create this next - see step 4)
   - **Spawn Offset:** (0, 0, 0) - Adjust if needed

---

### 4. Create Power-Up Pickup Prefab

**Steps:**
1. Create empty GameObject: "PowerUpPickup"
2. Add components:
   - `SpriteRenderer` - For visual icon
   - `CircleCollider2D` - Set as Trigger, Radius = 0.5
   - `PowerUpPickup` component
3. Configure `PowerUpPickup` component:
   - **Power Up Type:** Reveal (default, will be set at spawn)
   - **Power Up Icon:** (Leave null - will be set at spawn)
   - **Rotation Speed:** 90 (degrees per second)
   - **Pulse Speed:** 2 (pulses per second)
   - **Pulse Scale:** 1.2
   - **Collection Radius:** 0.5
   - **Auto Collect On Proximity:** false (tap to collect)
4. Make prefab: Drag to `Assets/Prefabs/PowerUps/PowerUpPickup.prefab`
5. Assign prefab to `PowerUpSpawner.Pickup Prefab` field

---

### 5. Add Reward Notification UI

**Steps:**
1. Create UI Canvas (if not exists): Right-click → UI → Canvas
2. Create Panel: Right-click Canvas → UI → Panel
3. Name: "PowerUpRewardNotification"
4. Add components:
   - `PowerUpRewardNotification` component
   - `CanvasGroup` component (for fade animations)
5. Add child UI elements:
   - **Image** (for power-up icon): Name = "PowerUpIcon"
   - **TextMeshProUGUI** (for power-up name): Name = "PowerUpNameText"
   - **TextMeshProUGUI** (for message): Name = "MessageText"
6. Configure `PowerUpRewardNotification` component:
   - **Notification Panel:** Drag the Panel GameObject
   - **Power Up Icon:** Drag PowerUpIcon Image
   - **Power Up Name Text:** Drag PowerUpNameText
   - **Message Text:** Drag MessageText
   - **Display Duration:** 2.5 seconds
   - **Fade In Duration:** 0.3 seconds
   - **Fade Out Duration:** 0.3 seconds

---

## Testing the System

### Test Milestone Rewards:
1. Start game in Endless Arcade mode
2. Play to depth 5 → Should unlock and reward Reveal power-up
3. Check inventory → Reveal count should be 1
4. Play to depth 10 → Should unlock and reward SlowMo power-up
5. Check UI → Power-up buttons should show correct counts

### Test Level Completion Rewards:
1. Start Guided Level Progression mode
2. Complete a level → 10% chance to reward random power-up
3. Check notification → Should show "Power-Up Collected!" if reward given

### Test Round Completion Rewards:
1. Complete any round → 5% chance to reward random power-up
2. Check notification → Should show "Power-Up Collected!" if reward given

### Test Visual Pickups:
1. Complete a round → 3% chance to spawn visual pickup
2. Tap the pickup → Should add to inventory
3. Wait 10 seconds → Pickup should despawn if not collected

---

## Default Configuration Summary

**Milestone Rewards (Unlock + Reward):**
- Depth 5 → Reveal
- Depth 10 → SlowMo
- Depth 15 → Skip
- Depth 20 → ExtraLife
- Depth 25 → Undo
- Depth 30 → Predict

**Level Completion:**
- 10% chance → Random power-up from unlocked pool

**Round Completion:**
- 5% chance → Random power-up from unlocked pool

**Visual Pickups:**
- 3% chance after round → Spawn pickup on random tile
- Tap to collect → Adds to inventory
- Despawns after 10 seconds if not collected

---

## Troubleshooting

**Power-ups not unlocking:**
- Check `PowerUpRewardSystem` has `Reward Config` assigned
- Check `ProgressionManager` exists in scene
- Check milestone depths are correct (5, 10, 15, etc.)

**Visual pickups not spawning:**
- Check `PowerUpSpawner` has `Pickup Prefab` assigned
- Check `Reward Config` has `Visual Pickup Spawn Chance` > 0
- Check `PatternManager` exists (needed for tile positions)

**Notifications not showing:**
- Check `PowerUpRewardNotification` has UI references assigned
- Check `PowerUpRewardSystem` exists in scene
- Check notification panel is on correct Canvas (above game elements)

**Pickups not collectible:**
- Check `PowerUpPickup` has `CircleCollider2D` (set as Trigger)
- Check `InputManager` exists (handles tap detection)
- Check pickup is on correct layer (same as tiles)

---

**See Also:**
- `POWER_UP_COLLECTION_GUIDE.md` - Detailed collection mechanics
- `POWER_UP_ACTIVATION_GUIDE.md` - How to activate power-ups
- `PHASE_2_ASSET_SETUP_GUIDE.md` - Complete Phase 2 setup

