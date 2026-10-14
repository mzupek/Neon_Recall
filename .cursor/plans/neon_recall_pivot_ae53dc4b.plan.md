---
name: Neon Recall Pivot
overview: "Pivot from rhythm-memory experiment to deterministic pattern-recognition arcade framework. Preserve world→level→round→sequence→meter progression and narrative wrappers; simplify interaction only. Remove beat sync entirely; park power-ups via flags; 3×3 masked board for testing with expandable BoardDefinition."
status: SUPERSEDED - Beat sync fully restored in October 2024 (see docs/BEATTRACKER_UNITY_SETUP.md)
todos:
  - id: phase1-beat-removal
    content: "Phase 1: Delete beat sync stack; refactor SequencePlayer, PatternManager, AudioManager, CountdownController to timer-only playback"
    status: pending
  - id: phase1-audio-visual
    content: "Phase 1: Remove per-tile SFX playback; simplify tile colors; set all DifficultyProfiles to gridSize 3"
    status: pending
  - id: phase1-feature-flags
    content: "Phase 1: Add GameplayFeatureFlags SO; gate PowerUpManager, bonuses, forgiveness; hide power-up UI in Gameplay.unity"
    status: pending
  - id: phase1-unity
    content: "Phase 1 Unity: Delete beat GameObjects, tune SequencePlayer timings, disable TileAudio on prefab, smoke test loop"
    status: pending
  - id: phase2-board-definition
    content: "Phase 2: Implement BoardDefinition + masked 3x3 spawn in BoardSpawner; create layout preset assets"
    status: pending
  - id: phase2-sequence-library
    content: "Phase 2: Implement PatternSequenceSet/Library; replace Random.Range in PatternManager; wire LevelConfig + arcade packs"
    status: pending
  - id: phase2-unity
    content: "Phase 2 Unity: Author tutorial/easy sequence packs; assign to LevelConfig_01; validate inactive tiles per layout"
    status: pending
  - id: phase3-meter-modes
    content: "Phase 3: Add MeterConfig, RunMeterController, Charge/Drain modes; extend GuidedLevelMode goals"
    status: pending
  - id: phase3-unity
    content: "Phase 3 Unity: Meter HUD prefab, test Charge/Drain configs, theme labels per world wrapper"
    status: pending
  - id: docs-pivot-guide
    content: Write docs/DETERMINISTIC_PIVOT_UNITY_SETUP.md; deprecate BEATTRACKER_UNITY_SETUP.md
    status: pending
isProject: false
---

# Neon Recall Deterministic Arcade Pivot

> **NOTE (October 2024):** This pivot plan is now SUPERSEDED. Beat synchronization has been **fully restored** with improved DSP-locked timing, on-beat tap grading, and difficulty-scaled windows. See `docs/BEATTRACKER_UNITY_SETUP.md` for the new beat-sync architecture.
> 
> This document remains for historical context on the August 2024 pivot that temporarily removed beat sync.

## Product repositioning

**Discovery:** This is not a rhythm-memory game. It is a **pattern-recognition tension game**. The memory pattern mechanic *is* the game; everything else should support clarity, tension, readability, and progression.

**You are not cutting the game down.** You are removing **architectural noise around the core mechanic**.

**You are NOT simplifying the world.** You are simplifying **interaction complexity**.

### Canonical content hierarchy (preserve)

```
World → Levels → Rounds → Sequences → Meter Interaction
```

This structure supports arcade, hacking, combat, spaceship charging, bosses, puzzle escape, and future campaign mode without rewrites.

```mermaid
flowchart TB
    World[World / Theme / Narrative wrapper]
    Level[Levels - Guided or Arcade session]
    Round[Meta Rounds + Depth tracking]
    Seq[Deterministic Sequences]
    Meter[Meter Interaction - Charge or Drain]
    World --> Level --> Round --> Seq --> Meter
```

**Core loop (testing target):** show pattern → player repeats → success affects meter → meter drives win/loss/progression → difficulty increases via curated content (not procedural chaos).

### Master direction (implementation north star)

