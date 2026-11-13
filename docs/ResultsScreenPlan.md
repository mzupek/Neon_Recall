# Results Screen Plan — Wrist Device (Forge → Unity)

**Status:** Plan only (no Unity / Forge write this pass).  
**Branch context:** `cursor/battle-flow-regression-a4ae`  
**Date:** 2026-11-13  

Matt authored a new Indie Forge scene + storyboard for the battle Results screen. This doc maps that Forge composition onto Unity `Results.unity` / `ResultsController`, records every asset id/path, and recommends live UI inside the device screen rect (not baked score/HP).

---

## 1. Forge inventory (read-only CLI)

### Scene

| Field | Value |
|-------|-------|
| **Name** | Hero Battle Results |
| **Scene id** | `15e769ad-468f-4d56-b310-762f09273dea` |
| **Storyboard id** | `9108d042-5ed3-4f60-b350-73e0fef6927f` |
| **Description** | “This will be one shot where the outcome of a battle will be printed” |
| **Story text** | “Once the Hero Defeats or Loses a Battle the Results will show here” |
| **Cast** | Hero (`974cc4f0-643d-4b5a-a6c5-b7f5e0bb2762`) — cast only; no fighter layers on these shots |
| **Scene background field** | empty (background lives on each shot via `backgroundVisualAssetId`) |

### Storyboard

| Field | Value |
|-------|-------|
| **Name** | Hero Battle Results Storyboard |
| **Id** | `9108d042-5ed3-4f60-b350-73e0fef6927f` |
| **Shot ids** | `9d88ccd7-…` (defeat), `8190c37e-…` (win) |

CLI used (read-only):

```bash
cd ~/Documents/Agencies/1182/IndieForgeAI
node out/cli/forge.js scene list --game game-neon-recall --json
node out/cli/forge.js scene show --id 15e769ad-468f-4d56-b310-762f09273dea --json
node out/cli/forge.js storyboard show --id 9108d042-5ed3-4f60-b350-73e0fef6927f --json
node out/cli/forge.js asset show <asset-id> --game game-neon-recall --json
```

### Shot list

Both shots: **16:9**, `durationSec: 3`, **no** clip/audio/event tracks, **no** background keys. Shared still background: Wrist Tablet.

#### Shot A — Defeat — `Battle Results`

| Field | Value |
|-------|-------|
| **Shot id** | `9d88ccd7-fcef-483b-aae4-6ddec76b21e5` |
| **Name** | Battle Results |
| **Background** | `backgroundVisualAssetId` = Wrist Tablet `e9c68a86-…` |

| zOrder | Layer id | Asset | Role | Approx pose (x,y / scale / rot°) |
|--------|----------|-------|------|----------------------------------|
| 1 | `15971c74-…` | Mission Failed Title | outcome label | 0.503, 0.343 / 1.0 / 352 |
| 2 | `e0f307e6-…` | Score Text | score | 0.515, 0.459 / 0.7 / 352 |
| 3 | `6528097c-…` | HP Text | HP | 0.521, 0.544 / 0.8 / 352 |
| 4 | `cdbaf019-…` | Retry Button | primary CTA | 0.456, 0.646 / 0.7 / 352 |
| 5 | `ff64bdd9-…` | Title Button | secondary CTA | 0.614, 0.608 / 0.7 / 352 |

#### Shot B — Victory — `Battle Results Win`

| Field | Value |
|-------|-------|
| **Shot id** | `8190c37e-dbe5-45a7-b505-cd684c91bb37` |
| **Name** | Battle Results Win |
| **Background** | same Wrist Tablet `e9c68a86-…` |

