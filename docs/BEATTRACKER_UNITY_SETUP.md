# Beat Sync System - Unity Setup Guide

## Overview

Neon Recall now features a fully restored beat-synchronized gameplay system. This guide explains how the beat sync works, how to configure it, and how to tune it for your music tracks.

## System Architecture

### Core Components

1. **BeatClock** (`Assets/Scripts/Game/Rhythm/BeatClock.cs`)
   - DSP-locked beat tracking using `AudioSettings.dspTime`
   - Provides sample-accurate beat timing
   - Fires events on beats and downbeats
   - Calculates distance to nearest beat for timing grading

2. **AudioManager** (`Assets/Scripts/Game/Audio/AudioManager.cs`)
   - Integrates BeatClock with music playback
   - Uses `AudioSource.PlayScheduled()` for synchronized starts
   - Auto-creates BeatClock if not assigned

3. **SequencePlayer** (`Assets/Scripts/Game/Pattern/SequencePlayer.cs`)
   - Beat-locked playback mode
   - Beat subdivision support (whole beats, half beats, quarter beats)
   - Falls back to fixed timing if beat sync unavailable

4. **InputManager** (`Assets/Scripts/Game/Input/InputManager.cs`)
   - Calculates timing grade for each tap (Perfect/Great/Off)
   - Tracks perfect streak for locked-in combo
   - Applies calibration offset

5. **ScoringSystem** (`Assets/Scripts/Scoring/ScoringSystem.cs`)
   - Applies timing multipliers to score
   - Perfect streak bonus (locked-in)
   - Records timing distribution

## Configuration

### Music Track Config

Each music track needs BPM and first-beat offset configured:

**File:** `Assets/ScriptableObjects/MusicConfigs/MusicTrackConfig_*.asset`

Key fields:
- **bpm**: Tempo in beats per minute (60-240)
- **firstBeatOffset**: Time in seconds to first beat (negative = beat comes before music start)

**How to find BPM:**
1. Use a tempo detection tool (e.g., Sonic Visualizer, Audacity with Beat Finder)
2. Tap along with the music in a BPM counter
3. Check the music production notes if available

**How to find first-beat offset:**
1. In Unity, play the music and watch the beat clock log
2. Adjust offset in inspector until visual feedback aligns with music
3. Negative offset means the beat grid starts before the audio (common for tracks with intro)

**Example:**
```yaml
musicClip: {fileID: 8300000, guid: b78096eee315545f9b49ea9948930b7e, type: 3}
trackName: Neon Arcade
bpm: 120
firstBeatOffset: 0
```

### Beat Timing Config

Global timing windows and scoring:

**File:** `Assets/ScriptableObjects/Config/BeatTimingConfig_Default.asset`

Key fields:
- **perfectWindow**: Perfect window in seconds (default ±0.06s / ±60ms)
- **greatWindow**: Great window in seconds (default ±0.12s / ±120ms)
- **perfectMultiplier**: Score multiplier for Perfect (default 1.5x)
- **greatMultiplier**: Score multiplier for Great (default 1.2x)
- **offMultiplier**: Score multiplier for Off (default 1.0x, no bonus)
- **perfectStreakThreshold**: Perfects needed for locked-in (default 5)
- **lockedInMultiplier**: Bonus when locked-in (default 2.0x)
- **easyRelaxation**: Easy mode window multiplier (default 1.5x)
- **hardStrictness**: Hard mode window multiplier (default 0.75x)
- **globalLatencyOffset**: Audio calibration offset in seconds

### Difficulty Profiles

Per-difficulty timing adjustments:

The system uses `DifficultyProfile.scoreMultiplier` as a proxy for difficulty:
- **Easy** (scoreMultiplier ≤ 0.9): Windows multiplied by `easyRelaxation` (1.5x = 50% more lenient)
- **Normal** (scoreMultiplier ~1.0): Windows unchanged
- **Hard** (scoreMultiplier ≥ 1.5): Windows multiplied by `hardStrictness` (0.75x = 25% stricter)

## Scene Setup

### Required Components

**Gameplay.unity** hierarchy:

```
GameManager
├── AudioManager (should auto-create BeatClock child)
├── PatternManager
│   └── SequencePlayer (enable "Use Beat Sync", set "Beat Subdivision")
└── InputManager (assign BeatTimingConfig, will be set by GameModeController)

HUD
├── TimingFeedbackUI (optional, for Perfect/Great pop-ups)
└── BeatPulseVisualizer (optional, for visual beat pulse)
```

### AudioManager Inspector

- **Beat Synchronization > Beat Clock**: Auto-created if null
- **Background Music > Default Gameplay Music**: Assign MusicTrackConfig

### SequencePlayer Inspector

- **Playback Mode > Use Beat Sync**: Enable for beat-locked playback
- **Playback Mode > Beat Subdivision**: 
  - 1 = whole beats (Easy)
  - 2 = half beats (Normal)
  - 4 = quarter beats (Hard)
- **Fixed Timing**: Fallback parameters when beat sync disabled

