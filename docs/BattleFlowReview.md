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
| Tap-to-skip intro (Establish / VS) | Optional skip | Soft skip via `_skipRequested` / `WasSkipPressed` | **Timer**: shot `durationOverride` (2.2s / 2.6s) auto-ends if no skip — **OK** |
| Watch playback | No (timed show) | Timed `WatchStepDelay` loop | **Timer**: `PlayWatch` — **OK** (only timed sequence) |
| **YOUR TURN** | **Indefinite** | **YES in core/encounter** (`WaitForYourTurnResolution` while `IsWaitingForInput`) | **No player-path Press caller** except pad / debug |
| Each pad press | Player | Gated by `_acceptingInput` + `PadInput.IsEnabled` | — |
| Hit / Miss cue | Pause logic | `CoAwaitPendingCue` | Cue duration / pose fallback (~1.25s) then `ContinueAfter*` — **OK** |
| Finisher / Defeat | Pause then Results | Same | — |
| Results RETRY / TITLE | Player | Buttons on `ResultsController` | — |

### Flags — anything that advances core without Press

| Path | Severity | Evidence |
|------|----------|----------|
| `PresentationPassCapture` Editor harness auto `DebugFinishWatchImmediate` / `DebugPressExpected` | **HIGH (Editor)** | `PresentationPassCapture.cs` Solve/Drain steps. SessionState key `NeonRecall.PresentationPass.Armed` can remain true after agent runs → **next Editor PlayMode auto-solves**. Matches “broke after presentation commits” for Matt-in-Editor. |
| `DebugForceMissOnce` / `_forceMissOnce` | Low | Only if flag set |
| `MemoryGameCore` YourTurn timer | None | Explicitly empty `TickIdle` |
| Presenter → core | None | Presenter never calls `Press` / `FinishWatch` / `ContinueAfter*` |
| `StoryboardPlayer` event bindings | SFX only | `ApplyBinding` → `playSfx` only |
| Classic `GameModeController` auto-run | Low if unused | Not started by shell; still **should be disabled** defensively |

**Root cause (input feel / Editor):** Presentation capture harness + sticky SessionState can auto-inject input in Editor. Player-path YOUR TURN wait is implemented correctly but was never proven with a long no-input PlayMode test (old test: 30 frames only).

**Hardening required:** disarm SessionState by default; disable Classic controllers on Adventure; block pad while `IsCuePlaying`; add 15s no-input PlayMode test.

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

### Verdict

| Symptom | Caused by harness? | Reproduces with harness OFF? |
|---------|--------------------|------------------------------|
| **Doesn’t wait for input** | **Likely YES in Editor** if `PresentationPass.Armed` was left true after agent capture (auto-press). Concurrent MCP Play/Step while Matt played can also steal focus / freeze frames. | **No** — `MemoryGameCore` + `WaitForYourTurnResolution` have no timeout; pad only advances on Press. |
| **Stacked audio** | **No — real bug** | **Yes** — `StoryboardPlayer.RunAudio` played Forge `role:music` world beds as SFX because UUID names failed `IsWorldLoop`. Fixed by skipping music-role beds + single-bus `PlayMusicImmediate`. |

Plain Play of Title → Adventure with no menus and no arm files: YOUR TURN waits; only one music bus after the audio fix.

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
| Pad | 300 | GatePadView + LockStripView |
| Hud | 400 | HP, LOCK n/3, callouts, pause button |
| Cues | 500 | Hit/Miss video + flash; cleared on cue end (`StopAll`) |
| Pause | 600 | ShellPauseMenu |
| Fade | 5000 | GameStateService fade |

**Wrong overlaps previously:** single shared `BattleCanvas` relied on sibling order; storyboard fighters sat top-left under/over HP; cue video/flash competed with pad; Classic canvases at order 0 if strip failed.

**Fighter size:** `BattleLayerStack.FighterHeight = 0.40` of 1080 ref (~432px), bottom-left hero / bottom-right drone, full opacity, clear of centered pad. Holds across iPhone/iPad via CanvasScaler match 0.5.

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
