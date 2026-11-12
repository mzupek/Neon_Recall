# Battle Flow Review — Gate Drone presentation regression

Audit of the **runtime** Adventure_Puzzle path after presentation commits (`b0918a6`…`9173c3e`).  
Matt’s report: *doesn’t wait for user input*; *multiple audio tracks stack*.  
MVP baseline that waited correctly: `2ad8b05` / `14d83eb` (NullEncounterPresenter).

---

## 1. Runtime ownership (what actually runs)

| Component | In runtime path? | Notes |
|-----------|------------------|-------|
| `ShellBootstrap` → `ShellBattleHost` → **`GateDroneEncounter`** | **YES** | Sole battle owner |
| `MemoryGameCore` | **YES** | Pure rules; only advanced by encounter |
| `StoryboardBattlePresenter` + `StoryboardPlayer` | **YES** | Display / cues only (must stay that way) |
| `GateHackBattleSession` | **NO** | Not created by bootstrap |
| `BattleController` | Disabled + inactive | Bootstrap finds and disables |
| `GameModeController` / `EndlessArcadeMode` / `ThemeManager` / `InputManager` | **Still enabled in scene** | Not started by shell, but Awake/Update still run — ThemeManager can start Classic BGM before silence |
| `PresentationPassCapture` | Editor-only | **Can auto-drive the battle in Editor PlayMode** if SessionState armed |

---

## 2. State diagram

```mermaid
stateDiagram-v2
    [*] --> BootIntro: GateDroneEncounter.Begin
    BootIntro --> Watch: CoPlayBootIntro done\n(core.StartEncounter)
    note right of BootIntro
      Establish + VS Intro shots
      Skip: tap / DebugRequestSkip
      Music: World 2 then EnsureLockMusic→World 3
    end note

    Watch --> YourTurn: PlayWatch coroutine ends\n→ core.FinishWatch()
    note right of Watch
      ONLY timed sequence (WatchStepDelay)
      Pad input disabled
    end note

    YourTurn --> YourTurn: Press correct (partial)
    YourTurn --> ResolvingMiss: Press wrong\n(HP>0)
    YourTurn --> Lost: Press wrong\n(HP≤0)
    YourTurn --> ResolvingUnlock: Pattern complete\n(locks left)
    YourTurn --> Won: Pattern complete\n(last lock)

    ResolvingMiss --> Watch: CoAwaitPendingCue\n→ ContinueAfterMiss
    ResolvingUnlock --> Watch: CoAwaitPendingCue\n→ ContinueAfterUnlock
    Won --> [*]: CoAwaitPendingCue (Finisher)\n→ ReportWin → Results
    Lost --> [*]: CoAwaitPendingCue (Defeat)\n→ ReportLoss → Results
```

### Transition triggers

| From → To | Trigger type | Exact driver |
|-----------|--------------|--------------|
| Begin → BootIntro | coroutine start | `RunEncounter` yields `CoPlayBootIntro` |
| BootIntro → Watch | cue completion | Boot finally / skip; then `StartEncounter` |
| Watch → YourTurn | coroutine end | `PlayWatch` finishes → `FinishWatch()` |
| YourTurn → Miss/Unlock/Won/Lost | **player Press** | `HandlePad` → `MemoryGameCore.Press` |
| Resolving* → Watch | cue completion | `CoAwaitPendingCue` then `ContinueAfter*` |
| Won/Lost → Results | cue completion + host | `Finish` → `ReportWin/Loss` → `GameFlowManager` |

---

## 3. Wait points (must block for the player)

| Wait point | Must block? | Currently blocks? | Advance path without player input? |
|------------|-------------|-------------------|--------------------------------------|
| Establish / VS Intro | **Tap to continue** | `CuePlayer.PlayAndHold` | **None** — timers removed |
| Watch playback | No (timed show) | Timed `WatchStepDelay` loop | **Timer**: `PlayWatch` — **OK** (only timed sequence) |
| **YOUR TURN** | **Indefinite** | **YES** (`WaitForYourTurnResolution`) | Pad `Press` only |
| Each pad press | Player | Gated by `_acceptingInput` + `IsCuePlaying` | — |
| Hit / Miss / Finisher / Defeat | **Tap to continue** | `CuePlayer` + `CoAwaitPendingCue` | **None** — duration waits removed |
| Results RETRY / TITLE | Player | Buttons on `ResultsController` | — |

