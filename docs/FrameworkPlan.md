# Neon Recall — Adventure Framework Plan (Game Shell → RPG)

**Status:** Awaiting Matt approval before any further implementation.  
**Sources (read-only):**  
- Live Forge definition: `forge definition show|export --game game-neon-recall` (still **legacy** Gate Drone tuning: `enemyHP 20`, `rounds 10`, `patternLength 4`).  
- Intended Gate Drone rules draft (not applied): `~/Documents/Agencies/1182/forge-sidecar/definition-patch-gate-drone.json`.  
- WIP checkpoint on `feature/gate-drone-mvp`: `de948e4` (definition export + incomplete loader/rules draft — not the approved framework).

**North star:** The framework is the core structure that lets a designer define **worlds, stages, encounters, enemies, puzzles, mini-games, maps, items, NPCs, and story** as data in Forge — without new Unity code per content piece. Unity ships **modules + interfaces**; Forge ships **instances**.

**MVP scope remains:** Gate Drone battle + playable shell only. Everything else is interfaces, stubs, and Forge schema notes so the RPG can grow without rewrites.

---

## 0. Summary diagram — Forge → Unity

```mermaid
flowchart TB
  subgraph Forge["Indie Forge (authoring)"]
    GD["Game Definition\npillars · flow · theme slots · MVP"]
    CH["Content hierarchy\nWorld > Stage > Encounter"]
    CHAR["Characters / Enemies\nstats · poseSet · puzzleModule"]
    MOD["Puzzle / MiniGame modules\n+ tuning profiles"]
    STORY["Story / Quests / Dialogue\nflags · beats · graphs"]
    PRES["Storyboards · clips · cameras"]
    GD --> CH
    CHAR --> CH
    MOD --> CH
    STORY --> CH
    PRES --> CH
  end

  subgraph Unity["Unity runtime"]
    LOAD["Definition + Content Loader"]
    REG["EncounterRegistry / Factory"]
    GSM["GameStateService / SceneRouter"]
    INPUT["Input contexts\nMenu · World · Battle · Dialogue"]
    COMB["Combatant model"]
    HUD["Display layers\nWorld · Battle · Dialogue"]
    CORE["Pluggable cores\nMemoryPad first"]
    PROG["Progression / Save"]
    SEAM["IEncounterPresenter\nstoryboard · cutscene · camera"]

    LOAD --> REG
    LOAD --> COMB
    LOAD --> HUD
    LOAD --> PROG
    REG --> GSM
    GSM --> INPUT
    GSM --> HUD
    REG --> CORE
    CORE --> COMB
    CORE --> SEAM
    COMB --> HUD
    PROG --> GSM
  end

  Forge -->|export JSON / manifest / sidecar| LOAD
```

**Data flow in one line:** Forge authors World→Stage→Encounter instances (with character, module, tuning, story, and presentation refs) → Unity loads them → factory builds an `IEncounter` → input context + HUD mode switch → core runs → combatant/events update → presenter cues fire → Results + save/unlock.

---

## 1. Content hierarchy (data-defined)

```
World
 └── Stage (zone / chapter area)
      └── Encounter
           type: Battle | Puzzle | MiniGame | MapNode | Story
```

| Level | Purpose | MVP | Later |
| --- | --- | --- | --- |
| **World** | Top container (e.g. Neon City). Unlocks, music defaults, map asset ref. | One implicit world stub (`world-neon-city`) | Multiple worlds |
| **Stage** | Area inside a world (checkpoint gate, district). Zone loader target. | One stage stub hosting Gate Drone | Walkable / node map stages |
| **Encounter** | Playable unit with typed contract | Gate Drone **Battle** only | Puzzle, MiniGame, MapNode, Story instances |

### 1.1 `IEncounter` contract

Single contract for every encounter type:

```csharp
public interface IEncounter
{
    string EncounterId { get; }
    string TypeId { get; }          // "battle" | "puzzle" | "minigame" | "map_node" | "story"
    void Begin(EncounterConfig config, IEncounterContext ctx);
    // Output: raise Completed(EncounterResult)
    event Action<EncounterResult> Completed;
}

public sealed class EncounterResult
{
    public bool Won;
    public RewardBundle Rewards;    // items, flags, unlocks, score
    public string NextRouteHint;    // optional: results / stage / dialogue id
}
```

