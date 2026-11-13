# Main Menu Start Page Plan — Forge → Unity

**Status:** Plan only (no Unity / Forge write this pass).  
**Branch context:** `cursor/battle-flow-regression-a4ae`  
**Date:** 2026-11-13  

Matt authored a new Indie Forge scene + storyboard **Main Menu - Start Page** as the game’s starting point. This doc inventories that composition read-only, maps it onto Unity `Title.unity` / `TitleMenuController` + `GameStateService` routing, and records export / open questions.

---

## 1. Forge inventory (read-only CLI)

CLI used:

```bash
cd ~/Documents/Agencies/1182/IndieForgeAI
node out/cli/forge.js scene list --game game-neon-recall --json
node out/cli/forge.js scene show --id 523752e5-fb79-4451-82a8-04cdfeea4745 --json
node out/cli/forge.js storyboard show --id 4899757c-031d-4128-8bc2-c689cb8f71c5 --json
node out/cli/forge.js asset show <asset-id> --game game-neon-recall --json
node out/cli/forge.js asset-state list --asset <asset-id> --game game-neon-recall --json
node out/cli/forge.js audio show fe3cafb6-1784-4252-92f4-5cae1002fad2 --game game-neon-recall --json
node out/cli/forge.js export game-neon-recall --dry-run --target /tmp/forge-export-dry
```

### Scene

| Field | Value |
|-------|-------|
| **Name** | Main Menu - Start Page |
| **Scene id** | `523752e5-fb79-4451-82a8-04cdfeea4745` |
| **Storyboard id** | `4899757c-031d-4128-8bc2-c689cb8f71c5` |
| **Description** | “Where the game begins, allows access to modes, settings, controls, help etc” |
| **Background field** | “Something Neon Recall Like” (actual BG is shot `backgroundVisualAssetId`) |
| **Story text** | “Welcome to Neon Recall, where AI has taken over and you are here to take it back” |
| **Cast** | Hero `974cc4f0-…`, Gate Drone `a2366477-…` (cast only — no fighter layers on the shot) |
| **Attached presets** | Shake `93086927-…` (gate-drone miss tags — likely leftover attach; shot has its own shake) |

### Storyboard

| Field | Value |
|-------|-------|
| **Name** | Main Menu - Start Page Storyboard |
| **Id** | `4899757c-031d-4128-8bc2-c689cb8f71c5` |
| **Shot ids** | one: `60222793-2789-4792-8b36-04ab1f3fb604` |

### Shot — `Main Menu State 1`

| Field | Value |
|-------|-------|
| **Shot id** | `60222793-2789-4792-8b36-04ab1f3fb604` |
| **Aspect** | 16:9 |
| **durationSec** | 3 |
| **Background** | `backgroundVisualAssetId` = Main Menu - Background `56783b6c-…` |
| **eventCues** | **empty** (no authored Tap-to-continue cue) |
| **clipTrack** | empty |
| **cameraTrack** | empty |
| **backgroundKeys** | empty |
| **effectsTrack** | shake preset `5a490e73-…` at **t ≈ 1.688s** |
| **audioTrack** | SFX `fe3cafb6-…` (“Gate Security Panel Short Circuit”), role=sfx, **t=1**, duration 2s, loop=false |

#### Layers (bottom → top by zOrder)

| z | Layer id | Asset / content | Approx pose (x, y / scale / rot°) | Notes |
|---|----------|-----------------|-------------------------------------|-------|
| 1 | `4b23311d-…` | Neon Recall Arcade Main Menu Logo `66194a46-…` | 0.499, 0.236 / **2.4** / 0 | Timed `setState` keys: Energized Glow @1.05s → Glitch Surge @1.69s → Energized Glow @2.41s |
| 2 | `abda45dc-…` | Start Game Button `b7b5d209-…` | 0.504, 0.521 / 1.0 / 0 | Idle/Hover/Pressed/Disabled states |
| 3 | `67a2f30f-…` | Continue Button `f98cffbd-…` | 0.505, 0.629 / 1.0 / 0 | Idle/Hover/Pressed/Disabled |
| 4 | `6ee39f77-…` | Quit Button `43331007-…` | 0.506, 0.755 / 1.0 / 0 | Idle/Hover/Pressed/Disabled |
| 5 | `bf8051b2-…` | Help Icon `bc159c87-…` | 0.934, 0.115 / 0.4 / 0 | Top-right; Idle/Hover/Pressed |
| 6 | `bb657ba9-…` | Settings Icon `555415cb-…` | 0.055, 0.110 / 0.4 / 0 | Top-left; Idle/Hover/Pressed |
| 7 | `6d644e41-…` | **Text** “Adventure Lens Games  2026” | 0.506, 0.941 / 0.4 / 0 | Footer credit; live TMP preferred |

### Every asset (ids, names, paths)