### Root cause of “zips through shots” (Matt play-test, harness OFF)

**REAL bug (not harness):** cutscene cues completed on wall-clock timers and shot `durationSec`, so Establish/VS/Hit/Miss/Finisher/Defeat auto-advanced and cut audio mid-start.

### Auto-advance paths removed (tap-to-continue now)

| Former path | Was | Now |
|-------------|-----|-----|
| `PlaySkippableShot` 2.2s / 2.6s caps | Boot auto-end | **Deleted** — `CuePlayer.PlayAndHold` |
| `StartVsMusicSkippable` 0.15s wait | Boot micro-timer | **Deleted** — music starts at VS, cue still holds |
| `HitCueDuration` / `MissCueDuration` 1.25s | `PlayShotWithCameraFx` wait | **Deleted** |
| `FinisherDuration` / `DefeatDuration` 2.0s | `PlayShot(honorDuration:true)` | **Deleted** |
| `PoseFlashHold` 0.85s fallback waits | Hit/Miss fallback | **Deleted** (0.15s settle into hold only) |
| `StoryboardPlayer.PlayShot(honorDuration:true)` for cues | Shot `durationSec` ends cue | Cues use `PlayCueContent` (no duration end) |
| `VideoPlayer.isLooping = true` on cues | Clip never “ended” meaningfully; outer timer ended cue | Play-once + `loopPointReached` → **hold last frame** |
| `VideoPlayer.loopPointReached` | Unused | Freezes frame for hold; does **not** complete cue |
| Boot `finally` → `EnsureLockMusic` | World 3 during/after boot timers | World 3 only on first **WATCH** |

### Flags — anything that advances core without Press

| Path | Severity | Evidence |
|------|----------|----------|
| `PresentationPassCapture` Editor harness | **HIGH (Editor)** if armed | Menu-only; disarmed when Edit Mode idle |
| `DebugForceMissOnce` / `_forceMissOnce` | Low | Only if flag set |
| `MemoryGameCore` YourTurn timer | None | Explicitly empty `TickIdle` |
| Presenter → core | None | Presenter never Presses |
| Classic auto-run | Low | Disabled by bootstrap |

**Matt confirmation:** harness OFF still zipped → timer auto-advance was the player-facing bug. Fixed via generic `CuePlayer` + `ICue`.

---

## 4. Audio inventory (Title / Adventure_Puzzle / Results)

### Components that can start audio

| Source | Scene / lifetime | How it starts | Overlaps music bus? |
|--------|------------------|---------------|---------------------|
| **ShellMusicService** MusicA/B | DDOL singleton | `CrossfadeTo` World 2 (VS) / World 3 (locks) | Owner |
| **ShellMusicService** Sfx | DDOL | Pad tones, stingers, **and leaked storyboard “music” blocks** | Yes if music played as SFX |
| **StoryboardPlayer.RunAudio** | Per shot | Every `PlayShot` iterates `audioBlocks` → `PlaySfx` | **YES — primary stack** |
| **VideoPlayer** on storyboard | Runtime | Hit/Miss/intro clips | Currently `audioOutputMode = None` (muted) |
| **AudioManager** | Adventure_Puzzle + DDOL | Awake menu/BGM | Stopped by `SilenceForeignAudio` once |
| **ThemeManager** | Adventure_Puzzle | Awake → Classic BGM | Same race before silence |
| **PatternAudioController** | Adventure_Puzzle | Classic pulses | Disabled by bootstrap |
| Title / Results scene AudioSources | None in YAML | — | — |

### PlayMode probe notes

Probe via Step-driven PlayMode (see `Artifacts/PresentationPass/audio_probe.txt` when generated): log every `AudioSource.isPlaying` and `VideoPlayer.audioOutputMode` during VS / Watch / YourTurn / Hit / Miss / Results.

### Root causes (stacked music)