- **Registry + factory** keyed by `typeId` (and optionally `moduleId`): `EncounterFactory.Create(config)` → concrete encounter.
- Host (`ShellBattleHost` today; later a generic `EncounterHost`) does not know Gate Drone specifics — only `IEncounter`.
- **MVP:** register `battle` → Gate Drone controller; stub factories for other typeIds that log “not implemented” and immediately complete or refuse.

### 1.2 Puzzle / mini-game modules (pluggable cores)

| Module id | Role | Phase |
| --- | --- | --- |
| `memory_pad` | Simon/security-pad core (`MemoryGameCore`) | **MVP** — only real module |
| `shape_recognize` | Classic shape cue (optional Adventure reuse) | Stub / later |
| `timing_tap` / other mini-games | Future modules | Scaffold registry only |

Encounter data chooses `moduleId` + `tuningProfileId`. Adding a new puzzle later = new core class + registry entry + Forge module definition — **not** a new scene pipeline.

### 1.3 Gate Drone as the first data-defined encounter

Illustrative instance (Forge would author this; Unity only maps fields):

```yaml
worldId: world-neon-city
stageId: stage-gate-checkpoint
encounter:
  id: enc-gate-drone
  typeId: battle
  moduleId: memory_pad
  enemyId: char-gate-drone
  heroId: char-hero
  tuningProfileId: tuning-gate-drone-encounter
  presentationRef: storyboard-gate-drone   # unused in MVP framework phases
  onComplete:
    win:  { route: Results, setFlags: [gate_drone_cleared], unlocks: [] }
    lose: { route: Results }
```

Rules come from the **patch draft** (3 locks, 3/4/5 from `1-5-7`, miss −10 HP, opened locks persist) — not from live legacy `enemyHP/rounds:10`. Enemy HP still exists on the combatant for future fights; Gate Drone win condition is **locks**, not enemy HP ≤ 0.

---

## 2. Shell architecture (MVP playable path)

Still the first thing to prove playable with placeholder visuals (pad/lock art, static bg, wide fixed camera). No storyboard on the critical path until Matt approves presentation.

| System | MVP behavior |
| --- | --- |
| **GameStateService / SceneRouter** | DDOL singleton; Boot → MainMenu → Battle ↔ Paused → Results; fade API; Classic → `Gameplay`; Walk unrouted |
| **Main menu** | Adventure, Classic, Settings (music/SFX PlayerPrefs), Quit; Adventure → Gate Drone encounter |
| **HUD + pause** | Battle-layer HUD; pause `timeScale=0` + input gate |
| **PadInput** | Battle-context pad; mouse/touch + keys 1–9 |
| **MemoryGameCore** | Pure C#; definition/fallback config; YOUR TURN never auto-advances |
| **Audio bus** | `AudioVolumeService` + `ShellMusicService` |
| **Presenter** | `NullEncounterPresenter` / flat placeholders; storyboard later |

Build phases 0–5 (definition intake → router → menu → HUD → input → memory core) stay as in the earlier plan: each local commit playable + tested, then **stop** for Matt before presentation.

---

## 3. RPG systems (design now; build by phase)

For each system: **what**, **Forge today vs needed**, **Unity consumption**, **phase**.

Legend: **MVP** = build for Gate Drone · **M2** = next milestone vertical slice · **Later** = scaffold only now.

---

### 3.1 User interactions (unified input)

**What:** One input stack for pad/puzzle, world move, interact/talk/pick-up, and UI navigation across touch, mouse, and keyboard. **Input contexts:** `Menu`, `World`, `Battle`, `Dialogue` — only one active; switching enables/disables action maps.

| Context | Actions (examples) |
| --- | --- |
| Menu | Navigate, Confirm, Cancel, Quit |
| World | Move, Interact, OpenInventory, OpenMap |
| Battle | PadTile(1–9), Pause; module-specific extras via module binder |
| Dialogue | Advance, ChooseOption(0..n), Skip |

