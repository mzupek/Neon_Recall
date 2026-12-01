using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using AdventureLens.Core.Content;
using AdventureLens.Core.Flow;
using AdventureLens.Core.Life;
using AdventureLens.Core.Noise;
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
        private RectTransform _uiRoot;
        private Coroutine _flow;
        private bool _running;
        private bool _acceptingInput;
        private bool _forceMissOnce;
        private bool _completed;
        private bool _abortWatch;
        private bool _chromeHiddenForCue;

        public string EncounterId => _config?.EncounterId ?? "enc-gate-drone";
        public string TypeId => "battle";
        public MemoryGameCore Core => _core;
        public bool IsWaitingForInput => _core != null && _core.IsWaitingForInput;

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
            if (!_runner.Begin(NeonRecallContent.GateDroneEncounterKey, life => new MemoryPadModule(MemoryGameCore.ToSettings(memory), life)))
            {
                Debug.Log("[GateDroneEncounter] Gate already won this session; world-start replay does not refight it.");
                _running = false;
                _completed = true;
                if (_host != null) _host.ReportAlreadyCleared();
                return;
            }

            _core = new MemoryGameCore(memory, (MemoryPadModule)_runner.Module);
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
            WristCommHud.Attach(_hud, AdventureSessionService.Current.Comm);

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

        public void DebugForceMissOnce() => _forceMissOnce = true;

        public void DebugPressExpected()
        {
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

            _locks = LockStripView.Create(padRoot, _export);
            _pad = GatePadView.Create(padRoot, _export);
            _pad.OnButtonPressed += HandlePad;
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
            _core.Won += () => _presenter.OnWin();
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
                Finish(true);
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
                _pad.FlashLit(tile, WatchStepDelay * 0.8f);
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

        private void StopNoise()
        {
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