Forge store root: `~/Library/Application Support/indie-forge-ai/`

| Id | Name | Category / tags | Size | Primary path |
|----|------|-----------------|------|--------------|
| `56783b6c-8f02-46a4-bd19-27e8ed61d885` | **Main Menu - Background** | prop / main-menu, ui-background | 1920×1080 | `…/assets/56783b6c-…/image.png` (no states) |
| `66194a46-a264-468c-a400-220f1c5bb5cc` | **Neon Recall Arcade Main Menu Logo** | logo | 256×256 states | `…/assets/66194a46-…/image.png` + states below |
| `b7b5d209-d222-4b42-9da8-80aacb291207` | **Main Menu - Start Game Button** | prop / start | 520×110 | `…/assets/b7b5d209-…/image.png` + Idle/Hover/Pressed/Disabled |
| `f98cffbd-56e9-4be4-ac54-462fe6e45948` | **Main Menu - Continue Button** | prop / continue | 520×110 | `…/assets/f98cffbd-…/image.png` + 4 button states |
| `43331007-913c-48dd-8533-eb22bc1c3162` | **Main Menu - Quit Button** | prop / quit | 520×110 | `…/assets/43331007-…/image.png` + 4 button states |
| `bc159c87-35b4-4add-bfab-264b981464e6` | **Main Menu - Help Icon** | prop / help | 128×128 | `…/assets/bc159c87-…/image.png` + Idle/Hover/Pressed |
| `555415cb-ad8a-42a1-86d0-395b442c67e2` | **Main Menu - Settings Icon** | prop / settings | 128×128 | `…/assets/555415cb-…/image.png` + Idle/Hover/Pressed |
| `fe3cafb6-1784-4252-92f4-5cae1002fad2` | **Gate Security Panel Short Circuit** | audio / sfx | 2.0s wav | `…/audio/fe3cafb6-…/audio.wav` |

#### Logo states (timed on the shot)

| State id | Name | File |
|----------|------|------|
| `b140b27e-f116-498e-a4c4-1df52fbc4644` | Energized Glow | `…/66194a46-…/state_b140b27e-….png` |
| `eea90cbd-0d18-44d3-9b19-c50bd4618c2e` | Glitch Surge | `…/66194a46-…/state_eea90cbd-….png` |

#### Effect preset (shot effectsTrack)

| Id | Type | Params |
|----|------|--------|
| `5a490e73-50b7-4f63-a168-7783952dcb0d` | shake | intensity 10, durationMs 500, frequency 20 |

---

## 2. Current Unity Title / shell routing

| Piece | Today |
|-------|--------|
| Scene | `Title.unity` (`ShellScenes.Title`) |
| Entry | Boot / `GameStateService.GoTitle` → `GameState.MainMenu` |
| Controller | `TitleMenuController`: **Adventure**, **Classic**, **Settings**, **Quit** (runtime-wired; creates missing buttons) |
| Adventure / Start | `GameFlowManager.StartNewGame()` → **`GoBattle`** (Gate Drone / `Adventure_Puzzle`) — Backstory/Walk skipped in shell |
| Classic | `LoadClassicMode()` → `GoClassic` / `Gameplay` |
| Settings | `ShellSettingsPanel.Open()` |
| Quit | Editor stop play / `Application.Quit()` |
| Results return | `ReturnToTitle()` → `GoTitle` (Victory NEXT + TITLE already land here) |
| Definition theme slot | **Title Screen** `f54df41a-…` → `"Title.unity scene, TitleController"` (stale vs shell `TitleMenuController`) |

Matt’s instruction for this plan: **Start → Gate Drone battle**; **Settings** and **Quit** stay shell defaults unless the storyboard shows otherwise. Storyboard **does** show Quit + Settings (icons) + Start; it does **not** show Classic; it **does** show Continue + Help.

---

## 3. Mapping: Forge → Unity Title

### Recommended composition (like Results)

Prefer **full-bleed background art** + **live interactive buttons** placed over the art (hit targets), not a pure baked non-interactive still.

1. **Background** — Main Menu Background PNG, cover-crop (16:9 authored → tall iPhone crops edges; keep logo + primary CTAs on-screen).
2. **Logo** — arcade logo Image; optional state swap (Energized ↔ Glitch) as a short flourish tied to the shake/SFX beat.
3. **Primary column (center)** — live Buttons skinned with Start / Continue / Quit sprites (or TMP labels + chrome if sprites fight accessibility).
4. **Corners** — Settings (top-left), Help (top-right) as live Buttons.
5. **Footer** — live TMP “Adventure Lens Games  2026”.
6. **No** Gate Drone / Hero fighter layers on this screen (cast is narrative only).

### Live UI vs baked art

