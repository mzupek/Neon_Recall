# Power-Up Reference Guide

Complete list of all power-ups in Neon Recall and how they function in the game.

---

## Power-Up Types

### 1. **Shield** (`ShieldPowerUp`)
**Type:** Defensive / Mistake Forgiveness  
**Duration:** Until used or expires  
**How it works:**
- Absorbs one mistake before deactivating
- When player taps the wrong tile, Shield prevents game over
- Can only absorb one mistake per activation
- After absorbing a hit, deactivates automatically
- **Use case:** Protection against accidental mistakes

**Game Context:**
- Activated before making a risky move
- Provides a safety net for difficult patterns
- One-time use per activation

---

### 2. **Rewind** (`RewindPowerUp`)
**Type:** Pattern Replay  
**Duration:** Instant (one-time use)  
**How it works:**
- Replays the entire current pattern sequence
- Calls `PatternManager.StartPatternPlayback()` to show pattern again
- Gives player another chance to see and memorize the pattern
- **Use case:** When you missed the pattern or need to see it again

**Game Context:**
- Useful when pattern was too fast or complex
- Can be used during input phase to refresh memory
- Doesn't affect current input progress

---

### 3. **Tempo Freeze** (`TempoFreezePowerUp`)
**Type:** Speed Reduction  
**Duration:** Until deactivated or expires  
**Speed Multiplier:** 0.5x (50% slower)  
**How it works:**
- Slows down pattern playback speed by 50%
- Makes sequences easier to follow and memorize
- Reduces `SequencePlayer` playback speed
- Restores original speed when deactivated
- **Use case:** When patterns are too fast to follow

**Game Context:**
- Best used during pattern playback phase
- Makes complex patterns more manageable
- Can be combined with other power-ups

---

### 4. **Second Chance** (`SecondChancePowerUp`)
**Type:** Mistake Forgiveness  
**Duration:** Until used or expires  
**How it works:**
- Forgives one mistake without ending the run
- When player taps wrong tile, Second Chance activates automatically
- Resets input index to allow retry
- Deactivates after use (one-time use per activation)
- **Use case:** Emergency mistake forgiveness

**Game Context:**
- Similar to Shield but integrated with PatternManager
- Automatically triggers on mistake
- Allows player to continue the round after error

---

### 5. **Recall Trace** (`RecallTracePowerUp`)
**Type:** Visual Assistance  
**Duration:** Until deactivated or expires  
**How it works:**
- Enables the path visualizer (connection lines between tiles)
- Shows visual connections during pattern playback
- Useful in Hard mode where path visualizer is disabled by default
- Can toggle on/off during activation
- **Use case:** Visual aid for complex patterns

**Game Context:**
- Hard mode players can enable visual assistance
- Makes it easier to see tile connections
- Restores previous state when deactivated

---

### 6. **Reveal** (`RevealPowerUp`) ⭐ NEW
**Type:** Pattern Replay  
**Duration:** Instant (one-time use)  
**How it works:**
- Replays the current pattern sequence
- Calls `PatternManager.StartPatternPlayback()` to show pattern again
- Similar to Rewind but with different name/icon
- **Use case:** See the pattern again when you need a refresher

**Game Context:**
- Alternative to Rewind power-up
- Useful during input phase to refresh memory
- One-time instant use

---

### 7. **Slow-Mo** (`SlowMoPowerUp`) ⭐ NEW
**Type:** Speed Reduction  
**Duration:** Current round only (auto-resets)  
**Speed Multiplier:** 0.6x (40% slower)  
**How it works:**
- Slows down playback speed by 40% (60% of original speed)
- Makes sequences easier to follow
- **Automatically resets at round completion** - subscribes to `OnRoundComplete` event
- Effect lasts for current round only
- **Use case:** Temporary speed reduction for difficult rounds

**Game Context:**
- Better than Tempo Freeze for temporary assistance
- Auto-resets so you don't forget to turn it off
- Perfect for "just get through this round" situations

---

### 8. **Skip** (`SkipPowerUp`) ⭐ NEW
**Type:** Round Completion  
**Duration:** Instant (one-time use)  
**How it works:**
- Completes the current round instantly
- Calls `PatternManager.SkipRound()` to trigger completion
- Advances progression normally (increments streak, adds score)
- Fires all completion events as if player completed it
- **Use case:** Skip a round you can't complete