1. **PRIMARY — `RunAudio` music leak**  
   Forge blocks have `role: "music"` (World 1/2/4/5 loops). `IsWorldLoop` checks UUID/`audioId` string for `"World_"` etc., but Resources clips are named by UUID → filter **misses** → full loops play on **SFX** on top of ShellMusicService.  
   Establish → Neon Circuitry; VS → Cyberpunk *again* as SFX while bus plays World 2; Hit → Arcade Pulse; Miss → Ethereal Arcade.

2. **SECONDARY — concurrent CrossfadeTo**  
   `StartVsMusicSkippable` fire-and-forget World 2 crossfade; boot `finally` / skip calls `EnsureLockMusic` → World 3 while A+B still fading. No crossfade mutex.

3. **TERTIARY — Classic Awake race**  
   ThemeManager / AudioManager can start BGM before `SilenceForeignAudio`. `_silencedForeign` is one-shot; later Classic restart would not re-silence on Crossfade.

4. **Not causes:** VideoPlayer audio (muted); multiple ShellMusicService instances (singleton); Title/Results scene sources; PlayOnAwake in Adventure (both 0).

---

## 5. UI gaps from presentation screenshots

| Issue | Cause |
|-------|--------|
| Hero tiny / faint top-left | `LayoutBattleFighters` size 240 at top-left anchor; competes with HP |
| HP / callout / pause “missing” | HUD shown after boot (`SetVisible(true)`), but hero overlaps HP zone; callout may sit under storyboard layers |
| Results duplicate labels | Scene has `Title` / `Score` / `HP`; `ResultsController` looks for `TitleText` / `ScoreText` / `HPText`, fails, **creates duplicates** |

---

## 6. Did agent testing cause Matt’s “no wait / stacked audio”?

### Automation hooks that can run during a normal Play

| Hook | How armed | Auto-press / auto-skip? | Default | Disk / SessionState now |
|------|-----------|-------------------------|---------|-------------------------|
| **`PresentationPassCapture`** | Menu *Capture Presentation Pass* sets `SessionState NeonRecall.PresentationPass.Armed` | **YES** — `DebugFinishWatchImmediate` / `DebugPressExpected` / Step-driven solve | **OFF** (cleared when Edit Mode is idle and on leaving Play; menu arm survives intentional Play entry only) | Armed=**false** (cleared) |
| **`ShellFlowSmokeRunner`** | Menu *Run Flow Smoke* → `ShellFlowSmoke.Armed` | **YES** — `ReportWin` / retry / loss | **OFF** (same idle / leave-Play disarm) | Armed cleared |
| **`GateHackAutoPlaythrough`** | `/tmp/gatehack_arm` **and** EditorPrefs `NeonRecall.GateHackAutoPlay_OptIn` | Would press GateHack session only | **OFF**; Editor-only + dual opt-in | **`/tmp/gatehack_arm` does not exist** |
| **`AutoPlaythroughTest`** | Menu *Debug/Auto Playthrough* EditorPrefs | Adventure flow clicks | **OFF** (prefs default false) | — |
| **`GateHackPhaseCapture`** | Editor menu only | Editor driver | OFF unless menu | — |
| Debug APIs (`DebugPress*`, `DebugForceEndBoot`) | Called by harnesses/tests only | No self-arm | — | — |
| MCP / agent PlayMode | External | Can Step + AttachRunnerNow while Matt plays | N/A | **Must not leave Play running** |

### Verdict (updated after Matt harness-OFF play-test)

| Symptom | Caused by harness? | Reproduces with harness OFF? |
|---------|--------------------|------------------------------|
| **Cues zip / audio cut** | **No — real bug** | **Yes** — shot duration timers auto-advanced Establish/VS/Hit/Miss/Finisher/Defeat. Fixed with `CuePlayer` tap-to-continue. |
| **YOUR TURN pad wait** | Harness can fake presses if armed | **No** — core wait is indefinite; pad only |
| **Stacked music beds** | **No — real bug** | **Yes** — music-role Forge beds on SFX; fixed + single bus World2→World3 |

Plain Play: cues hold for tap; Watch is timed; YOUR TURN waits on pad; one music bus.

---

## 7. Layering audit (Adventure_Puzzle)

### Scene (edit mode, before Gate Drone boot)