- **Preserve:** world themes, rounds, depth tracking, progression, guided levels, campaign structure, progression meters, narrative wrappers (enemy/ship/hack/reactor fantasy labels).
- **Remove completely (no disable/bypass):** beat sync, BPM timing, beat scheduling, rhythm dependency layers, per-tile SFX, unnecessary visual/audio noise.
- **Park (do not delete):** power-ups, advanced modifiers, experimental mechanics, unused UI—`GameplayFeatureFlags` + hide in UI.
- **Board testing rule:** always 3×3 physical grid + masked inactive cells; **do not hardcode engine to 3×3**—use expandable `BoardDefinition`.

---

## Keep vs park vs remove

| KEEP (contextual meaning) | PARK (feature-flag + hide UI) | REMOVE (delete code + scene objects) |
|---------------------------|-------------------------------|--------------------------------------|
| World themes & theme music | Power-ups & inventory UI | BeatTracker, BeatSynchronizer, BeatIndicator |
| Guided levels & `LevelConfig` | Power-up rewards / milestones | BeatSyncTool, `Assets/Scripts/Rhythm/*` |
| Campaign / world progression | Frequent bonus system | BPM fields usage in playback timing |
| Rounds + `RoundSystem` | Path visualizer (optional flag) | Per-tile note playback |
| Depth meter + round meter | Advanced unused HUD | DSP `PlayScheduled` beat lock |
| `ProgressionManager` unlocks | Experimental modifiers | |
| Narrative wrappers (ship/enemy/hack) | | |

---

## Board architecture (Option C — masked 3×3)

**Testing rule (short term):** every run uses a **3×3 physical grid** (9 tile objects), **deterministic layouts**, **static readability**.

**Engine rule (long term):** never hardcode `3` in core logic. Introduce `BoardDefinition`:

```csharp
// ScriptableObject shape
public int rows;           // testing: 3
public int cols;           // testing: 3
public int[] activeCells;  // linear indices that accept input
public LayoutType layoutType; // Square, Diamond, Cross, Corners, ...
// optional: Vector2[] tilePositions for future 4x4 / asymmetric / hex
```

**Layout variety** comes from **active cell masking** (corners, cross, diamond, line)—not from changing board size during viability testing. Inactive cells: dim sprite, no collider, not registered with `PatternManager`.

**Difficulty scaling** shifts to: sequence packs, playback speed, layout preset, meter tuning—not 4×4/5×5 grids.

---

## Current codebase anchors

| Area | Primary files |
|------|----------------|
| Board spawn | [`Assets/Scripts/Game/Board/BoardSpawner.cs`](Assets/Scripts/Game/Board/BoardSpawner.cs) |
| Pattern loop | [`Assets/Scripts/Game/Pattern/PatternManager.cs`](Assets/Scripts/Game/Pattern/PatternManager.cs), [`SequencePlayer.cs`](Assets/Scripts/Game/Pattern/SequencePlayer.cs) |
| Beat stack (delete) | [`BeatTracker.cs`](Assets/Scripts/Game/Systems/BeatTracker.cs), [`BeatSynchronizer.cs`](Assets/Scripts/Game/Systems/BeatSynchronizer.cs), [`BeatIndicator.cs`](Assets/Scripts/UI/BeatIndicator.cs), [`BeatTrackerDebug.cs`](Assets/Scripts/Game/Systems/BeatTrackerDebug.cs), [`BeatSyncTool.cs`](Assets/Editor/BeatSyncTool.cs), [`Assets/Scripts/Rhythm/*`](Assets/Scripts/Rhythm/) |
| Tile audio (remove playback) | [`TileAudio.cs`](Assets/Scripts/Game/Tiles/TileAudio.cs), [`InputManager.cs`](Assets/Scripts/Game/Input/InputManager.cs), [`PatternAudioController.cs`](Assets/Scripts/Game/Audio/PatternAudioController.cs) |
| Modes / progression | [`GameModeController.cs`](Assets/Scripts/Game/Modes/GameModeController.cs), [`RoundSystem.cs`](Assets/Scripts/Game/Run/RoundSystem.cs), [`GuidedLevelMode.cs`](Assets/Scripts/Game/Modes/GuidedLevelMode.cs) |
| Scene wiring | [`Assets/Scenes/Gameplay.unity`](Assets/Scenes/Gameplay.unity) |