**Game Context:**
- Emergency "get out of jail" card
- Useful when stuck on a difficult round
- Still counts as completion (score, streak, progression)

---

### 9. **Extra Life** (`ExtraLifePowerUp`) ⭐ NEW
**Type:** Mistake Forgiveness  
**Duration:** Until used or expires  
**How it works:**
- Forgives one mistake without ending the run
- Similar to Second Chance but can be reusable (if you have multiple)
- Resets input index to allow retry
- Deactivates after use (one-time use per activation)
- **Use case:** Mistake forgiveness (alternative to Second Chance)

**Game Context:**
- Same functionality as Second Chance
- Can be used if you have multiple in inventory
- Integrated with PatternManager mistake handling

---

### 10. **Undo** (`UndoPowerUp`) ⭐ NEW
**Type:** Input Reversal  
**Duration:** Instant (one-time use)  
**How it works:**
- Reverts the last input/tap
- Calls `InputManager.UndoLastInput()` which calls `PatternManager.UndoLastInput()`
- Decrements input index back one step
- Unlocks the step for retry
- **Use case:** Correct an accidental wrong tap immediately

**Game Context:**
- Use immediately after tapping wrong tile
- Only works if you've made at least one input
- Allows you to retry the step you just messed up

---

### 11. **Predict** (`PredictPowerUp`) ⭐ NEW
**Type:** Preview / Hint  
**Duration:** Instant (one-time use)  
**Preview Duration:** 2 seconds (configurable)  
**How it works:**
- Highlights the next tile in the pattern early
- Shows a preview of what tile comes next
- Read-only preview (doesn't mutate game state)
- Uses `SequencePlayer.PreviewNextTile()` to show highlight
- **Use case:** Get a hint about the next tile to tap

**Game Context:**
- Useful when you're unsure what comes next
- Shows preview for 2 seconds then auto-hides
- Doesn't affect pattern progression or input state

---

## Power-Up Categories

### **Mistake Forgiveness**
- **Shield** - Absorbs one mistake
- **Second Chance** - Forgives one mistake
- **Extra Life** - Forgives one mistake (reusable)

### **Pattern Replay**
- **Rewind** - Replays entire pattern
- **Reveal** - Replays entire pattern (alternative)

### **Speed Control**
- **Tempo Freeze** - 50% slower (until deactivated)
- **Slow-Mo** - 40% slower (auto-resets at round end)

### **Round Completion**
- **Skip** - Instantly completes current round

### **Input Assistance**
- **Undo** - Reverts last input
- **Predict** - Shows next tile preview

### **Visual Assistance**
- **Recall Trace** - Enables path visualizer

---

## Power-Up Usage Patterns

### **Defensive Play**
- Use **Shield** or **Extra Life** before difficult patterns
- Keep **Undo** ready for quick corrections
- Use **Slow-Mo** for complex rounds

### **Offensive Play**
- Use **Skip** to bypass difficult rounds
- Use **Reveal** to refresh memory during input
- Use **Predict** when unsure about next tile

### **Learning/Practice**
- Use **Tempo Freeze** or **Slow-Mo** to study patterns
- Use **Recall Trace** for visual learning
- Use **Reveal** to see patterns multiple times

---

## Power-Up Activation

**UI-Triggered Activation:**
- Power-ups can be activated via UI buttons
- `PowerUpManager.ActivatePowerUpByType(PowerUpType)` handles activation
- Checks cooldown and inventory before activating

**Cooldown System:**
- Each power-up type has a cooldown timer
- Default cooldown: 10 seconds (configurable)
- Cooldown prevents spam activation

**Inventory System:**
- Power-ups are tracked in inventory
- Each power-up type has a count
- Consumed when activated (if limited)

---

## Notes

- **Missing always causes game over** - Power-ups can forgive mistakes, but missing without a power-up ends the run
- **Streak persists on miss** - Even if you fail, your streak is preserved for Game Over display
- **Power-ups are ScriptableObjects** - Created as assets in Unity, not instantiated at runtime
- **Some power-ups are instant** - Reveal, Skip, Undo, Predict deactivate immediately after use
- **Some power-ups are duration-based** - Shield, Tempo Freeze, Slow-Mo, Recall Trace last until deactivated or expire

---

**Total Power-Ups:** 11  
**New in Phase 2:** 6 (Reveal, Slow-Mo, Skip, Extra Life, Undo, Predict)