| zOrder | Layer id | Asset | Role | Approx pose (x,y / scale / rot°) |
|--------|----------|-------|------|----------------------------------|
| 1 | `3a2abf92-…` | Victory Title | outcome label | 0.505, 0.343 / 1.0 / 353 |
| 2 | `23f175f0-…` | Score Text | score | 0.511, 0.436 / 0.7 / 353 |
| 3 | `6059350d-…` | HP Text | HP | 0.522, 0.515 / 0.7 / 353 |
| 5 | `cfe9d216-…` | Title Button | secondary CTA | 0.615, 0.596 / 0.7 / 352 |
| 6 | `8f17375e-…` | **Next** Button | primary CTA | 0.461, 0.633 / 0.7 / 352 |

Note: Win shot uses **NEXT**, not RETRY. Defeat uses **RETRY**. Both share TITLE.

### Every asset (ids, names, paths)

Forge store paths (not yet in Unity `Assets/IndieForge/…`):

| Id | Name | Tags | Size | Image path |
|----|------|------|------|------------|
| `e9c68a86-7a87-4cb6-8a0a-2b3d9bd93551` | **Results Screen - Wrist Tablet** | results-screen, wrist-tablet, ui-background, **blank-screen** | 1920×1080 | `~/Library/Application Support/indie-forge-ai/assets/e9c68a86-7a87-4cb6-8a0a-2b3d9bd93551/image.png` |
| `84569fed-d3ff-4f4d-8fce-2aa1a5efc493` | Results Screen - Mission Failed Title | results-screen, ui-overlay, mission-failed | 551×240 | `…/assets/84569fed-d3ff-4f4d-8fce-2aa1a5efc493/image.png` |
| `5172c537-a3f5-4898-922e-52e7a10c219f` | Results Screen - Victory Title | results-screen, ui-overlay, victory | 583×163 | `…/assets/5172c537-a3f5-4898-922e-52e7a10c219f/image.png` |
| `cc9cdba4-c648-473f-a02d-a0261a25a604` | Results Screen - Score Text | results-screen, ui-overlay, score | 185×66 | `…/assets/cc9cdba4-c648-473f-a02d-a0261a25a604/image.png` |
| `7063922a-acef-411a-816e-e4fc12e35fb0` | Results Screen - HP Text | results-screen, ui-overlay, hp | 251×66 | `…/assets/7063922a-acef-411a-816e-e4fc12e35fb0/image.png` |
| `b7d58c4d-2ff5-4a10-8ca6-84aca8480295` | Results Screen - Retry Button | results-screen, ui-overlay, button, retry | 268×113 | `…/assets/b7d58c4d-2ff5-4a10-8ca6-84aca8480295/image.png` |
| `6e69d418-0039-4092-a54b-41b94c254b92` | Results Screen - Next Button | results-screen, ui-overlay, victory, next | 268×113 | `…/assets/6e69d418-0039-4092-a54b-41b94c254b92/image.png` |
| `30f56b04-9c2d-44d8-9768-0ef90721a085` | Results Screen - Title Button | results-screen, ui-overlay, button, title | 268×113 | `…/assets/30f56b04-9c2d-44d8-9768-0ef90721a085/image.png` |

Thumbnails sit beside each `image.png` as `thumbnail.png`.

### Definition relevance

`definition show` (theme-slot / mvp) **does not** yet list a Results theme slot. Flow language that matters:

- Adventure chain: **Title → Backstory → Adventure_Puzzle → Results** (no Walk / next-level in MVP).
- Win: 3 locks open → Finisher → **Results**. Loss: 0 HP → Defeat → **Results**.
- Tuning: hero HP 100; miss −10; `winGoesToResults: true`.
- MVP invent notes cut “next-level unlock” — after Gate Drone win, land on Results, not hover ride.

So the Game Definition already drives **when** Results appears and **what numbers** (HP/score from flow), but it does **not** yet describe the wrist-device layout, NEXT behavior, or Results music cue. Those should be added as a theme slot / mvp board item when Matt confirms.

---

## 2. Matt’s mockup intent vs current Unity scaffold

### Target look (mockups)