`SequencePlayer` already has a fixed `WaitForSeconds` fallback when beat sync is off—that becomes the **only** playback path after beat removal.

---

## Phase 1 — Simplify interaction (code + Unity)

**Goal:** Cleanest playable loop: readable 3×3 board, timer-based sequences, no tile notes, no beat objects.

### 1A. Code — Remove beat sync completely (not disable)

**Policy:** Delete timing engines and sync abstractions. Do **not** leave bypass paths, `BPM == 0` fallbacks, or “maybe later” hooks—the fixed `WaitForSeconds` path in `SequencePlayer` becomes the **only** implementation.

**Delete scripts and references:**
- `Assets/Scripts/Game/Systems/BeatTracker.cs`
- `Assets/Scripts/Game/Systems/BeatSynchronizer.cs`
- `Assets/Scripts/Game/Systems/BeatTrackerDebug.cs`
- `Assets/Scripts/UI/BeatIndicator.cs`
- `Assets/Editor/BeatSyncTool.cs`
- Entire folder `Assets/Scripts/Rhythm/` (unused in scene)
- Remove `.meta` files for deleted assets

**Refactor consumers:**
- [`SequencePlayer.cs`](Assets/Scripts/Game/Pattern/SequencePlayer.cs): Remove `BeatSyncMode`, `_beatSynchronizer`, beat-wait coroutines, `GetEffectiveBPM()`, beat logging. Single timing model: serialized `pulseDuration`, `pauseBetweenSteps`, optional pre-playback delay.
- [`PatternManager.cs`](Assets/Scripts/Game/Pattern/PatternManager.cs): Remove `_waitForBeatBeforePattern`, `_useBeatBasedPatternDelay`, beat fields in `AdvanceToNextRound` / input logging; use `_delayBeforeNextPattern` only.
- [`AudioManager.cs`](Assets/Scripts/Game/Audio/AudioManager.cs): Replace `PlayScheduled` + DSP sync with simple `AudioSource.Play()` / loop; keep clip playback and `musicPitchMultiplier` from difficulty. Strip BPM helpers (`SyncBeatSynchronizer`, `GetScheduledStartDSPTime`, `SyncMusicBPMToPattern`).
- [`MusicTrackConfig.cs`](Assets/Scripts/Game/Audio/MusicTrackConfig.cs): Keep `musicClip` + display name; remove or obsolete `originalBPM`, time signature, `beatOffsetSeconds` (or leave fields but unused until assets are cleaned).
- [`CountdownController.cs`](Assets/Scripts/UI/CountdownController.cs): Remove `SyncBeatSynchronizerToMusic()` call.
- [`EventBus.cs`](Assets/Scripts/Utilities/EventBus.cs): Remove `OnBeatDetected` / `OnTimingScored` if unreferenced.
- Mark [`docs/BEATTRACKER_UNITY_SETUP.md`](docs/BEATTRACKER_UNITY_SETUP.md) obsolete; add short note in [`docs/README.md`](docs/README.md) pointing to new pivot doc.

### 1B. Code — Remove per-tile sound

- [`InputManager.cs`](Assets/Scripts/Game/Input/InputManager.cs): Remove `tile.TileAudio.PlayNote()` on tap.
- [`SequencePlayer.cs`](Assets/Scripts/Game/Pattern/SequencePlayer.cs): Stop calling `PatternAudioController` for per-step tile tones (keep only if used for a single UI sting—otherwise remove step audio calls).
- [`BoardSpawner.cs`](Assets/Scripts/Game/Board/BoardSpawner.cs): Remove `TileAudio.AssignPitch(index)` on spawn.
- **Do not delete** `TileAudio.cs` yet—disable component on prefab or no-op `PlayNote()` to avoid breaking prefab references; optional follow-up to remove component from [`Tile.prefab`](Assets/Addressables/Prefabs/Tile.prefab).

**Keep:** `AudioManager` background music, subtle UI click SFX if already wired.