| Forge element | Unity recommendation |
|---------------|----------------------|
| Background | **Keep** as full-bleed Image / cover-crop |
| Logo + states | **Keep** art; drive state changes in code (not as a blocking timeline) |
| Start / Continue / Quit button PNGs | **Chrome** for live `Button`s (Idle/Hover/Pressed); actions live |
| Settings / Help icons | Live `Button`s with icon sprites |
| Footer text | **Live TMP** (not a baked text layer) |
| Shot duration 3s | **Do not** auto-leave the menu when 3s elapses |

### Button → shell actions (recommended)

| Forge control | Recommended action |
|---------------|--------------------|
| **Start Game** | `GameFlowManager.StartNewGame()` → Gate Drone battle (`GoBattle`) — same as today’s Adventure |
| **Continue** | MVP: **disabled** (or hidden) until a save/continue path exists; do not invent a second battle entry |
| **Quit** | Existing shell Quit (`Application.Quit` / Editor stop) |
| **Settings** | Existing `ShellSettingsPanel.Open()` |
| **Help** | MVP: simple overlay (“Tap patterns on the gate pad…”) **or** defer — confirm with Matt |
| **Classic** | Not in Forge mockup — keep reachable via Settings sub-entry **or** drop from main chrome (confirm) |

### Intro cue / animation (Matt’s cue rule)

- Shot has **no `eventCues`**, so there is **no** authored Tap-to-continue gate.
- There **is** a ~1.0–2.4s logo state pulse + shake @1.69s + SFX @1.0s — a flourish, not a scene advance.
- Per Matt’s rule (**cues hold with Tap to continue; never auto-advance**):
  - **Recommended MVP:** menu is interactive immediately; play logo glitch + SFX + shake **once** as non-blocking polish (or on first open only).
  - **If Matt wants a gated intro:** CuePlayer-style “Tap to continue” **after** the flourish, then enable buttons — never a timer that starts the battle or leaves Title alone.
- Do **not** treat `durationSec: 3` as an auto-advance off the Main Menu.

### Music (single bus)

- Shot audio is **SFX only** (short-circuit wav) — not a music bed.
- Continue **`ShellMusicService`** only: one music source. On Title enter, play/keep the Title/menu bed if one is already authored for shell; **play the short-circuit as SFX**, never as a second music bus.
- Do not stack Gate Drone battle music under the menu.

### Layering & scaling

- Authored **16:9** (1920×1080 background).
- **Background:** cover-crop on tall phones so the neon field stays full-bleed; keep center column + corner icons inside safe area.
- **Logo** Forge scale **2.4** is composition scale — re-dial in Unity against the BG (don’t blindly multiply TMP/button sizes by 2.4).
- Corner icons at scale 0.4 sit near the top corners — respect notch / safe area insets on iPhone.
- Vertical stack Start → Continue → Quit should stay evenly spaced and readable at 16:9 and ~19.5:9 / 20:9.

### Game Definition driven

| Concern | Source of truth |
|---------|-----------------|
| Boot scene / return from Results | `ShellScenes.Title` + `GoTitle` / `ReturnToTitle` |
| Start → battle | Definition adventure loop + `StartNewGame` → Gate Drone |
| Settings / Quit | Shell defaults (already match storyboard intent) |
| Layout / art ids | New **theme slot** (see below) + `main-menu-theme.json` sidecar (parallel to Results) |
| Classic / Continue / Help | Confirm with Matt — not fully specified by definition today |

**Theme slot (recommended, not written this pass):** rename/update **Title Screen** (`f54df41a-…`) or add **Main Menu / Start Page** pointing at scene `523752e5-…`, storyboard `4899757c-…`, and asset ids above — same pattern as Results (`results-theme.json` + definition reference). Prefer forge-sidecar patch later; no Forge definition write in this plan pass.

### Results NEXT / TITLE routing

**Yes — Victory NEXT and Results TITLE should route here** (the Title / Main Menu start page), i.e. keep `ReturnToTitle()` → `GoTitle` → this scene once Title is rebuilt to the Forge layout. Do **not** invent a second “hub” scene id unless Matt wants `Title` renamed; swapping art/controller under `Title.unity` keeps all existing `ShellScenes.Title` call sites working.

---

## 4. Export status (do not write into Unity without Matt’s OK)

### Already in Unity IndieForge tree

- Logo `66194a46-…` **is already present** under `Assets/IndieForge/game-neon-recall/assets/66194a46-…/` (image + both states).
- **None** of the other Main Menu prop ids (`56783b6c`, `b7b5d209`, `f98cffbd`, `43331007`, `bc159c87`, `555415cb`) or the SFX `fe3cafb6` appear in that assets folder yet.

### Official `forge export --dry-run`

```bash
node out/cli/forge.js export game-neon-recall --dry-run --target /tmp/forge-export-dry
# → Total files: 14 (poses + Gate Drone clips only)
```

