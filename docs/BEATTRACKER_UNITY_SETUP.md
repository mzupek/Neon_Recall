# BeatTracker Unity Setup Guide

> Deprecated (Phase 1 pivot): Beat sync systems were removed in the deterministic arcade refactor.  
> This document is kept for historical reference only and should not be used for current setup.

This guide covers all Unity Editor setup steps needed to integrate the DSP-locked BeatTracker system.

---

## Prerequisites

- All scripts have been created (BeatTracker.cs, updated AudioManager.cs, etc.)
- Gameplay scene is open
- MusicTrackConfig assets exist and are configured

---

## Step 1: Verify AudioManager Setup

### 1.1: Locate AudioManager GameObject

1. In Unity Hierarchy, find the `AudioManager` GameObject (usually in root or under a "Managers" parent)
2. If it doesn't exist, create it:
   - Right-click in Hierarchy → **Create Empty**
   - Name: `AudioManager`
   - Add Component → **Audio Manager** script

### 1.2: Verify AudioManager Configuration

1. Select `AudioManager` GameObject
2. In Inspector, verify:
   - **Default Gameplay Music**: Assigned to a `MusicTrackConfig` asset
   - **Menu Music Config**: Assigned to a `MusicTrackConfig` asset (optional)
   - **Background Volume**: Set to desired level (0.5 default)
   - **Music Source**: Auto-created (should show "MusicSource" child GameObject)

**Note:** No changes needed here - AudioManager will automatically use `PlayScheduled()` after code update.

---

## Step 2: Create BeatTracker GameObject

### 2.1: Create BeatTracker GameObject

1. In Unity Hierarchy, right-click → **Create Empty**
2. Name: `BeatTracker`
3. Add Component → **Beat Tracker** script

### 2.2: Verify BeatTracker Setup

The BeatTracker is designed to work automatically - no configuration needed:

1. Select `BeatTracker` GameObject
2. In Inspector, verify the **Beat Tracker** component is attached
3. No fields need to be configured - BeatTracker initializes automatically when music starts

**Note:** BeatTracker has no Inspector fields. It will automatically initialize when `AudioManager.PlayBackgroundMusic()` is called and music is scheduled via `PlayScheduled()`.

---

## Step 3: Update BeatSynchronizer (If Exists in Scene)

### 3.1: Locate BeatSynchronizer

1. Find `BeatSynchronizer` GameObject in Hierarchy (may be on same GameObject as AudioManager or separate)
2. If it doesn't exist, create it:
   - Right-click → **Create Empty**
   - Name: `BeatSynchronizer`
   - Add Component → **Beat Synchronizer** script

### 3.2: Wire BeatTracker Reference

1. Select `BeatSynchronizer` GameObject
2. In Inspector, find **Beat Tracker** field
3. Drag `BeatTracker` GameObject from Hierarchy into this field

**Alternative:** Leave as None - BeatSynchronizer will auto-find BeatTracker if not assigned.

### 3.3: Verify BeatSynchronizer Settings

1. In Inspector, verify:
   - **BPM**: Will be set automatically when music starts (no manual input needed)
   - **Use Metronome**: Checked (default)
   - **Music Source**: Will be set automatically by AudioManager

---

## Step 4: Update SequencePlayer References

### 4.1: Locate SequencePlayer

1. Find `SequencePlayer` GameObject in Hierarchy (usually on same GameObject as PatternManager)
2. If not found, search for GameObject with **Sequence Player** component

### 4.2: Verify SequencePlayer Configuration

1. Select `SequencePlayer` GameObject
2. In Inspector, verify:
   - **Beat Synchronizer**: Assigned to `BeatSynchronizer` GameObject
   - **Visuals Controller**: Assigned to BoardVisualsController
   - **Pattern Audio Controller**: Assigned (if using pattern audio)
   - **Beat Sync Mode**: Set to desired mode (Beats1And3, EveryBeat, etc.)

**Note:** No new fields needed - SequencePlayer will automatically use BeatTracker via BeatSynchronizer.

---

## Step 5: Setup BeatTrackerDebug (Optional - For Verification)

### 5.1: Create Debug Display GameObject

1. In Unity Hierarchy, find **Canvas HUD** (or main UI Canvas)
2. Right-click on Canvas → **UI** → **Text - TextMeshPro** (or **Text** if TMP not available)
3. Name: `BeatTrackerDebugText`

### 5.2: Configure Debug Text

1. Select `BeatTrackerDebugText`
2. In Inspector:
   - **Anchor**: Top-Left or Top-Right
   - **Position**: (50, -50, 0) or similar corner position
   - **Font Size**: 14-16
   - **Color**: White or bright color for visibility
   - **Alignment**: Left (or Right if top-right)

### 5.3: Add BeatTrackerDebug Component

1. Select `BeatTracker` GameObject (or create new GameObject for debug)
2. Add Component → **Beat Tracker Debug** script
3. In Inspector, configure:
   - **Debug Text**: Drag `BeatTrackerDebugText` from Hierarchy (leave null to use OnGUI instead)
   - **Update Interval**: 0.1 (updates 10 times per second)
   - **Show DSP Time**: Checked (for verification)
   - **Show Beat Progress**: Checked (for verification)
   - **Use OnGUI**: Checked (only if Debug Text is null - enables OnGUI display)

**Note:** The BeatTrackerDebug component automatically displays beat information when active. To disable debug display, simply disable or remove the BeatTrackerDebug component before shipping.

---

## Step 6: Verify MusicTrackConfig Assets

### 6.1: Check MusicTrackConfig Settings