### 1C. Code — Feature flag for parked systems

Add [`Assets/Scripts/Game/Config/GameplayFeatureFlags.cs`](Assets/Scripts/Game/Config/GameplayFeatureFlags.cs) (ScriptableObject):

```csharp
// Example fields
public bool powerUpsEnabled = false;
public bool frequentBonusesEnabled = false;
public bool pathVisualizerEnabled = false; // optional: reduce visual noise
```

Create asset `Assets/ScriptableObjects/Config/GameplayFeatureFlags_Default.asset`.

**Gate at call sites (do not delete power-up code):**
- [`PowerUpManager.cs`](Assets/Scripts/PowerUps/PowerUpManager.cs) — early return if disabled
- [`PatternManager.cs`](Assets/Scripts/Game/Pattern/PatternManager.cs) — skip mistake forgiveness / reveal / predict hooks
- [`RoundSystem.cs`](Assets/Scripts/Game/Run/RoundSystem.cs) — skip `PowerUpRewardSystem` milestones when disabled
- [`FrequentBonusSystem.cs`](Assets/Scripts/Game/Bonuses/FrequentBonusSystem.cs) — no-op when disabled

Inject flag via [`GameModeController`](Assets/Scripts/Game/Modes/GameModeController.cs) at run start (serialized reference on scene).

### 1D. Code — Testing board 3×3 + readability (Phase 1 interim)

Phase 1 uses `gridSize = 3` on all `DifficultyProfile` assets as a **testing default** until `BoardDefinition` lands in Phase 2. `BoardSpawner` should accept `BoardDefinition` in Phase 2; until then clamp spawn to 3×3 via profile.

- [`DifficultyProfile.cs`](Assets/Scripts/Game/Config/DifficultyProfile.cs) + assets: `gridSize = 3` for Easy/Normal/Hard.
- [`BoardSpawner.cs`](Assets/Scripts/Game/Board/BoardSpawner.cs): Default `_gridSize = 3`; remove per-tile random neon palette—**fixed inactive/active colors** (dark idle, bright only on activation via `TilePulse` / `BoardVisualsController`).
- [`TileController.cs`](Assets/Scripts/Game/Tiles/TileController.cs) / [`BoardVisualsController.cs`](Assets/Scripts/Game/Visuals/BoardVisualsController.cs): Ensure inactive tiles stay dark/static during a round; glow/scale only on activation; reduce path line usage when `pathVisualizerEnabled` is false.

### 1E. Unity Editor — Phase 1 scene & prefab steps

**Scene: `Gameplay.unity`**

1. **Delete GameObjects** (and confirm no missing-script warnings):
   - `BeatTracker`
   - `BeatSynchronizer`
   - `BeatTrackerDebugText` (or equivalent)
   - `BeatIndicator`
2. **PatternManager** (Inspector):
   - Uncheck / remove beat fields (after script refactor, fields disappear)
   - Set `Delay Before Next Pattern` ≈ 1.5–2.0s for testing
   - Assign `GameplayFeatureFlags_Default` when added
3. **SequencePlayer** (Inspector):
   - Clear any Beat Synchronizer reference
   - Set `pulseDuration` ≈ 0.4–0.5, `pauseBetweenSteps` ≈ 0.2–0.3
   - Tune until pattern feels snappy and readable (no music lock)
4. **AudioManager**:
   - Keep `Default Gameplay Music` → `MusicTrackConfig_default` (clip only)
   - Verify music plays on run start via `CountdownController`
5. **Hide power-up UI** (do not delete prefabs):
   - Disable `PowerUpPanel` / power-up button children under HUD/Canvas
   - Disable `PowerUpRewardNotification` GameObject
   - Keep `DepthMeter` + `RoundMeter` active
6. **Tile prefab** (`Addressables/Prefabs/Tile.prefab`):
   - Disable or remove `TileAudio` component
   - Verify `TilePulse` + `Light2D` still give clear flash on playback/input
   - Set sprite material/color: dark idle (~30–40% brightness), bright active (~100%)