**Forge today:** Nothing structured (interactions are free-text stubs).  
**Forge add:** Optional `inputContexts[]` / action catalogs are nice-to-have; not required to ship MVP if Unity owns defaults. Content can reference `interactPrompt` strings on map nodes/NPCs.  
**Unity:** `InputContextService` switches with `GameStateService`. MVP implements **Menu + Battle** fully; World/Dialogue are stubs that refuse or no-op.  
**Phase:** **MVP** Menu+Battle · **M2** World+Dialogue · Later remapping UI.

---

### 3.2 Combatant model

**What:** Data-defined hero/enemy: life/stats (HP; shield/energy later), damage/heal events, status hooks, and translation from puzzle outcomes → combat events.

```
Puzzle/module outcome
  → CombatEvent (DamageHero | DamageEnemy | Heal | ApplyStatus | UnlockLock | …)
  → CombatantState
  → HUD + Presenter
```

- Gate Drone: miss → `DamageHero(10)`; lock open → progress event (not necessarily enemy HP damage); win when locks==3. Enemy HP may still be authored for presentation/future but is **not** the MVP win gate.
- Future HP fights: successful pattern → `DamageEnemy(damagePerHit)` until enemy HP ≤ 0.

**Forge today:** `tuningProfiles` Hero Stats (`hp`, `maxHP`, `damagePerHit`); Gate Drone Encounter legacy enemy fields; `cast[]` empty. Manifest has characters/poses.  
**Forge add:** First-class `characters[]` / `enemies[]` in definition or content: `id`, `stats { maxHp, shield?, energy? }`, `poseSetRef`, `defaultModuleId`, `defaultTuningId`, `statusHooks?`. Keep tuning profiles for numeric overrides per encounter.  
**Unity:** `Combatant` runtime + event bus; characters loaded from definition/manifest.  
**Phase:** **MVP** hero HP + damage-on-miss + lock progress; enemy combatant record stubbed from Gate Drone data · **M2** bidirectional HP combat · Later statuses/shield/energy.

---

### 3.3 Game display (HUD layers)

**What:** Layered HUD modes driven by theme slots:

| Mode | Widgets |
| --- | --- |
| **World** | HP, quest tracker, interact prompt, mini-map stub |
| **Battle** | Hero HP (and enemy HP when relevant), puzzle widgets (lock strip), callouts, pause |
| **Dialogue** | Portrait + text box; pose swaps on speaker |

**Forge today:** Theme slots Title, Battle HUD, Backstory, Versus, Battle Moments (descriptions only).  
**Forge add:** Structured theme slot payloads (widget list, anchors, callout vocabulary). New slots: `World HUD`, `Dialogue UI`. Battle HUD per patch: locks + hero HP beside strip; no enemy HP bar for Gate Drone.  
**Unity:** `HudController` shows one mode; battle widgets can be module-contributed (`IBattleHudAddon` for lock strip).  
**Phase:** **MVP** Battle mode (+ Title/Results chrome) · **M2** Dialogue + World stubs wired · Later full mini-map / portraits polish.

---

### 3.4 World map and exploration

**What:** Walkable overworld or node graph; hero movement; nodes/triggers start encounters; zone/stage loader.

| Option | Pros | Cons | iOS note |
| --- | --- | --- | --- |
| **A. Node-based map** | Simple input, clear encounter gates, easy save, fits “checkpoint” fantasy | Less “exploration feel” | **Recommended for MVP→M2** — thumb-friendly, low gesture conflict |
| **B. Top-down walkable** | Classic RPG feel | Collision, camera, mobile stick/virtual pad, more QA | Better as Later once node slice works |
| **C. Linear ride (old Adventure_Walk)** | Cinematic travel | Not a map; cut from MVP route | Keep as **reference only**, unrouted |

**Recommendation:** **Node-based stage map for M2**; evaluate hover-ride art/tech only as a travel presentation between nodes later. Top-down is a subsequent upgrade path, same encounter triggers underneath.

