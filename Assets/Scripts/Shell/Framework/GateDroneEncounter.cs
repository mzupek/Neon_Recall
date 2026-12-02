using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using AdventureLens.Core.Content;
using AdventureLens.Core.Flow;
using AdventureLens.Core.Life;
using AdventureLens.Core.Noise;
using AdventureLens.Core.Puzzles;
using AdventureLens.Core.Puzzles.CommBoard;
using AdventureLens.Core.Puzzles.MemoryPad;
using NeonRecall.IndieForge;
using NeonRecall.Title;
using NeonRecall.Shell.GateHack;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Gate Drone battle, run by the Core EncounterRunner (Brief, Intro, Ready, Play, Resolve, Outro,
    /// Effects, Return) with the Core memory_pad module, its rules baked from Forge. This class is the
    /// Neon Recall presentation: pad, lock strip, HUD and storyboard cues. StoryboardBattlePresenter is cues only.
    /// </summary>
    public sealed class GateDroneEncounter : MonoBehaviour, IEncounter, IBattleSession, IEncounterContext
    {
        public static GateDroneEncounter Active { get; private set; }

        private const float WatchStepDelay = 0.55f;

        private ShellBattleHost _host;
        private ShellHud _hud;
        private PadInput _padInput;
        private GatePadView _pad;
        private LockStripView _locks;
        private MemoryGameCore _core;
        private EncounterConfig _config;
        private IEncounterPresenter _presenter;
        private StoryboardBattlePresenter _storyPresenter;
        private ForgeExportLoader _export;
        private Combatant _hero;
        private Combatant _enemy;
        private PlayerLife _life;
        private EncounterRunner _runner;
        private NoiseBedBinding _noise;
        // SW10: phases[] (memory_pad, then the comm_board hack) and data-driven drone attacks. Only when the
        // export authors enc-gate-drone phases[]; a v3.0 Gate plays exactly as before.
        private PhasedModule _phased;
        private CommBoardModule _hack;
        private bool _hackActive;
        private readonly DroneHpMeter _droneHp = new DroneHpMeter();
        private List<AttackRowRecord> _attackRows;
        private IRng _attackRng;
        private DroneAttack _attack;
        private int _attackLock = -1;
        private float _glitchStart = -1f;
        private IDisposable _hackNoise;
        private IDisposable _hackStatic;
        private RectTransform _uiRoot;
        private Coroutine _flow;
        private bool _running;
        private bool _acceptingInput;
        private bool _forceMissOnce;
        private bool _completed;
        private bool _abortWatch;
        private bool _chromeHiddenForCue;
        private Button _echoButton;
        private Text _echoLabel;

        public string EncounterId => _config?.EncounterId ?? "enc-gate-drone";
        public string TypeId => "battle";
        public MemoryGameCore Core => _core;
        public bool IsWaitingForInput => (_core != null && _core.IsWaitingForInput) || IsHackWaitingForInput;

        /// <summary>SW10 phase 2: the comm hack is on YOUR TURN and taking pad presses.</summary>
        public bool IsHackWaitingForInput => _hackActive && _acceptingInput && _hack != null && _hack.IsWaitingForInput;
        public Button PatternEchoButton => _echoButton;

        /// <summary>The hero's one life (baked Forge settings.playerLife), shared by core, hero and HUD.</summary>
        public IPlayerLife Life => _life;

        /// <summary>The Core runner driving this encounter (Step 4).</summary>
        public EncounterRunner Runner => _runner;

        public ShellBattleHost Host => _host;
        public ShellHud Hud => _hud;
        public PadInput Pad => _padInput;
        public IEncounterPresenter Presenter => _presenter;

        public event Action<EncounterResult> Completed;

        public static GateDroneEncounter Create(ShellBattleHost host)
        {
            var go = new GameObject("GateDroneEncounter");
            go.transform.SetParent(host.transform, false);
            var enc = go.AddComponent<GateDroneEncounter>();
            enc._host = host;
            return enc;
        }

        public void Begin()
        {
            // Step 4: rules come from the baked ContentDatabase; definition.json is an editor-only fallback.
            Begin(EncounterConfig.Load(NeonRecallContent.GateDroneEncounterKey), this);
        }

        public void Begin(EncounterConfig config, IEncounterContext ctx)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _host = ctx?.Host ?? _host;
            _hud = ctx?.Hud ?? _host?.Hud;
            _padInput = ctx?.Pad ?? _host?.GetComponent<PadInput>() ?? _host?.GetComponent<ShellPadInput>();
            _completed = false;
            _running = true;
            Active = this;

            InputContextService.SetContext(InputContext.Battle);
            Time.timeScale = 1f;

            _export = ForgeExportLoader.LoadOrThrow();
            // Step 3: one PlayerLife from the baked Forge content (NeonRecallContent.asset), shared by the
            // core, the hero Combatant and the hearts HUD. Miss damage comes from the encounter's tuning.
            var content = NeonRecallContent.Database;
            var memory = WithMissDamage(_config.Memory, NeonRecallLife.MissDamage(content, NeonRecallContent.GateDroneEncounterKey, _config.Memory.missDamage));

            // Step 4: the Core runner briefs the encounter: a fresh life (refilled at encounter start) and
            // the memory_pad module built for it. A world-start replay skips a Gate already won.
            _runner = new EncounterRunner(AdventureSessionService.Current,
                () => _life = NeonRecallLife.CreateForEncounter(content, NeonRecallContent.DifficultyKey));
            var gateRecord = content != null ? content.FindEncounter(NeonRecallContent.GateDroneEncounterKey) : null;
            bool phased = PhasedModule.HasPhases(gateRecord) && gateRecord.phases[0].moduleId == MemoryPadModule.TypeId;
            if (PhasedModule.HasPhases(gateRecord) && !phased)
            {
                Debug.LogError("[GateDroneEncounter] phases[0] is not memory_pad; playing the single-phase Gate.");
            }

            Func<IPlayerLife, IPuzzleModule> build = life => new MemoryPadModule(MemoryGameCore.ToSettings(memory), life);
            if (phased) build = life => BuildPhased(gateRecord, memory, content, life);
            if (!_runner.Begin(NeonRecallContent.GateDroneEncounterKey, build))
            {
                Debug.Log("[GateDroneEncounter] Gate already won this session; world-start replay does not refight it.");
                _running = false;
                _completed = true;
                if (_host != null) _host.ReportAlreadyCleared();
                return;
            }

            _core = new MemoryGameCore(memory, _phased != null ? (MemoryPadModule)_phased.Modules[0] : (MemoryPadModule)_runner.Module);
            // SW3: the encounter's (or its world's) noise profile on the noise bus; silent when none is authored.
            _noise?.Dispose();
            _noise = NoiseBedBinding.BeginForEncounter(NeonRecallContent.GateDroneEncounterKey);
            _hero = new Combatant(_config.HeroId ?? "char-hero", _life);
            // Enemy HP may be authored for future fights; ignored for Gate Drone win.
            _enemy = new Combatant(_config.EnemyId ?? "char-gate-drone", 20);

            EnsureUi();
            if (ctx?.Presenter != null)
            {
                _presenter = ctx.Presenter;
            }
            else
            {
                _storyPresenter = StoryboardBattlePresenter.Create(_uiRoot, _export);
                // Keep pad/locks above the storyboard stage for readability.
                if (_pad != null) _pad.transform.SetAsLastSibling();
                if (_locks != null) _locks.transform.SetAsLastSibling();
                _presenter = _storyPresenter;
            }

            WireCore();
            CuePlayer.FullscreenCueActiveChanged -= OnFullscreenCueActiveChanged;
            CuePlayer.FullscreenCueActiveChanged += OnFullscreenCueActiveChanged;
            _presenter.OnEncounterBoot(_config);
            SyncHud();
            _hud.ShowHearts(_life);
            // SW9: the Wrist Comm face beside the shared hearts (absent until Forge exports the slot and commBoard).
            WristCommHud.Attach(_hud, AdventureSessionService.Current.Comm, _export);

            _hud.SetVisible(false, immediate: true);
            _locks.SetVisible(false);
            _pad.SetVisible(false);
            _pad.SetInputEnabled(false);

            _flow = StartCoroutine(RunEncounter());
            Debug.Log($"[GateDroneEncounter] Begin id={EncounterId} locks={_config.Memory.lockCount} fallback={_config.Memory.usedDefinitionFallback} " +
                      $"life={_life.Points}/{_life.MaxPoints} hearts={_life.Hearts} missDamage={memory.missDamage} baked={(content != null)}");
        }

        private void OnFullscreenCueActiveChanged(bool active)
        {
            if (active)
            {
                SetBattleChromeVisible(false);
                return;
            }
            // Keep chrome hidden between boot cues (core still Idle) and only restore in battle.
            if (_core != null && _core.Phase != MemoryPhase.Idle)
            {
                SetBattleChromeVisible(true);
            }
        }

        /// <summary>
        /// Hide pad / locks / HUD / callouts during fullscreen cues so title text is readable.
        /// </summary>
        public void SetBattleChromeVisible(bool visible)
        {
            _chromeHiddenForCue = !visible;
            if (_hud != null)
            {
                if (!visible) _hud.HideCalloutImmediate();
                _hud.SetVisible(visible, immediate: true);
            }
            if (_pad != null)
            {
                _pad.SetVisible(visible);
                if (!visible) _pad.SetInputEnabled(false);
            }
            if (_locks != null) _locks.SetVisible(visible);
        }

        public void Tick()
        {
            _runner?.Tick(Time.deltaTime);
        }

        public void OnPadPressed(int buttonNumber)
        {
            if (!_running || !_acceptingInput) return;
            if (_host != null && _host.PauseMenu != null && _host.PauseMenu.IsPaused) return;
            _pad?.HandlePress(buttonNumber);
        }

        public void End()
        {
            // Pause and quit mid-fight: Abort fires no win or lose effects. After Return this is a no-op.
            if (!_completed) _runner?.Abort();
            StopNoise();
            _running = false;
            _acceptingInput = false;
            if (_flow != null)
            {
                StopCoroutine(_flow);
                _flow = null;
            }

            if (Active == this) Active = null;
        }

        /// <summary>The on-screen keypad (its buttons are the real touch controls).</summary>
        public GatePadView PadView => _pad;

        /// <summary>
        /// Read-only: the keypad tile the player should press next (memory phase or the hack), for a bot that plays
        /// through the real on-screen buttons. False when the game is not waiting for a press.
        /// </summary>
        public bool TryGetExpectedPad(out int tile)
        {
            tile = 0;
            if (IsHackWaitingForInput)
            {
                var round = _hack.CurrentRound;
                if (round == null || _hack.InputIndex >= round.Expected.Count) return false;
                tile = round.Expected[_hack.InputIndex];
                return true;
            }

            if (_core == null || !_core.IsWaitingForInput || _core.InputIndex >= _core.Pattern.Count) return false;
            tile = _core.Pattern[_core.InputIndex];
            return true;
        }

        public void DebugForceMissOnce() => _forceMissOnce = true;

        public void DebugPressExpected()
        {
            if (IsHackWaitingForInput)
            {
                var round = _hack.CurrentRound;
                if (round != null && _hack.InputIndex < round.Expected.Count) HandleHackPad(round.Expected[_hack.InputIndex]);
                return;
            }

            if (_core == null || !_core.IsWaitingForInput) return;
            if (_core.InputIndex >= _core.Pattern.Count) return;
            HandlePad(_core.Pattern[_core.InputIndex]);
        }

        public void DebugPressWrong()
        {
            if (_core == null || !_core.IsWaitingForInput) return;
            if (_core.InputIndex >= _core.Pattern.Count) return;
            int expected = _core.Pattern[_core.InputIndex];
            HandlePad(expected == 9 ? 1 : expected + 1);
        }

        /// <summary>Test: advance watch without waiting realtime delays.</summary>
        public void DebugFinishWatchImmediate()
        {
            _abortWatch = true;
            if (_core != null && _core.Phase == MemoryPhase.Watch)
            {
                _core.FinishWatch();
            }
        }

        private void EnsureUi()
        {
            // Stage root hosts storyboard; pad/locks get their own explicit sort canvas.
            var stageCanvas = BattleLayerStack.EnsureOverlayCanvas("BattleCanvas_Stage", BattleLayerStack.Background);
            var rootGo = new GameObject("GateDroneBattleRoot");
            rootGo.transform.SetParent(stageCanvas.transform, false);
            _uiRoot = rootGo.AddComponent<RectTransform>();
            _uiRoot.anchorMin = Vector2.zero;
            _uiRoot.anchorMax = Vector2.one;
            _uiRoot.offsetMin = Vector2.zero;
            _uiRoot.offsetMax = Vector2.zero;

            FixWideCamera();

            var padCanvas = BattleLayerStack.EnsureOverlayCanvas("BattleCanvas_Pad", BattleLayerStack.Pad);
            var padRoot = new GameObject("PadRoot").AddComponent<RectTransform>();
            padRoot.SetParent(padCanvas.transform, false);
            padRoot.anchorMin = Vector2.zero;
            padRoot.anchorMax = Vector2.one;
            padRoot.offsetMin = Vector2.zero;
            padRoot.offsetMax = Vector2.zero;

            // Phone-first: the lock strip and keypad live in the safe area (notches and home bars stay clear).
            var padSafe = NeonRecall.Shell.PhoneLayout.CreateSafeAreaRoot(padRoot, "SafeArea");
            _locks = LockStripView.Create(padSafe, _export);
            _pad = GatePadView.Create(padSafe, _export);
            _pad.OnButtonPressed += HandlePad;
            BuildEchoButton(padSafe);
        }

        private void BuildEchoButton(RectTransform safe)
        {
            var go = new GameObject(World1HoverConfig.EchoButtonName, typeof(RectTransform));
            go.transform.SetParent(safe, false);
            var rt = (RectTransform)go.transform;
            var r = NeonRecall.Shell.PhoneLayout.World1.EchoButton;
            rt.anchorMin = new Vector2(r.X, r.Y);
            rt.anchorMax = new Vector2(r.X + r.W, r.Y + r.H);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.35f, 0.2f, 0.85f, 0.72f);
            _echoButton = go.AddComponent<Button>();
            _echoButton.targetGraphic = img;
            _echoButton.onClick.AddListener(TryUsePatternEcho);
            var tGo = new GameObject("Label", typeof(RectTransform));
            tGo.transform.SetParent(go.transform, false);
            var tr = (RectTransform)tGo.transform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;
            _echoLabel = tGo.AddComponent<Text>();
            _echoLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _echoLabel.fontSize = 36;
            _echoLabel.alignment = TextAnchor.MiddleCenter;
            _echoLabel.color = Color.white;
            _echoLabel.raycastTarget = false;
            _echoLabel.resizeTextForBestFit = true;
            _echoLabel.resizeTextMinSize = 22;
            _echoLabel.resizeTextMaxSize = 40;
            _echoLabel.text = "ECHO";
            go.SetActive(false);
        }

        private void TryUsePatternEcho()
        {
            var comm = AdventureSessionService.Current != null ? AdventureSessionService.Current.Comm : null;
            if (comm == null) return;
            var used = _hackActive
                ? comm.TryEcho(_hack)
                : (_core != null && _core.Module != null && comm.TryEcho(_core.Module));
            if (used) Debug.Log("[Gate] Pattern Echo");
            RefreshEchoButton();
        }

        private void RefreshEchoButton()
        {
            if (_echoButton == null) return;
            var comm = AdventureSessionService.Current != null ? AdventureSessionService.Current.Comm : null;
            var echo = comm != null ? comm.EchoPower : null;
            var charges = echo != null && comm != null ? comm.PowerCharges(echo.id) : 0;
            var available = echo != null && comm != null && comm.IsPowerAvailable(echo.id) && charges > 0;
            var yourTurn = IsWaitingForInput;
            _echoButton.gameObject.SetActive(available);
            _echoButton.interactable = available && yourTurn;
            if (_echoLabel != null) _echoLabel.text = available ? "ECHO x" + charges : "ECHO";
        }

        private static void FixWideCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.orthographic = true;
            if (cam.orthographicSize < 5.5f) cam.orthographicSize = 5.5f;
        }

        private void WireCore()
        {
            _core.WatchStarted += (pattern, lockIndex) =>
            {
                _presenter.OnWatchStart(pattern, lockIndex);
                if (_flow != null) { /* run loop owns playback */ }
            };
            _core.OnYourTurn += () =>
            {
                _hud.ShowCallout("YOUR TURN", persistent: true);
                _presenter.OnInputExpected();
                _acceptingInput = true;
                _pad.SetInputEnabled(true);
                RefreshEchoButton();
            };
            _core.CorrectPress += (tile, index) => _presenter.OnCorrect(tile, index);
            _core.Missed += (expected, actual, hp) =>
            {
                // The core already took the miss off the shared life; the hero Combatant reads that same life.
                _presenter.OnMiss(expected, actual, hp);
                _noise?.Notify(NoiseEvent.Miss);
            };
            _core.LockOpened += (opened, total) =>
            {
                _presenter.OnLockOpened(opened, total);
                // A memory_pad lock is one pattern round.
                _noise?.Notify(NoiseEvent.Round);
            };
            // Two-phase Gate: phase 1 opening the locks is not the encounter's win; the Finisher plays after the hack.
            _core.Won += () =>
            {
                if (_hack == null) _presenter.OnWin();
            };
            _core.Lost += () => _presenter.OnLose();
        }

        private IEnumerator RunEncounter()
        {
            // Presentation intro first (skippable). Logic starts after.
            // Boot cues (Establish/VS) already hide chrome via CuePlayer event.
            yield return _presenter.CoPlayBootIntro();
            if (!_running) yield break;

            _runner.IntroDone();
            SetBattleChromeVisible(true);
            // READY, SET, HACK is part of the boot intro; the module starts here (Play).
            _runner.ReadyDone();
            while (_running && _core.Phase != MemoryPhase.Won && _core.Phase != MemoryPhase.Lost)
            {
                if (_core.Phase == MemoryPhase.Watch)
                {
                    ApplyDroneAttack();
                    if (_core.Phase != MemoryPhase.Watch) continue; // a damage attack emptied life
                    yield return PlayWatch(_core.Pattern);
                    if (!_running) yield break;
                    if (_core.Phase == MemoryPhase.Watch)
                    {
                        _core.FinishWatch();
                    }
                    // YOUR TURN — wait forever until Press resolves pattern or miss.
                    if (_core.IsWaitingForInput)
                    {
                        yield return WaitForYourTurnResolution();
                    }
                }
                else if (_core.Phase == MemoryPhase.ResolvingMiss)
                {
                    // Cue owns fullscreen chrome; callout would fight the Miss clip.
                    SyncHud();
                    yield return _presenter.CoAwaitPendingCue();
                    if (!_chromeHiddenForCue) SetBattleChromeVisible(true);
                    if (_core.Phase == MemoryPhase.Lost) break;
                    _core.ContinueAfterMiss();
                }
                else if (_core.Phase == MemoryPhase.ResolvingUnlock)
                {
                    _locks.SetOpened(_core.LocksOpened);
                    SyncHud();
                    yield return _presenter.CoAwaitPendingCue();
                    if (!_chromeHiddenForCue) SetBattleChromeVisible(true);
                    _core.ContinueAfterUnlock();
                }
                else
                {
                    yield return null;
                }
            }

            if (_core.Phase == MemoryPhase.Won)
            {
                _locks.SetOpened(_core.LocksOpened);
                yield return _presenter.CoAwaitPendingCue();
                if (_hack != null && _phased != null && ReferenceEquals(_phased.Current, _hack))
                {
                    // Phase 2: the wrist-comm hack. onWin fires once, after it (PhasedModule).
                    yield return RunHack();
                    if (!_running) yield break;
                    var hackWon = _hack.Phase == CommBoardPhase.Won;
                    if (hackWon) _presenter.OnWin();
                    else _presenter.OnLose();
                    yield return _presenter.CoAwaitPendingCue();
                    Finish(hackWon);
                }
                else
                {
                    Finish(true);
                }
            }
            else if (_core.Phase == MemoryPhase.Lost)
            {
                yield return _presenter.CoAwaitPendingCue();
                Finish(false);
            }
        }

        private IEnumerator PlayWatch(IReadOnlyList<int> pattern)
        {
            _abortWatch = false;
            _acceptingInput = false;
            _pad.SetInputEnabled(false);
            _pad.ResetAllIdle();
            _hud.SetRound(_core.LocksOpened + 1, _config.Memory.lockCount);
            _hud.ShowCallout("WATCH", persistent: true);
            SyncHud();

            for (int i = 0; i < pattern.Count; i++)
            {
                if (_abortWatch || !_running) yield break;
                int tile = pattern[i];
                if (!IsGlitched(i)) _pad.FlashLit(tile, WatchStepDelay * 0.8f);
                _pad.PlayButtonAudio(tile);
                _presenter.OnTilePlayed(tile, i);
                yield return new WaitForSecondsRealtime(WatchStepDelay);
            }

            if (_abortWatch || !_running) yield break;
            yield return new WaitForSecondsRealtime(0.2f);
        }

        private IEnumerator WaitForYourTurnResolution()
        {
            // Indefinite wait — no timeout advances the core. Presenter never Presses.
            while (_running && _core.IsWaitingForInput)
            {
                // Cues must not accept pad input; keep gate closed while a cue plays.
                bool cue = _presenter != null && _presenter.IsCuePlaying;
                if (cue)
                {
                    _acceptingInput = false;
                    _pad.SetInputEnabled(false);
                }
                else if (!_acceptingInput)
                {
                    _acceptingInput = true;
                    _pad.SetInputEnabled(true);
                }

                if (!cue && _forceMissOnce)
                {
                    _forceMissOnce = false;
                    DebugPressWrong();
                }

                yield return null;
            }

            // After Press, core is ResolvingMiss / ResolvingUnlock / Won / Lost.
            _acceptingInput = false;
            _pad.SetInputEnabled(false);
        }

        private void HandlePad(int button)
        {
            if (_hackActive)
            {
                HandleHackPad(button);
                return;
            }

            if (!_running || !_acceptingInput) return;
            if (_presenter != null && _presenter.IsCuePlaying) return;
            if (_host != null && _host.PauseMenu != null && _host.PauseMenu.IsPaused) return;
            if (_core == null || !_core.IsWaitingForInput) return;

            var result = _core.Press(button);
            SyncHud();
            if (result == MemoryPressResult.Miss || result == MemoryPressResult.PatternComplete)
            {
                _acceptingInput = false;
                _pad.SetInputEnabled(false);
            }
        }

        private void SyncHud()
        {
            if (_hud == null || _core == null) return;
            _hud.SetHeroHp(_core.HeroHp, _life != null ? _life.MaxPoints : _config.Memory.heroMaxHp);
            _hud.SetRound(Mathf.Min(_core.LocksOpened + 1, _config.Memory.lockCount), _config.Memory.lockCount);
            _hud.SetLocksOpened(_core.LocksOpened);
            RefreshEchoButton();
        }

        private void Finish(bool won)
        {
            if (_completed) return;
            _completed = true;
            _running = false;
            StopNoise();
            _acceptingInput = false;

            // Outro done (the win or lose cue was tapped through): the runner runs the encounter's own
            // onWin or onLose list through the effect engine and picks the exit.
            var exit = won ? EncounterExit.Results : EncounterExit.ContinueScreen;
            if (_runner != null && _runner.State == EncounterRunnerState.Outro)
            {
                _runner.OutroDone();
                var outcome = _runner.Outcome;
                won = outcome.Won;
                exit = outcome.Exit;
                foreach (var deferred in outcome.Effects.Deferred)
                {
                    Debug.LogWarning($"[GateDroneEncounter] Effect {deferred.kind} ({deferred.targetId}) has no handler until Step 6; not applied.");
                }

                Debug.Log($"[GateDroneEncounter] Runner done won={won} exit={exit} misses={outcome.Misses} damage={outcome.DamageTaken} " +
                          $"effectsApplied={outcome.Effects.Applied.Count} deferred={outcome.Effects.Deferred.Count}");
            }

            var result = new EncounterResult
            {
                Won = won,
                NextRouteHint = exit == EncounterExit.Results ? "Results" : exit.ToString()
            };
            if (won) result.Rewards.Flags.Add("gate_drone_cleared");
            if (exit == EncounterExit.ContinueScreen) AdventureSessionService.RecordLoss(NeonRecallContent.GateDroneEncounterKey);
            NeonRecallLifeReport.Record(_life);

            ProgressionService.ApplyResult(result, EncounterId);
            StoryDirector.NotifyEncounterCompleted(EncounterId, won);
            Completed?.Invoke(result);

            if (_host != null)
            {
                if (exit == EncounterExit.Results) _host.ReportWin();
                else if (exit == EncounterExit.GameOver) _host.ReportGameOver();
                else _host.ReportLoss();
            }
        }

        private static MemoryGameConfig WithMissDamage(MemoryGameConfig src, int missDamage)
        {
            return new MemoryGameConfig
            {
                heroMaxHp = src.heroMaxHp,
                missDamage = missDamage,
                lockCount = src.lockCount,
                patternLengths = src.patternLengths,
                startPattern = src.startPattern,
                missResetsCurrentLock = src.missResetsCurrentLock,
                openedLocksPersist = src.openedLocksPersist,
                usedDefinitionFallback = src.usedDefinitionFallback,
                sourceNotes = src.sourceNotes
            };
        }

        private PhasedModule BuildPhased(EncounterRecord gate, MemoryGameConfig memory, ContentDatabase content, IPlayerLife life)
        {
            var comm = AdventureSessionService.Current.Comm;
            var difficulty = content.FindDifficulty(NeonRecallContent.DifficultyKey);
            _phased = new PhasedModule(gate.phases, (i, phase) =>
            {
                if (phase.moduleId == MemoryPadModule.TypeId)
                {
                    var miss = MissDamageRule.Resolve(memory.missDamage, gate, phase, difficulty);
                    return new MemoryPadModule(MemoryGameCore.ToSettings(WithMissDamage(memory, miss)), life);
                }

                if (phase.moduleId == CommBoardModule.TypeId)
                {
                    var setup = CommBoardSetupFactory.FromEncounter(gate, phase, difficulty, PhasedModule.PadsFor(phase, comm), null);
                    _hack = new CommBoardModule(setup, life);
                    return _hack;
                }

                return PuzzleModuleRegistry.Create(phase.moduleId);
            });
            _attackRows = content.FindAttackTable(NeonRecallContent.GateDroneAttackTableName)?.rows;
            _attackRng = new SeededRng(Environment.TickCount);
            Debug.Log($"[GateDroneEncounter] Phased Gate: {_phased.Phases.Count} phases, attacks={(_attackRows?.Count ?? 0)} rows, hack pads={(_hack != null ? string.Join(",", PhasedModule.PadsFor(gate.phases[1], comm)) : "-")}");
            return _phased;
        }

        /// <summary>Once per lock: roll the drone's attack (weight, minRound, maxRound) and apply it before playback.</summary>
        private void ApplyDroneAttack()
        {
            if (_phased == null || _attackRows == null || _attackRows.Count == 0) return;
            int lockIndex = _core.LocksOpened;
            if (lockIndex == _attackLock) return; // a miss replays the attacked pattern; no new roll
            _attackLock = lockIndex;
            _glitchStart = -1f;
            _attack = DroneAttackPlanner.Pick(_attackRows, lockIndex + 1, _attackRng);
            if (_attack == null) return;

            var module = _core.Module;
            switch (_attack.Kind)
            {
                case DroneAttack.Damage:
                    var dealt = module.ApplyAttackDamage(_attack.DamageAmount);
                    SyncHud();
                    _hud.ShowCallout(_attack.Label.ToUpperInvariant());
                    Debug.Log($"[GateDroneEncounter] Drone attack {_attack.Label}: {dealt} damage");
                    break;
                case DroneAttack.ExtendPattern:
                case DroneAttack.PatternSwap:
                    module.ReplacePattern(DroneAttackPlanner.ApplyToPattern(module.Pattern, _attack, _attackRng, 9));
                    Debug.Log($"[GateDroneEncounter] Drone attack {_attack.Label} ({_attack.Kind}): pattern now {string.Join("-", module.Pattern)}");
                    break;
                default:
                    Debug.Log($"[GateDroneEncounter] Drone attack {_attack.Label} ({_attack.Kind}) after step {_attack.AfterStep} for {_attack.DurationSec}s on {_attack.Target}");
                    break;
            }
        }

        private bool IsGlitched(int step)
        {
            if (_attack == null || _attack.Kind != DroneAttack.GlitchObscure || step < _attack.AfterStep) return false;
            if (_glitchStart < 0f)
            {
                _glitchStart = Time.realtimeSinceStartup;
                if (_attack.Target == "screen") _hud.ShowCallout("GLITCH");
            }

            return Time.realtimeSinceStartup - _glitchStart < _attack.DurationSec;
        }

        private IEnumerator RunHack()
        {
            _hackActive = true;
            _droneHp.Reset();
            _hud.SetDroneHp(1f);
            _hackNoise = _noise?.Tracker?.Attach(_hack);
            _hackStatic = CommMissFeedbackPlayer.Attach(_hack, NeonRecallContent.Database);
            _hud.ShowCallout("HACK THE DRONE");
            yield return new WaitForSecondsRealtime(0.8f);

            while (_running && _hack.Phase != CommBoardPhase.Won && _hack.Phase != CommBoardPhase.Lost)
            {
                switch (_hack.Phase)
                {
                    case CommBoardPhase.Watch:
                        yield return PlayHackWatch(_hack.CurrentRound.Playback);
                        if (!_running) yield break;
                        _hack.FinishWatch();
                        _hud.ShowCallout("YOUR TURN", persistent: true);
                        _acceptingInput = true;
                        _pad.SetInputEnabled(true);
                        while (_running && _hack.Phase == CommBoardPhase.YourTurn) yield return null;
                        _acceptingInput = false;
                        _pad.SetInputEnabled(false);
                        break;
                    case CommBoardPhase.ResolvingMiss:
                        SyncHud();
                        yield return new WaitForSecondsRealtime(0.6f);
                        _hack.ContinueAfterMiss();
                        break;
                    case CommBoardPhase.ResolvingRound:
                        _hud.SetDroneHp(_droneHp.Update(_hack));
                        yield return new WaitForSecondsRealtime(0.4f);
                        _hack.ContinueAfterRound();
                        break;
                    default:
                        yield return null;
                        break;
                }
            }

            _hud.SetDroneHp(_droneHp.Update(_hack));
            _hackNoise?.Dispose();
            _hackStatic?.Dispose();
            _hackNoise = _hackStatic = null;
            _hackActive = false;
            SyncHud();
        }

        private IEnumerator PlayHackWatch(IReadOnlyList<int> playback)
        {
            _acceptingInput = false;
            _pad.SetInputEnabled(false);
            _pad.ResetAllIdle();
            _hud.ShowCallout("WATCH", persistent: true);
            var step = _hack.Settings != null && _hack.Settings.playbackStepSec > 0f ? _hack.Settings.playbackStepSec : WatchStepDelay;
            for (int i = 0; i < playback.Count; i++)
            {
                if (!_running) yield break;
                _pad.FlashLit(playback[i], step * 0.8f);
                _pad.PlayButtonAudio(playback[i]);
                yield return new WaitForSecondsRealtime(step);
            }

            yield return new WaitForSecondsRealtime(0.2f);
        }

        private void HandleHackPad(int button)
        {
            if (!_running || !_acceptingInput || _hack == null) return;
            if (_host != null && _host.PauseMenu != null && _host.PauseMenu.IsPaused) return;
            var result = _hack.Press(button);
            SyncHud();
            if (result == CommPressResult.Miss || result == CommPressResult.RoundComplete)
            {
                _acceptingInput = false;
                _pad.SetInputEnabled(false);
            }
        }

        private void StopNoise()
        {
            _hackNoise?.Dispose();
            _hackStatic?.Dispose();
            _hackNoise = _hackStatic = null;
            _noise?.Dispose();
            _noise = null;
        }

        private void OnDestroy()
        {
            StopNoise();
            CuePlayer.FullscreenCueActiveChanged -= OnFullscreenCueActiveChanged;
            if (Active == this) Active = null;
        }
    }
}