7. **BoardSpawner**:
   - Confirm `Fill Screen` + padding produce consistent 3×3 spacing on target resolution (iPhone safe area per [`docs/IOS_LAYOUT_SETUP_GUIDE.md`](docs/IOS_LAYOUT_SETUP_GUIDE.md))
8. **Play Mode smoke test:**
   - Countdown → pattern plays on fixed timer → input → depth increments → round meter advances → wrong tile = game over (no power-up save)

**ScriptableObjects to touch in Project window:**
- All three `DifficultyProfile_*.asset` → `gridSize: 3`
- Create `GameplayFeatureFlags_Default.asset`

---

## Phase 2 — BoardDefinition, layout presets, deterministic sequences

**Goal:** Handcrafted, learnable patterns; layout variety via **masked cells** on a 3×3 physical grid.

### 2A. New data model (code)

**`BoardDefinition`** ScriptableObject ([`Assets/Scripts/Game/Board/BoardDefinition.cs`](Assets/Scripts/Game/Board/BoardDefinition.cs)):

| Field | Purpose |
|-------|---------|
| `rows`, `cols` | Physical grid (testing: always 3×3) |
| `activeCells` | `int[]` linear indices (0–8) that accept input |
| `layoutType` | Enum: `Square`, `Diamond`, `LineHorizontal`, `LineVertical`, `Corners`, `Cross`, `Triangle`, etc. |
| `tilePositions` | Optional per-cell local offsets for future asymmetric boards |

**`BoardLayoutLibrary`** — collection of preset `BoardDefinition` assets under `Assets/ScriptableObjects/BoardLayouts/`.

**`PatternSequenceSet`** ScriptableObject:

```csharp
// Conceptual
public List<int[]> sequences;  // ordered handcrafted patterns (tile indices)
public string packId;
public DifficultyTier tier;
public BoardLayoutType requiredLayout; // optional filter
```

**`PatternSequenceLibrary`** — groups sets by difficulty / level / world.

**Refactor [`BoardSpawner`](Assets/Scripts/Game/Board/BoardSpawner.cs):**
- Always spawn 3×3 = 9 tile GameObjects
- For inactive indices: disable collider, dim sprite, ignore input registration
- `PatternManager.RegisterTile` only for active cells

**Refactor [`PatternManager`](Assets/Scripts/Game/Pattern/PatternManager.cs):**
- Replace `Random.Range` append in `StartNewRound()` with:
  - **Arcade:** advance index into `PatternSequenceSet` for current depth/round; fallback to next sequence in pack
  - **Guided:** `LevelConfig` references `PatternSequenceSet` + `BoardDefinition`
- Add `LoadPattern(List<int>)` for full replace (tutorials)
- Wire unused `initialPatternLength` to load first N sequences from pack on run start

**Extend [`LevelConfig`](Assets/Scripts/Game/Config/LevelConfig.cs):**
- `BoardDefinition boardLayout`
- `PatternSequenceSet sequenceSet`
- `int sequenceIndex` or auto-advance per round

### 2B. Unity Editor — Phase 2 steps

1. **Create folder** `Assets/ScriptableObjects/BoardLayouts/`
2. **Create preset assets** (examples for viability test):
   - `BoardLayout_Square3x3` — all 9 active
   - `BoardLayout_Corners` — indices 0,2,6,8
   - `BoardLayout_Cross` — center + cardinals
   - `BoardLayout_Diamond` — 1,3,4,5,7 (adjust to taste)
3. **Create folder** `Assets/ScriptableObjects/PatternSequences/`
4. **Author first packs** (start small, 5–10 sequences each):
   - `SequencePack_Tutorial_01`: `[1,2]`, `[1,2,3]`, `[1,2,3,2]` (use valid indices for chosen layout)
   - `SequencePack_Easy_01`, `SequencePack_Normal_01`
5. **Wire guided tutorial level** (`LevelConfig_01_Tutorial.asset`):
   - Assign `BoardLayout_Square3x3` + `SequencePack_Tutorial_01`
6. **Wire arcade run** via `GameModeController` or new `ArcadeSessionConfig`:
   - Default layout `Square3x3`, sequence pack per difficulty