**Forge today:** Flow text mentions Walk; interaction “Hover Ride Walk” deleted in patch; no map graph.  
**Forge add:** `worlds[]`, `stages[]` with `map: { mode: nodes|topdown, nodes[], links[] }`, node `trigger: startEncounter|startDialogue|giveItem`, `zoneSceneRef` or prefab id.  
**Unity:** `StageLoader` + `MapController` (node stub in M2).  
**Phase:** **MVP** no map — Title routes straight into Gate Drone encounter · **M2** one node stage (Gate node + maybe NPC node) · Later top-down or ride presentation.

---

### 3.5 Items and inventory

**What:** Pickups, inventory model, key items gating progress, encounter rewards.

**Forge today:** None.  
**Forge add:** `items[]` (`id`, `type: key|consumable|currency`, `stackable`, `iconRef`); encounter `rewards[]`; node/NPC `grantItem`.  
**Unity:** `InventoryService` + save integration; gate checks (`HasItem`).  
**Phase:** **MVP** `RewardBundle` stub on `EncounterResult` (may be empty) · **M2** one key item + inventory panel stub · Later consumables/economy.

---

### 3.6 NPCs and dialogue

**What:** NPC defs; data-driven dialogue sequences/graphs (portraits, pose swaps, branches, flags); hooks to grant items / start quests / start encounters.

**Forge today:** Theme “Backstory Panels”; empty `cast`; no dialogue schema.  
**Forge add:** `npcs[]` (`id`, `characterId`, `stageId`, `dialogueId`); `dialogues[]` nodes: `line`, `speakerId`, `pose`, `choices[]`, `setFlags`, `grantItem`, `startQuest`, `startEncounter`.  
**Unity:** `DialogueRunner` + Dialogue input context + Dialogue HUD.  
**Phase:** **MVP** none (Backstory optional open Q — if kept, can be a linear Story encounter stub) · **M2** one NPC + branched dialogue · Later full graph tooling.

---

### 3.7 Story delivery

**What:** Chapters → beats with flags/conditions; beats trigger dialogue, cutscenes (Runway clips), storyboard moments, or encounters via the **presentation seam**.

**Forge today:** `storySynopsis`, pillars, MVP board, backstory theme; storyboards live in export sidecar (shots/events) — not linked to a quest model.  
**Forge add:** `chapters[]` / `quests[]` / `beats[]` with `when: flag/condition`, `then: startDialogue|playStoryboard|playCutscene|startEncounter|setFlag`.  
**Unity:** `StoryDirector` listens to flags + encounter completion; calls presenter / router.  
**Phase:** **MVP** hard-wired beat: “Adventure selected → Gate Drone” (+ Results) · **M2** flag `gate_drone_cleared` + one follow-up beat · Later chapter tooling.

---

### 3.8 Save / progression

**What:** Save model: player position (stage/node), inventory, flags, cleared encounters, unlocked worlds/stages; Results routing uses this.

**Forge today:** Keep list mentions Adventure chain + singleton bootstrap; no save schema.  
**Forge add:** Optional `progression defaults` (starting flags, starting inventory). Content declares `unlocks` on rewards.  
**Unity:** `SaveService` (PlayerPrefs or JSON file); `ProgressionService` applies `EncounterResult`. Results: Retry (reload encounter), Main Menu; later Continue to stage map.  
**Phase:** **MVP** in-memory run state + Results (persist volume only, as now) · **M2** persist flags + cleared Gate Drone · Later full position/inventory/world unlocks.

---

### 3.9 Presentation seam (storyboards, cutscenes, cameras)

**What:** Logic and story never own cameras/clips directly. Encounters and StoryDirector emit cues; a presenter interprets them.

```csharp
public interface IEncounterPresenter
{
    void OnEncounterBoot(EncounterConfig config);
    // Module-agnostic + memory_pad-specific cues:
    void OnWatchStart(IReadOnlyList<int> pattern, int lockIndex);
    void OnTilePlayed(int tile, int index);
    void OnInputExpected();
    void OnCorrect(int tile, int index);
    void OnMiss(int expected, int actual, int heroHpAfter);
    void OnLockOpened(int opened, int total);
    void OnCombatEvent(CombatEvent e);
    void OnWin();
    void OnLose();
    void OnPausedChanged(bool paused);
    // Story / cinema (M2+):
    void PlayStoryboard(string refId);
    void PlayCutscene(string clipRef);
    void SetCamera(string presetRef);
}
```