1. In Project window, navigate to `Assets/ScriptableObjects/MusicConfigs/` (or wherever MusicTrackConfig assets are stored)
2. Select your gameplay music config (e.g., `MusicTrackConfig_default`)
3. In Inspector, verify:
   - **Music Clip**: Assigned to audio file
   - **Original BPM**: Set correctly (e.g., 120)
   - **Time Signature Numerator**: 4 (for 4/4 time)
   - **Time Signature Denominator**: 4
   - **Subdivisions Per Beat**: 16 (or desired value)
   - **Beat Offset Seconds**: 0 (adjust if beats don't align)

**Note:** Beat offset may need calibration - use existing Beat Sync Tool if available.

---

## Step 7: Testing Checklist

After setup, test the following in Play Mode:

### 7.1: Music Playback

- [ ] Music starts playing when game begins
- [ ] Music loops correctly
- [ ] No audio glitches or stuttering

### 7.2: Beat Tracking

- [ ] BeatTrackerDebug shows current beat incrementing
- [ ] Beat progress cycles smoothly (0.0 → 1.0)
- [ ] Song time increments correctly
- [ ] DSP time shows accurate values

### 7.3: Pattern Playback

- [ ] Patterns play tiles exactly on beats (visual confirmation)
- [ ] Pattern timing matches music rhythm
- [ ] No drift over multiple pattern loops
- [ ] Pattern completion events fire correctly

### 7.4: Game Loop

- [ ] Pattern generation works (patterns are created)
- [ ] Input phase starts after pattern playback
- [ ] Player can tap tiles correctly
- [ ] Round advancement works
- [ ] No regressions in existing gameplay

### 7.5: Visual Verification

- [ ] Tile pulses align with music beats
- [ ] Dimming/restoration effects timing preserved
- [ ] Highlight animations work correctly
- [ ] No visual stuttering or frame drops

---

## Step 8: Rollback Configuration (If Needed)

### 8.1: Enable Feature Flag

If timing issues occur, you can disable DSP-locked timing:

1. Select `BeatSynchronizer` GameObject
2. In Inspector, find **Use DSP Locked Timing** checkbox
3. **Uncheck** to revert to old timing system
4. Test to confirm old behavior restored

**Note:** This flag allows switching between systems without code changes.

---

## Troubleshooting

### Music Doesn't Start

**Symptoms:** No music plays when game starts

**Solutions:**
- Check AudioManager has MusicTrackConfig assigned
- Verify MusicSource AudioSource exists (auto-created)
- Check AudioSource volume > 0
- Verify music clip is assigned in MusicTrackConfig

### BeatTracker Not Initializing

**Symptoms:** BeatTrackerDebug shows "Not Initialized" or beat stays at 0

**Solutions:**
- Check BeatTracker GameObject exists in scene
- Verify AudioManager is playing music
- Check console for BeatTracker initialization errors
- Ensure BeatTracker can find AudioManager (auto-find should work)

### Patterns Don't Align with Music

**Symptoms:** Tiles play off-beat or drift over time

**Solutions:**
- Verify MusicTrackConfig BPM matches actual music tempo
- Check Beat Offset Seconds in MusicTrackConfig (may need calibration)
- Verify BeatTracker is initialized (check debug display)
- Check console for timing calculation errors

### Game Loop Broken

**Symptoms:** Patterns don't advance, input doesn't work, game freezes

**Solutions:**
- Verify SequencePlayer still has BeatSynchronizer reference
- Check PatternManager state machine (should be unchanged)
- Verify no coroutine errors in console
- Disable DSP timing temporarily to isolate issue

### Performance Issues

**Symptoms:** Frame drops, stuttering, audio glitches

**Solutions:**
- Check BeatTracker update frequency (should be minimal)
- Verify no excessive logging in console
- Disable BeatTrackerDebug if enabled
- Check AudioSource settings (no excessive quality settings)

---

## Unity Inspector Reference

### BeatTracker Component Fields

**Note:** BeatTracker has no Inspector fields - it's a pure service class that initializes automatically when music starts. The component only needs to exist in the scene.

### BeatSynchronizer Component Fields

| Field | Type | Description | Default |
|-------|------|-------------|---------|
| Beat Tracker | BeatTracker | Reference to BeatTracker (auto-find if null) | null |
| Use DSP Locked Timing | bool | Enable DSP-locked timing (disable to rollback) | true |
| BPM | float | Current BPM (set automatically) | 120 |
| Use Metronome | bool | Enable beat events | true |
| Music Source | AudioSource | Music AudioSource (set automatically) | null |

### BeatTrackerDebug Component Fields

| Field | Type | Description | Default |
|-------|------|-------------|---------|
| Debug Text | TextMeshProUGUI | UI Text to display beat info (null = use OnGUI) | null |
| Update Interval | float | Seconds between display updates | 0.1 |
| Show DSP Time | bool | Display DSP time in debug text | true |
| Show Beat Progress | bool | Display beat progress (0-1) | true |
| Use OnGUI | bool | Enable OnGUI display when Debug Text is null | true |

---

## Next Steps

After Unity setup is complete:

1. **Test in Play Mode** - Verify all checklist items pass
2. **Calibrate Beat Offset** - Use Beat Sync Tool if beats don't align
3. **Disable Debug Display** - Remove or disable BeatTrackerDebug component before shipping
4. **Document Any Issues** - Note any Unity-specific configuration needed

---

## Notes

- BeatTracker is designed to work automatically - minimal Unity setup required
- BeatTracker has no Inspector fields - it initializes automatically when music starts
- Most references are auto-found (AudioManager, BeatSynchronizer, etc.)
- BeatTrackerDebug component is optional and should be removed/disabled before shipping
- Rollback is available via feature flag if issues occur