First-person forearm + **wrist device** (dark metal frame, neon magenta/cyan trim, glowing screen) over a dark circuit field.

**Device screen contents:**

| Variant | Outcome | Stats | Buttons |
|---------|---------|-------|---------|
| Victory | **VICTORY** (cyan, techno) | SCORE (live), HP cur / max (green) | **NEXT**, TITLE |
| Defeat | **MISSION FAILED** (red/pink glitch) | SCORE (live), HP cur / max | **RETRY**, TITLE |

### Current Unity (`Results.unity` + `ResultsController`)

- Plain navy / flat canvas text; no wrist art.
- Authored labels: `Title`, `Score`, `HP`; buttons `RetryButton`, `TitleButton`.
- CanvasScaler: reference **1920×1080**, match **0.5**.
- Controller shows `VICTORY` / `GAME OVER` (not “MISSION FAILED”), always wires **RETRY** + Title (relabeled **QUIT**), never **NEXT**.
- Score/HP already read live from `GameFlowManager` (`Score`, `PlayerHP` / `PlayerMaxHP`, `LastBattleWon`).

---

## 3. Mapping: Forge composition → Unity Results

### Recommended layering (bottom → top)

1. **Full-bleed background plane** — circuit atmosphere is already painted into the Wrist Tablet still (1920×1080). Treat that PNG as the scene background (`Image` stretch or camera-facing quad). No separate circuit asset today.
2. **Arm / device frame** — same Wrist Tablet PNG (`blank-screen` tag). The glowing empty screen is the “hole” for UI.
3. **Screen content rect** (child of a transform matched to the device screen: Forge layers sit at ~**352–353°** rotation, normalized x≈0.45–0.62, y≈0.34–0.65). Preferred contents:
   - Outcome title: either live TMP **or** Victory / Mission Failed title sprites (style is strong in the art).
   - **Live** TMP: `SCORE {n}`, `HP {cur} / {max}`.
   - **Live** buttons: NEXT|RETRY + TITLE (hit targets), optionally skinned with Next/Retry/Title button sprites as `Image` chrome with TMP labels, or pure TMP + 9-slice if sprites are too “baked.”
4. **No ShellHud / pad / battle chrome** on this scene (Results is its own scene load).

### Live UI vs baked overlays (decision)

**Prefer live TMP + buttons inside the screen rect.**

| Forge overlay | Use in Unity |
|---------------|--------------|
| Wrist Tablet | **Keep** as background / frame (blank screen). |
| Victory / Mission Failed Title | Optional decorative sprites **or** TMP with matching fonts/colors; if sprites stay, hide the opposite variant. |
| Score Text / HP Text PNGs | **Do not** use as the live values — they bake “SCORE 0” / “HP 100 / 100”. Keep as **layout/reference** only (or drop after layout is dialed). |
| Retry / Next / Title button PNGs | OK as button chrome; labels/actions must be live and variant-switched. |

Rationale: score and HP must reflect `GameFlowManager` (real battle outcome). Baked overlays fight that and recreate the duplicate-label problem if both sprites and TMP are shown.

### Victory vs defeat variants

Drive from `GameFlowManager.LastBattleWon` (already set before `GoResults`):

| | Victory (`true`) | Defeat (`false` / null-safe) |
|--|------------------|------------------------------|
| Title copy / art | VICTORY (cyan) | MISSION FAILED (not “GAME OVER”) |
| Primary button | **NEXT** → TBD (see open Q) | **RETRY** → `RetryAdventure()` |
| Secondary | TITLE → `ReturnToTitle()` | TITLE → `ReturnToTitle()` |
| Forge shot reference | Battle Results Win | Battle Results |

Do **not** play both Forge shots as a timeline; pick one static composition (or one still + live UI) per outcome.

### Entry cue / arm raise / tap-to-continue

Forge shots are **static** (3s duration, no event cues, no clips). There is **no** authored arm-raise animation in this storyboard yet.