Same Results caveat: incremental export **does not** list storyboard UI props as pending copies. Main Menu art still lives primarily under Application Support.

### What to export when Matt says go (no copy this pass)

1. Background `56783b6c-…`
2. Start / Continue / Quit button packs (`b7b5d209`, `f98cffbd`, `43331007`) including Idle/Hover/Pressed(/Disabled)
3. Help + Settings icons (`bc159c87`, `555415cb`)
4. SFX `fe3cafb6-…/audio.wav` (optional for the logo flourish)
5. Storyboard/theme sidecar (`main-menu-storyboard.json` / `main-menu-theme.json`) + definition theme-slot patch (Results pattern)
6. Logo already in tree — verify meta/import settings only

`--dry-run` is OK for poses/clips; for these props expect a **sidecar copy** (as with Results), not a greenfield `forge export` alone.

---

## 5. Implementation sketch (future code pass — not now)

1. After Matt OK: copy props + optional SFX into `Assets/IndieForge/…`; add theme sidecar + definition Title/Main Menu slot patch.
2. Rebuild `Title.unity` (or runtime build like Results): BG cover-crop, logo, live button column, corner icons, footer TMP.
3. Retarget `TitleMenuController` (or replace): Start → `StartNewGame`; Settings/Quit shell defaults; Continue/Help per Matt answers; Classic placement confirmed.
4. Optional one-shot logo state + shake + SFX; never auto-start battle.
5. Music: `ShellMusicService` only; SFX separate.
6. Keep Results NEXT/TITLE → `GoTitle`.
7. PlayMode: Start loads Battle; Settings opens panel; Quit path smoke; screenshots 16:9 + tall iPhone; harnesses off / Editor idle after.

---

## 6. Open questions for Matt (with recommendations)

1. **Continue button:** hide/disable until saves exist, or wire to something now?  
   **Rec:** Disable (Pressed/Disabled art) for MVP; Start is the only adventure entry.

2. **Help icon:** what should it open?  
   **Rec:** Lightweight overlay with one paragraph of Gate Drone pad instructions; defer a full Controls scene.

3. **Classic mode:** absent from Forge mockup — keep on main column, bury under Settings, or cut from Title chrome?  
   **Rec:** Settings → “Classic Arcade” entry so the Start Page matches Forge; Classic remains reachable.

4. **Logo intro:** non-blocking flourish vs Tap-to-continue gate before buttons?  
   **Rec:** Non-blocking flourish (matches empty `eventCues`); if you want a gate, add an explicit CuePlayer hold — never timer-advance into battle.

5. **SFX + shake:** keep the short-circuit + shake on menu open?  
   **Rec:** Yes, once per open (or first open per session); not looped with the 3s shot duration.

6. **Music bed:** any Title music clip, or silence + SFX only?  
   **Rec:** Keep whatever Title bed `ShellMusicService` already uses; don’t promote the short-circuit wav to music.

7. **Background fit on tall iPhones:** cover-crop vs letterbox?  
   **Rec:** Cover-crop (Results precedent) so the neon field stays edge-to-edge.

8. **Replace `Title.unity` in place** vs new scene name?  
   **Rec:** Rebuild in place as `Title` so `GoTitle` / Results NEXT/TITLE keep working.

9. **Export:** OK to sidecar-copy Main Menu props + SFX + theme JSON on the next implement pass?  
   **Rec:** Yes after you confirm Continue/Help/Classic answers.

10. **Theme slot:** update definition “Title Screen” to this Forge scene/storyboard + asset ids?  
    **Rec:** Yes (Results-style reference string + `main-menu-theme.json`).

11. **Results NEXT / TITLE:** confirm they should land on this Main Menu Start Page?  
    **Rec:** **Yes** — same as today’s Title route.

---

## 7. Quick reference ids

```
Scene:      523752e5-fb79-4451-82a8-04cdfeea4745  Main Menu - Start Page
Storyboard: 4899757c-031d-4128-8bc2-c689cb8f71c5  Main Menu - Start Page Storyboard
Shot:       60222793-2789-4792-8b36-04ab1f3fb604  Main Menu State 1
BG:         56783b6c-8f02-46a4-bd19-27e8ed61d885  Main Menu - Background
Logo:       66194a46-a264-468c-a400-220f1c5bb5cc  Arcade Main Menu Logo
Start:      b7b5d209-d222-4b42-9da8-80aacb291207
Continue:   f98cffbd-56e9-4be4-ac54-462fe6e45948
Quit:       43331007-913c-48dd-8533-eb22bc1c3162
Help:       bc159c87-35b4-4add-bfab-264b981464e6
Settings:   555415cb-ad8a-42a1-86d0-395b442c67e2
SFX:        fe3cafb6-1784-4252-92f4-5cae1002fad2  Short Circuit (2s)
Shake:      5a490e73-50b7-4f63-a168-7783952dcb0d
```
