---
name: Arcade-First Campaign Redesign
overview: "Make Endless Arcade the single game mode with baked-in Tetris-style difficulty ramping: a finite 50-level campaign (5 worlds x 10 levels) with a WIN screen that unlocks true Endless mode, no difficulty buttons, no Progressive mode, and a trimmed 4-power-up loadout earned at fixed levels."
todos:
  - id: config-bands
    content: Rework ArcadeProgressionConfig into world bands (levels, boards+packs, length range, speed/meter lerp, campaign cap) and re-author the default asset
    status: completed
  - id: filtered-bag
    content: Add length-filtered shuffle bag to PatternManager with SetSequenceLengthRange and full-pack fallback
    status: completed
  - id: short-seqs
    content: Author 2-3 tile sequences into each sequence pack asset for early worlds
    status: completed
  - id: bake-difficulty
    content: Add StartArcadeRun with baked profile; wire EndlessArcadeMode to world bands and campaign cap/endless flag
    status: completed
  - id: menu-simplify
    content: Reduce menu to PLAY + conditional ENDLESS; hide difficulty and Progressive entries in code
    status: completed
  - id: win-unlock
    content: Seamless campaign finale at the cap (WIN celebration mid-run, same run continues into endless ramp); persist campaignBeaten and highestLevelReached
    status: completed
  - id: platform-hooks
    content: Platform-ready stats and events (level/world/campaign milestones, run-ended-with-score, bestEndlessScore persisted, level-scaled scoring) as thin hooks for later Game Center / Play Games integration
    status: completed
  - id: powerup-revamp
    content: Trim power-ups to Reveal/SlowMo/Skip/EnergyRefill, hide Undo/Predict buttons, switch rewards to fixed level grants
    status: completed
  - id: tile-colors
    content: Per-tile palette (primary-to-secondary gradient plus level-based hue shift) in BoardSpawner/ThemeManager so tiles vary within a board and evolve across levels
    status: completed
isProject: false
---

# Arcade-First Campaign Redesign

## How it works today (context)

Sequences already behave like Tetris bricks: each level assigns a sequence pack, and `PatternManager` draws from it with a shuffle bag (all sequences once in random order before repeats). Difficulty buttons only pick a `DifficultyProfile` (starting board + base speed) that scales the whole run.

## Target structure

```mermaid
flowchart LR
    Play[PLAY button] --> W1[World 1: Lv 1-10 easy, 2-4 tile seqs, slow]
    W1 --> W2[World 2: Lv 11-20]
    W2 --> W3[World 3: Lv 21-30]
    W3 --> W4[World 4: Lv 31-40]
    W4 --> W5[World 5: Lv 41-50 hard, 4-6 tile seqs, fast]
    W5 --> Win["WIN celebration (mid-run, achievement fires)"]
    Win --> Endless[Same run continues: worlds loop, speed keeps ramping, one continuous score]
```

Within a world band, speed and meter targets lerp from the band's start to end values, so difficulty rises smoothly ("Tetris-ish") instead of per-authored-level.

## Changes

### 1. World-band progression config
Rework [Assets/Scripts/Game/Config/ArcadeProgressionConfig.cs](Assets/Scripts/Game/Config/ArcadeProgressionConfig.cs): replace the flat 9-entry level list with a list of `WorldBand` entries:
- world (`WorldData`), levels in band (10)
- boards + matching sequence packs used in the band (rotated across its levels)
- allowed sequence lengths (min-max, e.g. World 1: 2-4, World 5: 4-6)
- speed multiplier start/end (lerped across the band) and meter target start/end
- campaign fields: total = sum of bands (50); `endlessSpeedRampPerLoop` reused from existing loop logic

Re-author `ArcadeProgression_Default.asset` accordingly. Existing boards/packs (X_3x3, Square_4x4, Diamond_4x4, Frame_4x4 + 3x3 sets) are reused across bands.

### 2. Length-filtered shuffle bag
In [Assets/Scripts/Game/Pattern/PatternManager.cs](Assets/Scripts/Game/Pattern/PatternManager.cs), the shuffle bag (`RefillShuffleBag`, ~line 1259) refills only with sequences whose length fits the current level's allowed range (new `SetSequenceLengthRange(min,max)` called on level apply). Falls back to the full pack if the filter empties the bag.