### InputManager Inspector

- **Timing > Timing Config**: Assign BeatTimingConfig_Default
- **Timing > Current Difficulty**: Set by GameModeController at runtime

### GameModeController

Ensure it sets InputManager's difficulty and timing config during run start.

## Testing & Tuning

### Step 1: Verify Beat Alignment

1. Play in editor with beat sync enabled
2. Watch console logs: `[BeatClock] Beat X at DSP time...`
3. Listen for visual pulses and metronome (if enabled)
4. If beats drift or feel off, adjust `firstBeatOffset` in MusicTrackConfig

### Step 2: Tune Timing Windows

1. Play with Perfect/Great feedback enabled
2. If feedback feels too strict/lenient, adjust windows in BeatTimingConfig
3. Test across Easy/Normal/Hard difficulties

### Step 3: Calibration Offset

**For audio latency compensation:**

1. Add a calibration screen to your menu (future feature)
2. User taps along with a metronome
3. Calculate average offset and save to `PlayerPrefs["AudioLatencyOffset"]`
4. InputManager loads this on Awake and applies to timing calculations

**Manual calibration for testing:**
- Set `BeatTimingConfig.globalLatencyOffset` in inspector
- Positive = delay (compensate for late audio)
- Negative = advance (compensate for early audio)

## Beat Subdivision for Difficulty

Use beat subdivision to scale difficulty without changing BPM:

- **Easy**: Subdivision = 1 (one tile per beat, slow pace)
- **Normal**: Subdivision = 2 (one tile per half beat)
- **Hard**: Subdivision = 4 (one tile per quarter beat, double-time feel)

This keeps the beat pulse consistent while varying pattern density.

## Scoring Formula

```
patternScore = (baseScore + depthBonus) 
             × streakMultiplier 
             × difficultyMultiplier 
             × averageTimingMultiplier 
             × lockedInBonus 
             × arcadeScaleMultiplier
```

Where:
- **averageTimingMultiplier** = average of all tap timing multipliers (Perfect 1.5x, Great 1.2x, Off 1.0x)
- **lockedInBonus** = 2.0x if all taps are Perfect and streak ≥ perfectStreakThreshold (5), else 1.0x

**Example:**
- 5 taps: 3 Perfect, 2 Great
- Average timing = (1.5+1.5+1.5+1.2+1.2)/5 = 1.38x
- If streak ≥ 5 but not all Perfect: no locked-in bonus
- Final multiplier = 1.38x

## UI Feedback

### TimingFeedbackUI

Displays "PERFECT" or "GREAT" pop-up above tapped tile:
- Gold text for Perfect
- Green text for Great
- Off-beat gives no feedback (to avoid clutter)

Add to HUD canvas, assign TextMeshProUGUI and CanvasGroup.

### BeatPulseVisualizer

Subtly pulses board scale and HUD alpha on beats/downbeats:
- Assign HUD CanvasGroup and board Transform
- Toggle `Pulse On All Beats` or `Pulse On Downbeats`
- Optional metronome click sound

## Debugging

### Console Logs

Enable debug logs in:
- `BeatClock._showDebugLogs`: Beat timing and events
- `InputManager`: Timing grade calculations and perfect streak

### Common Issues

**Music and beats drift apart:**
- BPM is incorrect → Use tempo detection tool
- Music has tempo changes → Beat sync doesn't support variable tempo yet

**Timing feels off:**
- Adjust `globalLatencyOffset` in BeatTimingConfig
- Check audio driver latency (lower buffer size if possible)
- Verify device audio latency (iOS/Android may need calibration)

**All taps graded as Off:**
- BeatClock not running → Check AudioManager logs
- Beat subdivision too high → Reduce to 1 or 2
- Music not scheduled correctly → Verify `PlayScheduled` called

**Playback stutters or feels jerky:**
- DSP timing issue → Check Unity audio settings
- Beat subdivision sync issue → Fall back to fixed timing

## Migration from Fixed Timing

If you have existing fixed-time sequences:

1. Leave `SequencePlayer.useBeatSync = false` for legacy levels
2. Create new beat-sync levels with `useBeatSync = true`
3. Test side-by-side to verify beat-locked playback works
4. Gradually migrate as you tune BPM and offsets

## Future Enhancements

- **Tempo detection:** Auto-detect BPM from music files
- **Dynamic timing windows:** Tighten windows as player improves
- **Visual beat indicator:** On-screen metronome or beat bar
- **Calibration screen:** In-game audio latency calibration
- **Variable BPM:** Support tempo changes within tracks
- **Polyrhythmic patterns:** Multiple simultaneous subdivisions

## Reference: Pivot History

**August 2024:** Beat sync was removed during "deterministic pivot" (see `.cursor/plans/neon_recall_pivot_ae53dc4b.plan.md`)

**October 2024:** Beat sync fully restored with improved DSP-locked timing, timing-based scoring, and difficulty-scaled windows.

Old pre-pivot code was recovered from commit `4f16304` and rewritten for robustness.