7. **Visual pass per layout:**
   - Play each layout in Editor; confirm inactive tiles are clearly non-interactive (no glow, no collider)
8. **Balance pass:** adjust sequence pack order in Inspector without code changes

---

## Phase 3 — Meter modes (Charge / Drain)

**Goal:** Reuse one mechanic with two tension wrappers—build on existing depth/round HUD, not replace world structure.

### 3A. New code (no Charge/Drain exists today)

**`GameplayModeType` enum:** `ArcadeEndless`, `Charge`, `Drain`, `Guided` (guided keeps level goals).

**`MeterConfig`** ScriptableObject:
- `maxMeter`, `gainPerSuccess`, `lossPerMistake`, `enemyRegenPerMistake` (Drain)
- `timeLimitSeconds`, `sequenceLimit` (optional fail conditions)
- Theme strings / icon refs for UI skinning

**`RunMeterController`** (gameplay logic):
- Subscribes to `PatternManager` success/fail
- Publishes `EventBus.OnMeterChanged`
- Win: meter full (Charge) or empty (Drain); Loss: timer / limit / player meter empty

**`MeterHUDController`** — generic fill bar (can repurpose depth bar styling initially; later separate prefab).

**Integrate with existing flow:**
- `GuidedLevelMode` — add goal types `FillMeter`, `DrainEnemyMeter` alongside existing `LevelGoalType`
- `EndlessArcadeMode` — optional sub-mode picker (park in menu until ready)

### 3B. Unity Editor — Phase 3 steps

1. Create `Assets/ScriptableObjects/MeterConfigs/` — `MeterConfig_Charge_Default`, `MeterConfig_Drain_Default`
2. Duplicate or extend HUD: add `MeterBar` under gameplay canvas (reuse fill image pattern from [`DepthMeter.prefab`](Assets/Addressables/Prefabs/UI/DepthMeter.prefab))
3. Add test scene entry or debug button: Start Charge run / Start Drain run (until menu art exists)
4. Theme swap only: label + fill color + optional icon (spaceship / enemy) — worlds from [`WorldData`](Assets/ScriptableObjects/Worlds/) assets stay as narrative wrapper
5. Playtest checklist per mode:
   - **Charge:** 3 mistakes still readable; meter fills on success; fail on timeout
   - **Drain:** enemy regen on mistake feels fair; win at 0% enemy meter

**Defer until stable:** campaign map, boss multi-phase, hex/4×4 boards (architecture ready via `BoardDefinition`).

---

## Post-refactor testing (do not skip)

After Phase 1 is stable, **do not add features**. Validate:

- Retention / “one more try” feeling
- Visual readability at a glance
- Time-to-understand the loop
- Whether the mechanic is **fun** vs merely interesting

Only then proceed to Phase 2 sequence packs and Phase 3 Charge/Drain prototypes.

---

## Recommended delivery order

1. **Phase 1** — playable clean loop (highest priority for viability test)
2. **Phase 2** — tutorial pack + 1–2 layouts + easy pack
3. **Phase 3** — one Charge + one Drain prototype level
4. **Stop adding features** — run retention/readability playtests

---

## New documentation to add (post-implementation)

Create [`docs/DETERMINISTIC_PIVOT_UNITY_SETUP.md`](docs/DETERMINISTIC_PIVOT_UNITY_SETUP.md) with:
- Phase 1 scene checklist (above)
- How to create `BoardDefinition` + `PatternSequenceSet` assets
- How to assign packs to levels
- Feature flag asset reference
- Obsolete beat doc deprecation notice

---

## Risk notes

- **Prefab/scene references:** Deleting beat GameObjects requires clearing serialized refs on `SequencePlayer` / `PatternManager` to avoid missing scripts.
- **Power-up parking:** `PatternManager` has deep power-up hooks; gating must cover mistake forgiveness paths or testing will feel inconsistent.
- **Index validity:** Sequence packs must only reference **active** cell indices for the chosen `BoardDefinition`; add editor validation (`OnValidate`) on sequence sets.
- **Simon-style growth vs authored lists:** Decide per mode: arcade can play full authored sequence per round (recommended for determinism) rather than appending one random tile to a growing list.