**Forge today:** Storyboard sidecar, clips, presets, Versus/Battle Moments theme slots; Battle Cinematics interaction.  
**Forge add:** Stable `presentationRef` on encounters/beats; link beat → shot/cutscene ids.  
**Unity:** MVP `NullPresenter`; later `StoryboardPresenter` wrapping existing `StoryboardPlayer` — **no core changes**.  
**Phase:** **MVP** null/placeholder · Presentation milestone after Phase 5 approval · M2 wire one beat→clip.

---

## 4. Definition → framework mapping (Gate Drone / current Forge)

Treat the **patch draft** as intended combat rules until Matt applies it in Forge.

| Definition section | Maps to |
| --- | --- |
| Pillars | Design constraints (pad hack, MvC presentation later, one boss MVP) |
| puzzleCore / flow | Router policy; Walk cut; Results required |
| Interactions | Security pad → `memory_pad` module; Battle Cinematics → presenter; Walk deleted |
| Tuning Hero Stats | Combatant hero + miss damage |
| Tuning Gate Drone Encounter | `MemoryGameConfig` / encounter tuning (3-lock shape) |
| Theme slots | HUD modes / Title; Versus & Moments → presenter only |
| MVP board / keep-cut-invent | Scope gates; do not delete cut systems — unroute |

**Live vs intended tuning:** legacy `enemyHP/rounds:10/patternLength` → loader **fallback** to patch rules (3 locks, 3/4/5, 1-5-7, miss 10, HP 100) + warning. After patch apply + re-export, data-only pickup.

---

## 5. Forge schema: exists vs missing

### Exists today (usable)

| Area | Present |
| --- | --- |
| Meta | `gameId`, `stage`, pillars, synopsis, puzzleCore text |
| Theme slots | Name/description/reference strings |
| Interactions | Free-text + `assetRefs` |
| Tuning profiles | Named `params` bags (Hero, Gate Drone, Classic, Audio) |
| MVP / keep-cut-invent | Boards and lists |
| Export package | `manifest.json`, poses/clips/audio/assets, `storyboard.json` sidecar |
| Patch draft | Intended 3-lock Gate Drone params + flow without Walk |

### Missing for data-driven RPG (Matt to extend Forge)

| Priority | Add to Game Definition or content | Needed by |
| --- | --- | --- |
| **P0 MVP** | Apply 3-lock Gate Drone tuning patch; stable param names | Battle config |
| **P0 MVP** | Encounter instance fields: `id`, `typeId`, `moduleId`, `tuningProfileId`, `enemyId`, `heroId`, `onComplete` | Factory |
| **P0 MVP** | Character stub fields: `id`, `stats.maxHp`, `poseSetRef` (can mirror manifest) | Combatant |
| **P1 M2** | `worlds[]` / `stages[]` / node `map` | Exploration |
| **P1 M2** | `items[]`, rewards on encounters | Inventory |
| **P1 M2** | `npcs[]`, `dialogues[]` graph | Dialogue |
| **P1 M2** | `quests[]` / `beats[]` + flags | Story |
| **P1 M2** | Theme slots: World HUD, Dialogue UI (structured widgets) | Display |
| **P2 Later** | Statuses, shield/energy, multiple modules, top-down map, save defaults, input binding catalogs | Full RPG |
| **P2 Later** | `cast` / `linkedAssets` populated; finisher clip; presentationRef links beats→shots | Cinema polish |

MVP Unity code **must not** require P1/P2 fields — only clean interfaces + null stubs.

---

## 6. Existing Unity code: carry / refactor / sideline (no deletions)

| Asset | Proposal |
| --- | --- |
| `GameFlowManager` | Carry; thin toward `GameStateService` + Progression |
| `Shell*` (Bootstrap, Host, Hud, Pause, Pad, Settings, Music, Scenes, AudioVolume) | Carry as shell; Host becomes encounter-host |
| `IBattleSession` | Evolve toward `IEncounter` or adapt adapter |
| `GateHackBattleSession` / `StoryboardPlayer` | Sideline from critical path; keep for presenter |
| `GatePadView`, `LockStripView`, `GateKeypadAudio` | Carry as `memory_pad` views |
| `GateHackRules` WIP | Supersede with `MemoryGameCore` |
| `GameDefinition*` WIP | Keep direction; extend models when schema lands |
| `ForgeExportLoader` | Carry for art/audio ids |
| Classic / Walk | Untouched / unrouted |