Per Matt’s broader cue rule (tap-to-continue, no silent auto-advance):

- **MVP-safe default:** show the still + live UI immediately; buttons are the only advance (no timed auto-leave).
- **If Matt wants an entry beat:** either (a) a short still hold / CuePlayer “tap to continue” before enabling buttons, or (b) a future Forge clip of the arm raising, then hold on the Results still. Do **not** invent a timer that leaves Results without input.

### Music (single bus, one track)

- Continue **`ShellMusicService`** only — one active music source; no second bed on Results.
- Results Forge shots currently have **empty `audioTrack`** — no Results-specific bed authored.
- Plan: on Results enter, either keep the battle/world bed already playing, or crossfade once to a dedicated Results/Title bed **if** Matt supplies a clip — never stack. Mute any VideoPlayer audio (N/A here). No storyboard music blocks until exported and reviewed.

### Duplicate-label root cause and fix

**Root cause (current scaffold):**

1. Scene ships authored TMP nodes named `Title` / `Score` / `HP`.
2. `ResultsController.SetupUI` also searches `TitleText` / `ScoreText` / `HPText` and **creates** runtime copies when serialized refs are null / names don’t match.
3. Prior PlayMode / partial fixes left overlapping styles (VICTORY twice; SCORE/HP twice).
4. `DestroyDuplicateLabels` tries to reconcile `Title`↔`TitleText` by role, but is fragile if both stay enabled, if button labels also match names, or if sprites later add a second “VICTORY.”

**Fix when implementing (not this pass):**

- Single source of truth: one TMP per role under a `DeviceScreen` rect; serialize refs on `ResultsController`.
- Remove runtime `CreateText` for Results once the scene is authored, **or** only create when missing — never alongside an existing role.
- If title art sprites are used, disable TMP title **or** hide sprites — never both.
- Victory primary control is a separate `NextButton` (or reuse Retry slot with swapped label/action); stop forcing Title → “QUIT” if mockup says TITLE.

### Scaling across iPhone aspects

- Forge art is **16:9** (1920×1080). Unity scaler already 1920×1080 @ match 0.5.
- **Background:** letterbox or crop-to-fill the Wrist Tablet still; prefer **cover** (crop sides/top) so the forearm/device stay hero-framed on tall phones — confirm with Matt.
- **Screen UI:** parent all live text/buttons to a **ScreenRect** whose anchors follow the device screen (not full canvas). Bake Forge normalized (x,y) + ~352° rotation into that rect’s local transform once; then TMP uses stretch/anchors inside the rect so 19.5:9 / 20:9 don’t drift off the glass.
- Safe area: keep CTAs inside the glass; don’t pin to phone home-indicator insets unless the whole device art is scaled down.

### Driven by Game Definition (not hard-coded)

| Concern | Source of truth |
|---------|-----------------|
| When to show Results | Definition adventure loop + `CompleteEncounter` → `GoResults` |
| Win vs lose | Locks / HP rules in definition; `LastBattleWon` |
| HP / max / miss cost | Definition tuning (100 / −10); flow fields |
| Score | Flow (`Score`) — confirm scoring formula with Matt |
| Copy / buttons | Prefer a new **theme slot** “Results / Wrist Device” referencing this storyboard + live UI rules |
| NEXT destination | **Not** in definition yet — must not hard-code a second battle |

Avoid hard-coding “GAME OVER”, always-RETRY, or Quit-vs-Title without aligning to definition/theme slot text.

---

## 4. Export status (do not write into Unity without Matt’s OK)

### Current Unity IndieForge tree

- Manifest `exportedAt`: `2026-11-12T05:01:21Z`
- Storyboards in manifest: **only** Gate Drone Battle Animatic (`d43c1c66-…`)
- **None** of the eight Results asset ids appear under `Assets/IndieForge/game-neon-recall/`
- Definition already notes: official manifest still weak on assets/audio/storyboard; battle uses a **sidecar** `storyboard.json`