| Object | Mode / depth | Sort | Notes |
|--------|--------------|------|-------|
| Main Camera | depth -1 | — | SolidColor clear |
| BackgroundCanvas | ScreenSpaceCamera | -50 | Classic neon grid — **stripped inactive by ShellBootstrap** |
| MainMenuCanvas / Canvas HUD / AdventureHUD / Canvas | Overlay | 0 | Classic UI — **stripped inactive** |
| GameOverCanvas | Overlay | 100 | Inactive |

### Runtime Gate Drone stack (enforced via `BattleLayerStack`)

| Layer | Canvas sortOrder | Contents |
|-------|------------------|----------|
| Background | 100 | Establish plate, still BGs, transient shot layers |
| WorldFx | 110 | (reserved) |
| Fighters | 200 | Hero + drone persistent Images (pose **replace**, never stack) |
| Pad / Locks | 300 | GatePadView + LockStripView |
| Hud | 400 | HP (bottom-left), LOCK n/3 (top), pause (top-right), callouts |
| Cues | 500 | Hit/Miss/Finisher video + still cue media |
| CuePrompt | 550 | Dimmer + centered “Tap to continue” (above every clip/still) |
| Pause | 600 | ShellPauseMenu |
| Fade | 5000 | GameStateService fade |

**Fullscreen cues:** `CuePlayer.FullscreenCueActiveChanged` hides pad / locks / HUD / callouts while a cue is Playing or Holding so Finisher title text is readable. Clip end only freezes the last frame — never advances.

**HUD layout:** ShellHud root is stretched full-screen on `BattleCanvas_Hud`. HP bottom-left near hero; LOCK top-center above lock strip; pause top-right. Nothing overlaps the centered pad.

**Fighter size:** `BattleLayerStack.FighterHeight = 0.40` of 1080 ref (~432px), bottom-left hero / bottom-right drone, full opacity, clear of centered pad.

### Matt play-test follow-ups (cdc3894 → fix2)

| Bug | Cause | Fix |
|-----|-------|-----|
| Video clips no hold / no prompt | Prompt canvas parented under Stage (off-center / under clip); clip end felt like advance; pad/HUD covered Finisher | Root `CuePrompt` canvas + dimmer; `VideoReachedEnd` → hold only; hide chrome during cues |
| Music overlap | Foreign/Title AudioSources + possible VP embed + DDOL duplicates | `SilenceForeignAudio` mutes VP + stops foreign; singleton Awake guard; `CountMusicRoleSourcesPlaying` |
| HUD on pad | ShellHud root RectTransform not stretched → anchors relative to tiny center rect | Stretch HUD root; re-anchor HP/LOCK/pause |

---

## 8. Fix plan status

1. ~~Disarm PresentationPass / Smoke sticky SessionState~~ done  
2. ~~RunAudio music-role skip + single bus~~ done  
3. ~~Disable Classic drivers on Adventure~~ done  
4. ~~Pad closed while cues play~~ done  
5. ~~Fighters larger + layer stack~~ done  
6. ~~Results label dedupe~~ done  
7. Tests: 15s no-input + music + sort-order asserts  

---

## 9. File index

| Area | Path |
|------|------|
| Encounter loop | `Assets/Scripts/Shell/Framework/GateDroneEncounter.cs` |
| Core rules | `Assets/Scripts/Shell/Framework/MemoryGameCore.cs` |
| Presenter | `Assets/Scripts/Shell/Framework/StoryboardBattlePresenter.cs` |
| Storyboard audio/video | `Assets/Scripts/Shell/GateHack/StoryboardPlayer.cs` |
| Layer stack | `Assets/Scripts/Shell/BattleLayerStack.cs` |
| Music bus | `Assets/Scripts/Shell/ShellMusicService.cs` |
| Bootstrap | `Assets/Scripts/Shell/ShellBootstrap.cs` |
| Capture harness | `Assets/Scripts/Editor/PresentationPassCapture.cs` |
| GateHack auto-play | `Assets/Scripts/Shell/GateHack/GateHackAutoPlaythrough.cs` |
| Results UI | `Assets/Scripts/UI/ResultsController.cs` |
| Forge shots | `Assets/IndieForge/game-neon-recall/storyboard.json` |