### 3. Short sequences for early levels
Packs currently hold 4-6 tile sequences only. Add 2- and 3-tile sequences to each pack asset (same hex-patch approach used before) so World 1 has genuinely easy draws.

### 4. Bake difficulty, remove buttons
- [Assets/Scripts/Game/Modes/GameModeController.cs](Assets/Scripts/Game/Modes/GameModeController.cs): new `StartArcadeRun()` using one baked profile (Normal asset, base speed 1); difficulty array kept only as the baked default.
- [Assets/Scripts/Game/Modes/EndlessArcadeMode.cs](Assets/Scripts/Game/Modes/EndlessArcadeMode.cs): drive board/pack/speed/meter from world bands; past the cap, worlds loop and speed keeps ramping (existing loop-tail logic, retuned).
- Menu controllers: single PLAY button; Easy/Normal/Hard buttons and the Progressive/mode-selection entries hidden in code (no scene surgery). Progressive code files stay but become unreachable; the "in development" notice is removed.

### 5. Seamless campaign finale
- Reaching the cap (level 50) does NOT end the run: a special WIN celebration plays as an oversized level-intro moment (reuse `LevelIntroController` with a "CAMPAIGN COMPLETE" treatment + SFX), then the same run flows into the endless ramp - one continuous score, so the high-score chase never stops.
- [Assets/Scripts/Progression/ProgressionManager.cs](Assets/Scripts/Progression/ProgressionManager.cs) / SaveSystem: persist `campaignBeaten`, `highestLevelReached`, and `bestScore`; the Game Over screen shows "campaign complete" status alongside the final score.

### 6. Power-up trim + level-based earning
- Loadout: Reveal, SlowMo, Skip, Energy Refill (repurposed ExtraLife, already +50 energy). Undo and Predict removed from the reward pool and their HUD buttons hidden (code files remain).
- [Assets/Scripts/PowerUps/PowerUpRewardSystem.cs](Assets/Scripts/PowerUps/PowerUpRewardSystem.cs) + `PowerUpRewardConfig`: replace depth milestones/interval with fixed level grants (e.g. levels 3, 6, 9 of each world), keeping the non-blocking toast flow.

### 7. Dynamic tile colors
Today every tile gets one uniform color - the world's `PrimaryColor` (`ThemeManager.ApplyVisualTheme` -> `BoardSpawner.SetTileColor(theme.PrimaryColor)` -> `TileController.Initialize`), which is why everything is blue. Each `WorldData` already has an unused `SecondaryColor`.

- [Assets/Scripts/Game/Board/BoardSpawner.cs](Assets/Scripts/Game/Board/BoardSpawner.cs): replace the single `_themeTileColor` with a palette - each tile's color comes from a primary-to-secondary gradient based on its board position (diagonal spread), so a board is never monochrome.
- [Assets/Scripts/Game/Theme/ThemeManager.cs](Assets/Scripts/Game/Theme/ThemeManager.cs): pass both world colors plus a level-progress factor (0-1 within the world band); tiles shift hue slightly as levels advance within a world, then snap to the new world's palette on world change.
- `TileController` keeps its existing idle-darkening/pulse-brightening behavior - only the base color assignment changes, so highlight readability during WATCH is unaffected.
- Existing world assets already define distinct primary/secondary pairs (cyan/magenta etc.), so no new art or asset authoring is needed.

### 8. Platform-ready stats and milestone hooks
Prepares for Game Center / Google Play Games without pulling SDKs in yet - the store layer later becomes a thin adapter over these hooks:
- Milestone events via `EventBus`: level reached, world entered, campaign completed, run ended (with final score, highest level, duration). Most already exist (`OnRoundChanged`, high-score events in [Assets/Scripts/Scoring/ScoringSystem.cs](Assets/Scripts/Scoring/ScoringSystem.cs)); add the missing ones.
- Persist `bestScore` and `highestLevelReached` as the future leaderboard values.
- Leaderboard-fair scoring: per-sequence score scales with current level and speed multiplier, so deep runs always outscore early-level grinding.

## Out of scope
- No new art/audio; existing worlds, boards, packs, and SFX are reused.
- Progressive/Guided mode scripts are left in place but unreachable (deleting scene objects/scripts is a separate cleanup).
- Actual Game Center / Play Games SDK integration (auth, plugin setup, leaderboard/achievement IDs in App Store Connect and Play Console, Xcode entitlements) is a deliberate follow-up phase once gameplay and stats are stable.