---

## 7. Generic Adventure Lens vs Neon Recall–specific

| Generic (studio scaffolding) | Neon Recall–specific |
| --- | --- |
| World > Stage > Encounter + registry/factory | Gate Drone encounter instance + 1-5-7 growth |
| `IEncounter`, module registry | `memory_pad` lock-hack rules |
| Input contexts, HUD modes, Combatant, Save, StoryDirector, Presenter seam | Neon theme slots, Forge export layout, Gate art/tones |
| Node map controller | Neon City checkpoint stage content |

---

## 8. Phased delivery

### MVP — Gate Drone battle + shell (implement after plan approval)

Playable path: Title → (optional Backstory TBD) → Gate Drone battle → Results. Placeholder visuals. Definition loader with 3-lock fallback.

| Build | Deliverable |
| --- | --- |
| Phase 0 | Definition export + loader/mapper + fallback tests |
| Phase 1 | SceneRouter / GameStateService |
| Phase 2 | Main menu |
| Phase 3 | Battle HUD + pause |
| Phase 4 | PadInput (Battle context) |
| Phase 5 | `MemoryGameCore` + Gate Drone `IEncounter` + NullPresenter |

**Also in MVP (stubs only):** `IEncounter` + registry; module registry with `memory_pad`; `Combatant` hero HP; `EncounterResult`/rewards empty; presenter interface; InputContext Menu/Battle live, World/Dialogue stub; no map/NPC/items/quests/save graph.

**Stop** after Phase 5 for Matt — then presentation layer approval separately.

### M2 — Vertical slice (map, NPC, item, story beat)

- One **node** stage; Gate node reuses same encounter data.
- One NPC + dialogue graph; Dialogue context + HUD.
- One key item reward + inventory stub.
- Flag `gate_drone_cleared` + one StoryDirector beat.
- Save flags + cleared encounters.
- Optional: first real `PlayCutscene` / storyboard cue from a beat.

### Later

- Top-down map or ride-as-presentation between nodes.
- Enemy HP battles, statuses, shield/energy.
- More puzzle/mini-game modules.
- Multi-world unlocks, full quest chapters, rich World HUD / mini-map.
- Full StoryboardPresenter (cameras, punches, music crossfades).

---

## 9. Open questions for Matt

1. **Backstory on MVP route?** Patch includes it; shell guidance often skipped to Battle.  
2. **Apply 3-lock Forge patch** and freeze param names?  
3. **Encounter schema home:** Game Definition JSON vs separate content files under the export?  
4. **Node map for M2** — confirm recommendation.  
5. **Enemy HP on Gate Drone:** author for future/presentation but ignore for win — OK?  
6. **Callouts:** add UNLOCKED to Battle HUD theme vocabulary?  
7. **YOUR TURN** forever (no timeout) — confirm.  
8. **Results:** Retry = same encounter; after M2, Continue = stage map?  
9. **Settings/Quit** on Title — shell default OK without theme slot update?

---

## 10. Non-goals until approved

- Implementing M2/Later systems beyond stubs  
- Storyboard-driven battle timeline / camera punches as gameplay gates  
- Routing Adventure_Walk  
- Writing into Forge (read-only export only)  
- Push/PR unless Matt asks  

---

## 11. Approval ask

Please confirm or correct:

1. Data-driven World > Stage > Encounter + `IEncounter` factory as the long-term spine.  
2. MVP = Gate Drone + shell + stubs only; M2 = node map / NPC / item / beat slice.  
3. Node-based map recommendation for iOS.  
4. Combatant model with enemy HP for future, locks win for Gate Drone.  
5. Presenter seam cue list.  
6. Forge schema P0/P1 list — what you’ll add in Forge first.  

After approval, implementation resumes as **separate local commits** on `feature/gate-drone-mvp` (no push unless asked), Gate Drone playable first.