### Dry-run

```bash
node out/cli/forge.js export game-neon-recall --dry-run
# → Total files: 0 (“all up to date”)
```

That result is **misleading for Results**: incremental export compares against the existing Gate Drone package; it does **not** surface the new Hero Battle Results storyboard/props as pending copies. Results art still lives only under Forge’s Application Support store.

### What export is needed (when Matt says go)

1. **Re-export / extend package** so Unity receives:
   - Storyboard `9108d042-…` (or a Results sidecar parallel to the Gate Drone sidecar).
   - All eight prop PNGs under `assets/<id>/image.png` (at least Wrist Tablet + title/button chrome if live TMP replaces score/HP art).
2. Update `ForgeExportLoader` / Results bootstrap to resolve Results assets by id (same pattern as battle `LoadAssetImage`).
3. Refresh `definition.json` theme slot for Results after Matt confirms NEXT + music.
4. **Do not** run a live export into the Unity project until Matt approves; `--dry-run` only until then. If Forge CLI still reports 0 files, use a deliberate Results sidecar generator or Studio export of this storyboard — call that out before copying.

---

## 5. Implementation sketch (future code pass — not now)

1. Export/copy Wrist Tablet (+ optional chrome) into `Assets/IndieForge/…` after OK.
2. Rebuild `Results.unity`: background Image = Wrist Tablet; `DeviceScreen` rect rotated to match Forge; remove duplicate navy labels.
3. `ResultsController`: bind one TMP title / score / HP; show Next **or** Retry by `LastBattleWon`; TITLE → `ReturnToTitle()`; MISSION FAILED copy; stop Quit rename unless Matt wants Quit.
4. Music: touch only `ShellMusicService` (continue or one crossfade).
5. PlayMode: victory shows NEXT+TITLE, defeat RETRY+TITLE; score/HP match flow; assert ≤1 music source; screenshot both variants.
6. Leave Editor idle / harnesses disarmed after tests.

---

## 6. Open questions for Matt

1. **NEXT (MVP, first battle only):** back to **Title**, or a placeholder **“Coming soon”** (panel / toast) then Title? Definition currently ends the adventure at Results — no second encounter.
2. **TITLE vs QUIT:** mockup says TITLE; current controller forces QUIT. Keep **TITLE**?
3. **Entry cue:** static still OK for MVP, or do you want an **arm-raise** clip / tap-to-continue before buttons light up?
4. **Title treatment:** keep Forge **Victory / Mission Failed** sprites for style, or all-TMP with techno/glitch fonts?
5. **Score / HP overlays:** confirm **live TMP only** (drop baked Score/HP PNGs at runtime)?
6. **Background fit on tall iPhones:** cover-crop vs letterbox so the forearm stays framed?
7. **Results music:** continue battle bed, return to Title bed, or a new Results track (single bus)?
8. **Export:** OK to run a real Forge → Unity copy of the eight Results assets + Results storyboard/sidecar on the next pass?
9. **Theme slot:** add “Results / Wrist Device” to the Game Definition theme slots pointing at scene `15e769ad-…` / storyboard `9108d042-…`?
10. **Defeat copy:** confirm **MISSION FAILED** (Forge) over current **GAME OVER**.

---

## 7. Quick reference ids

```
Scene:      15e769ad-468f-4d56-b310-762f09273dea  Hero Battle Results
Storyboard: 9108d042-5ed3-4f60-b350-73e0fef6927f  Hero Battle Results Storyboard
Shot lose:  9d88ccd7-fcef-483b-aae4-6ddec76b21e5  Battle Results
Shot win:   8190c37e-dbe5-45a7-b505-cd684c91bb37  Battle Results Win
BG:         e9c68a86-7a87-4cb6-8a0a-2b3d9bd93551  Wrist Tablet (blank screen)
```
