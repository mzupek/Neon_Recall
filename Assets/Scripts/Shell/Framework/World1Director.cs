using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AdventureLens.Core.Puzzles.CommBoard;
using NeonRecall.Game.Modes;
using NeonRecall.IndieForge;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Runs World 1 in the Adventure_World1 scene: Forge cutscenes (tap only), the Mentor line-slot hook,
    /// 3-lane hover runs and their comm lock-ins, the Gate approach, then the Gate. Logic lives in
    /// <see cref="World1Flow"/>; this only draws it. Touch is the primary input: overlay Left/Right/Jump/Duck,
    /// pads, the continue target, and the optional approach shard. Keys are editor/development-build only.
    /// Attached automatically when the scene loads, like ShellBootstrap does for the battle.
    /// </summary>
    public sealed class World1Director : MonoBehaviour
    {
        public const string ContinueTargetName = "ContinueTapTarget";
        public const string LaneButtonPrefix = "Lane";
        public const string PadButtonPrefix = "Pad";

        private const float TapDebounceSec = 0.25f;
        private const float DefaultWatchStepSec = 0.5f;
        private static readonly Color LaneLit = new Color(0.25f, 0.95f, 1f, 1f);
        private static readonly Color LaneDim = new Color(0.12f, 0.17f, 0.27f, 1f);
        private static readonly Color PadFace = new Color(0.15f, 0.2f, 0.3f, 1f);

        public static World1Director Active { get; private set; }

        /// <summary>World to play (null = the content's start world). Set by GameFlowManager.</summary>
        public static string PendingWorldId { get; set; }

        private static bool _hooked;

        private World1Flow _flow;
        private World1RunMode _runMode = World1RunMode.FullWorld;
        private ForgeExportLoader _loader;
        private Font _font;
        private Canvas _canvas;
        private RectTransform _safe;
        private RectTransform _controls;
        private RawImage _background;
        private Text _title;
        private Text _status;
        private Text _prompt;
        private Text _banner;
        private Button _continueTarget;
        private RectTransform _lanePanel;
        private RectTransform _padPanel;
        private readonly List<Button> _laneButtons = new List<Button>();
        private readonly List<GameObject> _laneLitMarkers = new List<GameObject>();
        private readonly Dictionary<int, Button> _padButtons = new Dictionary<int, Button>();
        private readonly Dictionary<int, Image> _padImages = new Dictionary<int, Image>();
        private List<ExportShot> _shots = new List<ExportShot>();
        private int _shotIndex;
        /// <summary>PlayMode walkthroughs skip the 0.25s debounce so they can pump frames without waiting.</summary>
        public static bool SkipTapDebounceForTests;
        private float _tapReadyAt;
        private enum PendingAdvance { None, CompleteCutscene, CompleteGateApproach, CompleteLockInOutro }
        private PendingAdvance _pendingAdvance;
        private readonly ShotCalloutPlayback _callouts = new ShotCalloutPlayback();
        private ShotCalloutView _calloutView;
        private bool _lockInLoopRunning;
        private IDisposable _missFeedback;
        private float _bannerUntil;
        private HoverRunView _hoverView;
        private Button _approachShard;
        private int _mentorSlotIndex = -1;
        private Text _mentorSlotLabel;

        public World1Flow Flow => _flow;

        /// <summary>Intro (then map), one map node (then map), or the whole pre-map sequence.</summary>
        public World1RunMode RunMode => _runMode;
        public ShellContinueScreen ContinueScreen { get; private set; }
        public int ShotIndex => _shotIndex;
        public int ShotCount => _shots.Count;
        public bool IsAwaitingTap => _flow != null && (_flow.State == World1FlowState.Cutscene || _flow.State == World1FlowState.LockInOutro || _flow.State == World1FlowState.GateApproach);
        public bool InMentorLineHook => _mentorSlotIndex >= 0;
        public int MentorSlotIndex => _mentorSlotIndex;
        public bool IsWatching { get; private set; }
        public bool IsLockInAwaitingPress => _flow?.LockIn != null && _flow.State == World1FlowState.LockIn && _flow.LockIn.Phase == CommBoardPhase.YourTurn;

        // ---------- read-only views of the on-screen controls (tests, layout checks) ----------

        /// <summary>The full-screen tap target a touch lands on for cutscene shots and the LOCKED IN card.</summary>
        public Button ContinueTarget => _continueTarget;

        public IReadOnlyList<Button> LaneButtons => _laneButtons;
        public IReadOnlyDictionary<int, Button> PadButtons => _padButtons;
        public Button HoverLeftButton => _hoverView != null ? _hoverView.LeftButton : null;
        public Button HoverRightButton => _hoverView != null ? _hoverView.RightButton : null;
        public Button HoverJumpButton => _hoverView != null ? _hoverView.JumpButton : null;
        public Button HoverDuckButton => _hoverView != null ? _hoverView.DuckButton : null;
        public Button ApproachShardButton => _approachShard;
        public HoverRunView HoverView => _hoverView;
        public RectTransform SafeRoot => _safe;
        public string StatusText => _status != null ? _status.text : "";
        public string TitleText => _title != null ? _title.text : "";
        public string BannerText => _banner != null ? _banner.text : "";
        public string PromptText => _prompt != null ? _prompt.text : "";
        public bool IsBannerShowing => _banner != null && _banner.enabled;

        /// <summary>
        /// Tests only: if set when a World 1 cutscene begins, these callouts replace the first
        /// shot's list on a copy of that shot (the loaded manifest is never written). Cleared after use.
        /// </summary>
        public static List<ExportCallout> PendingTestCallouts { get; set; }

        public ShotCalloutPlayback Callouts => _callouts;
        public ShotCalloutView CalloutView => _calloutView;
        public string VisibleCalloutText => _callouts != null ? _callouts.VisibleText : "";
        public bool CalloutMarkerVisible => _callouts != null && _callouts.ShowAdvanceMarker;
        public int CalloutIndex => _callouts != null ? _callouts.Index : -1;
        public int CalloutCount => _callouts != null ? _callouts.Count : 0;

        /// <summary>1-based lane marked as lit on screen, 0 when none is lit.</summary>
        public int LitLane
        {
            get
            {
                for (int i = 0; i < _laneLitMarkers.Count; i++)
                {
                    if (_laneLitMarkers[i] != null && _laneLitMarkers[i].activeSelf && _laneButtons[i].gameObject.activeSelf) return i + 1;
                }

                return 0;
            }
        }

        /// <summary>True when the 1-based lane is the highlighted (lit) one.</summary>
        public bool IsLaneLit(int lane) => lane >= 1 && lane <= _laneLitMarkers.Count && _laneLitMarkers[lane - 1].activeSelf && _laneButtons[lane - 1].gameObject.activeSelf;

        /// <summary>The pad the lock-in expects next (1-based), 0 when it is not waiting for a press. Read-only.</summary>
        public int ExpectedPad
        {
            get
            {
                if (!IsLockInAwaitingPress) return 0;
                var round = _flow.LockIn.CurrentRound;
                var i = _flow.LockIn.InputIndex;
                return round != null && i < round.Expected.Count ? round.Expected[i] : 0;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            if (!_hooked)
            {
                _hooked = true;
                SceneManager.sceneLoaded += (scene, _) => TryAttach(scene);
            }

            TryAttach(SceneManager.GetActiveScene());
        }

        private static void TryAttach(Scene scene)
        {
            if (scene.name != ShellScenes.World1 || Active != null) return;
            var go = new GameObject("World1Director");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<World1Director>();
        }

        private void Awake()
        {
            Active = this;
        }

        private void OnDestroy()
        {
            _missFeedback?.Dispose();
            if (Active == this) Active = null;
        }

        private void Start()
        {
            if (Time.timeScale <= 0f) Time.timeScale = 1f;
            InputContextService.SetContext(InputContext.World);
            ShellMusicService.Ensure().SilenceForeignAudio();
            try
            {
                _loader = ForgeExportLoader.LoadOrThrow();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[World1] Forge export not readable, cutscenes show their names only: {e.Message}");
            }

            BuildUi();
            _runMode = WorldMapService.PendingRunMode;
            WorldMapService.PendingRunMode = World1RunMode.FullWorld;
            IReadOnlyList<World1Step> steps = null;
            if (_runMode == World1RunMode.Intro)
            {
                steps = WorldMapService.Current.IntroSteps();
            }
            else if (_runMode == World1RunMode.Node)
            {
                var node = WorldMapService.ActiveNode;
                if (node != null) steps = node.Steps;
                else _runMode = World1RunMode.FullWorld;
            }

            _flow = new World1Flow(AdventureSessionService.Current, PendingWorldId, null, steps);
            _flow.StateChanged += OnStateChanged;
            Debug.Log($"[World1] {_runMode}{(_runMode == World1RunMode.Node ? " " + WorldMapService.ActiveNodeId : "")} {(_flow.IsReplay ? "(continue)" : "")} world={_flow.WorldId} steps: {string.Join(" > ", _flow.Steps)}");
            _flow.Start();
        }

        // ---------- input: what the on-screen controls call ----------

        /// <summary>Tap: next cutscene shot, or dismiss the lock-in result card.</summary>
        public bool Tap()
        {
            if (_flow == null || (!SkipTapDebounceForTests && Time.unscaledTime < _tapReadyAt)) return false;
            if (_flow.State == World1FlowState.Cutscene)
            {
                _tapReadyAt = Time.unscaledTime + TapDebounceSec;
                var result = _callouts.Tap();
                RefreshCalloutUi();
                if (result == ShotCalloutPlayback.TapResult.CompletedLine
                    || result == ShotCalloutPlayback.TapResult.NextCallout
                    || result == ShotCalloutPlayback.TapResult.Ignored)
                {
                    return true;
                }

                if (_shotIndex + 1 < _shots.Count)
                {
                    _shotIndex++;
                    ShowShot();
                }
                else if (TryAdvanceMentorSlot())
                {
                    return true;
                }
                else
                {
                    _callouts.Clear();
                    _calloutView?.Hide();
                    EndMentorSlots();
                    // Defer the step change so it does not run inside a UI pointer-click
                    // (PlayMode test coroutines can fail to resume after a mid-event Advance).
                    _pendingAdvance = PendingAdvance.CompleteCutscene;
                }

                return true;
            }

            if (_flow.State == World1FlowState.GateApproach)
            {
                _tapReadyAt = Time.unscaledTime + TapDebounceSec;
                _pendingAdvance = PendingAdvance.CompleteGateApproach;
                return true;
            }

            if (_flow.State == World1FlowState.LockInOutro)
            {
                _tapReadyAt = Time.unscaledTime + TapDebounceSec;
                _pendingAdvance = PendingAdvance.CompleteLockInOutro;
                return true;
            }

            return false;
        }

        public bool PressLane(int lane)
        {
            if (_flow?.State != World1FlowState.HoverRun || _flow.HoverRun == null) return false;
            var passed = _flow.HoverRun.PressLane(lane);
            if (_flow.State == World1FlowState.HoverRun) RefreshHover(null);
            RefreshInteractable();
            return passed;
        }

        public bool PressHover(HoverSteer action)
        {
            if (_flow?.State != World1FlowState.HoverRun || _flow.HoverRun == null) return false;
            var run = _flow.HoverRun;
            bool ok;
            switch (action)
            {
                case HoverSteer.Left: ok = run.SteerLeft(); break;
                case HoverSteer.Right: ok = run.SteerRight(); break;
                case HoverSteer.Jump: ok = run.Jump(); break;
                case HoverSteer.Duck: ok = run.Duck(); break;
                default: ok = false; break;
            }

            if (_flow.State == World1FlowState.HoverRun) RefreshHover(null);
            RefreshInteractable();
            return ok;
        }

        public void CollectApproachShard()
        {
            if (_flow == null || _flow.State != World1FlowState.GateApproach) return;
            _flow.CollectApproachShard();
            if (_approachShard != null) _approachShard.gameObject.SetActive(false);
            SetPrompt("Tap to continue");
        }

        public CommPressResult PressPad(int pad)
        {
            if (!IsLockInAwaitingPress) return CommPressResult.Ignored;
            var result = _flow.LockIn.Press(pad);
            FlashPad(pad, 0.15f);
            RefreshLockIn();
            return result;
        }

        // ---------- flow ----------

        private void OnStateChanged(World1FlowState state)
        {
            _lanePanel.gameObject.SetActive(false);
            _hoverView?.SetOverlayActive(state == World1FlowState.HoverRun);
            if (_approachShard != null) _approachShard.gameObject.SetActive(state == World1FlowState.GateApproach);
            if (_mentorSlotLabel != null) _mentorSlotLabel.gameObject.SetActive(false);
            _padPanel.gameObject.SetActive(state == World1FlowState.LockIn || state == World1FlowState.LockInOutro);
            _continueTarget.gameObject.SetActive(state == World1FlowState.Cutscene || state == World1FlowState.LockInOutro || state == World1FlowState.GateApproach);
            if (state != World1FlowState.Cutscene)
            {
                _callouts.Clear();
                _calloutView?.Hide();
            }

            _tapReadyAt = Time.unscaledTime + TapDebounceSec;
            switch (state)
            {
                case World1FlowState.Cutscene:
                    BeginCutscene(_flow.CurrentStep.SceneId);
                    break;
                case World1FlowState.HoverRun:
                    BeginHoverUi();
                    break;
                case World1FlowState.LockIn:
                    _hoverView?.SetOverlayActive(false);
                    BeginLockInUi();
                    break;
                case World1FlowState.GateApproach:
                    BeginGateApproachUi();
                    break;
                case World1FlowState.LockInOutro:
                    _missFeedback?.Dispose();
                    _missFeedback = null;
                    var won = _flow.LockIn != null && _flow.LockIn.Phase == CommBoardPhase.Won;
                    _status.text = won ? "LOCKED IN" : "LOCK-IN FAILED";
                    SetPrompt("Tap to continue");
                    break;
                case World1FlowState.BattleRequested:
                    SetPrompt(null);
                    _status.text = "";
                    Debug.Log($"[World1] Step {_flow.StepIndex}: battle {_flow.CurrentStep.Label} → {ShellScenes.Battle}");
                    StartCoroutine(GoBattleWhenRouterIdle());
                    break;
                case World1FlowState.Lost:
                    SetPrompt(null);
                    AdventureSessionService.RecordLoss(_flow.LostEncounterKey);
                    Debug.Log($"[World1] Lost {_flow.LostEncounterKey}: continue screen");
                    if (ContinueScreen == null) ContinueScreen = ShellContinueScreen.Create();
                    ContinueScreen.Show();
                    break;
                case World1FlowState.Done:
                    SetPrompt(null);
                    if (_runMode == World1RunMode.Intro)
                    {
                        Debug.Log("[World1] Intro done → world map");
                        StartCoroutine(WhenRouterIdle(WorldMapService.OnIntroFinished));
                    }
                    else if (_runMode == World1RunMode.Node)
                    {
                        Debug.Log($"[World1] Node {WorldMapService.ActiveNodeId} done → world map");
                        StartCoroutine(WhenRouterIdle(WorldMapService.OnNodeFinished));
                    }
                    else
                    {
                        Debug.Log("[World1] Sequence done without a battle step → Results");
                        GameFlowManager.Instance.CompleteEncounter(true);
                    }

                    break;
            }

            RefreshInteractable();
        }

        /// <summary>Runs a route once the fade into this scene has finished (a node can end on its first frame).</summary>
        private static IEnumerator WhenRouterIdle(Action route)
        {
            var router = GameStateService.Instance;
            while (router != null && router.IsLoading) yield return null;
            route?.Invoke();
        }

        /// <summary>The router drops a fade route while the previous one (the fade into this scene) is still running.</summary>
        private static IEnumerator GoBattleWhenRouterIdle()
        {
            var router = GameStateService.Instance;
            while (router != null && router.IsLoading) yield return null;
            router.GoBattle(fade: true);
        }

        private void BeginCutscene(string sceneId)
        {
            _shots = FindShots(sceneId);
            ApplyPendingTestCallouts();
            _shotIndex = 0;
            _title.text = SceneName(sceneId) ?? "";
            Debug.Log($"[World1] Step {_flow.StepIndex}: cutscene {SceneName(sceneId)} ({sceneId}) shots={_shots.Count}");
            ShowShot();
        }

        private void ApplyPendingTestCallouts()
        {
            var pending = PendingTestCallouts;
            PendingTestCallouts = null;
            if (pending == null || _shots.Count == 0) return;
            _shots[0] = CopyShotWithCallouts(_shots[0], new List<ExportCallout>(pending));
        }

        /// <summary>Shallow copy so test injection cannot mutate the loaded manifest.</summary>
        private static ExportShot CopyShotWithCallouts(ExportShot src, List<ExportCallout> callouts)
        {
            if (src == null) src = new ExportShot();
            return new ExportShot
            {
                id = src.id,
                name = src.name,
                durationSec = src.durationSec,
                notes = src.notes,
                aspectRatio = src.aspectRatio,
                backgroundImage = src.backgroundImage,
                backgroundFile = src.backgroundFile,
                backgroundVisualAssetId = src.backgroundVisualAssetId,
                backgroundClipId = src.backgroundClipId,
                layers = src.layers,
                audioTrack = src.audioTrack,
                audioBlocks = src.audioBlocks,
                cameraTrack = src.cameraTrack,
                effectsTrack = src.effectsTrack,
                backgroundKeys = src.backgroundKeys,
                callouts = callouts ?? new List<ExportCallout>()
            };
        }

        private void ShowShot()
        {
            _status.text = "";
            Texture2D tex = null;
            if (_shotIndex < _shots.Count && _loader != null && !string.IsNullOrEmpty(_shots[_shotIndex].backgroundFile))
            {
                try
                {
                    tex = _loader.LoadRelativeTexture(_shots[_shotIndex].backgroundFile);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[World1] Shot art missing: {e.Message}");
                }
            }

            _background.texture = tex;
            _background.color = tex != null ? Color.white : new Color(0.05f, 0.05f, 0.1f, 1f);
            if (tex == null) _status.text = _title.text;
            BeginShotCallouts();
        }

        private void BeginShotCallouts()
        {
            var src = _shotIndex < _shots.Count ? _shots[_shotIndex] : null;
            var mapped = ForgeExportLoader.MapCallouts(src != null ? src.callouts : null);
            _callouts.Begin(mapped);
            RefreshCalloutUi();
        }

        private void RefreshCalloutUi()
        {
            if (_calloutView == null) return;
            if (_callouts.CurrentPhase == ShotCalloutPlayback.Phase.Idle
                || _callouts.CurrentPhase == ShotCalloutPlayback.Phase.Done
                || _callouts.Current == null)
            {
                _calloutView.Hide();
                if (_flow != null && _flow.State == World1FlowState.Cutscene) SetPrompt("Tap to continue");
                return;
            }

            SetPrompt("");
            var shot = _shotIndex < _shots.Count ? _shots[_shotIndex] : null;
            _calloutView.Show(
                _callouts.Current,
                _callouts.VisibleText,
                _callouts.ShowAdvanceMarker,
                shot != null ? shot.layers : null,
                SpeakerName(_callouts.Current.speakerCharacterId));
        }

        private string SpeakerName(string characterId)
        {
            if (string.IsNullOrEmpty(characterId) || _loader?.Manifest?.characters == null) return null;
            foreach (var c in _loader.Manifest.characters)
            {
                if (c != null && c.id == characterId && !string.IsNullOrEmpty(c.name)) return c.name;
            }

            return null;
        }

        private void BeginHoverUi()
        {
            _background.texture = null;
            _background.color = new Color(0.04f, 0.06f, 0.12f, 1f);
            _title.text = $"Hover run {IndexOfSet() + 1}/{_flow.Chain.Hover.lockInSetIds.Count}";
            SetPrompt(null);
            _hoverView?.Bind(_flow.HoverRun);
            _hoverView?.SetOverlayActive(true);
            RefreshHover(null);
            Debug.Log($"[World1] Hover run {IndexOfSet() + 1} speed={_flow.HoverRun.Speed} endZ={_flow.HoverRun.EndZ} testTrack={World1HoverConfig.UseTestTrack}");
        }

        private void RefreshHover(string note)
        {
            var run = _flow.HoverRun;
            if (run == null) return;
            var next = run.Passed < run.Checkpoints ? World1HoverConfig.Symbol(run.Required[run.Passed]).Label : "-";
            _status.text = $"Shards {run.Passed}/{run.Checkpoints}   next {next}" + (note != null ? "\n" + note : "");
        }

        private void BeginLockInUi()
        {
            _title.text = $"Lock-in {IndexOfSet() + 1}/{_flow.Chain.Hover.lockInSetIds.Count}";
            var pads = _flow.LockIn.Pads ?? new List<int>();
            foreach (var kv in _padButtons)
            {
                var on = pads.Contains(kv.Key);
                kv.Value.gameObject.SetActive(on);
                if (!on) continue;
                var sym = World1HoverConfig.Symbol(((kv.Key - 1) % World1HoverConfig.StartingSymbolCount) + 1);
                var label = kv.Value.GetComponentInChildren<Text>();
                if (label != null) label.text = sym.Label;
                var face = kv.Value.GetComponent<Image>();
                if (face != null) face.color = Color.Lerp(PadFace, sym.Color, 0.55f);
            }
            try
            {
                _missFeedback = CommMissFeedbackPlayer.Attach(_flow.LockIn, AdventureSessionService.Current.Content);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[World1] Miss feedback not attached: {e.Message}");
            }

            if (!_lockInLoopRunning) StartCoroutine(RunLockIn());
        }

        private IEnumerator RunLockIn()
        {
            _lockInLoopRunning = true;
            var module = _flow.LockIn;
            while (module != null && ReferenceEquals(module, _flow.LockIn) && module.Phase != CommBoardPhase.Won && module.Phase != CommBoardPhase.Lost)
            {
                switch (module.Phase)
                {
                    case CommBoardPhase.Watch:
                        yield return PlayWatch(module);
                        if (module.Phase == CommBoardPhase.Watch) module.FinishWatch();
                        RefreshLockIn();
                        break;
                    case CommBoardPhase.ResolvingMiss:
                        _status.text = "MISS";
                        yield return new WaitForSecondsRealtime(0.5f);
                        if (module.Phase == CommBoardPhase.ResolvingMiss) module.ContinueAfterMiss();
                        break;
                    case CommBoardPhase.ResolvingRound:
                        _status.text = "ROUND CLEAR";
                        yield return new WaitForSecondsRealtime(0.3f);
                        if (module.Phase == CommBoardPhase.ResolvingRound) module.ContinueAfterRound();
                        break;
                    default:
                        yield return null;
                        break;
                }
            }

            _lockInLoopRunning = false;
            // The next set's lock-in may already have begun (chain advanced while this loop was finishing).
            if (_flow.State == World1FlowState.LockIn && _flow.LockIn != null && !ReferenceEquals(module, _flow.LockIn))
            {
                StartCoroutine(RunLockIn());
            }
        }

        private IEnumerator PlayWatch(CommBoardModule module)
        {
            IsWatching = true;
            var round = module.CurrentRound;
            _status.text = $"WATCH  (round {module.RoundIndex + 1}/{module.TotalRounds})";
            var step = module.Settings != null && module.Settings.playbackStepSec > 0f ? module.Settings.playbackStepSec : DefaultWatchStepSec;
            yield return new WaitForSecondsRealtime(0.3f);
            for (int i = 0; round != null && i < round.Playback.Count; i++)
            {
                FlashPad(round.Playback[i], step * 0.8f);
                var t = 0f;
                while (t < step)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            IsWatching = false;
        }

        private void RefreshLockIn()
        {
            RefreshInteractable();
            var m = _flow.LockIn;
            if (m == null || _flow.State != World1FlowState.LockIn) return;
            var life = m.Life;
            var hp = life != null ? $"   HP {life.Points}/{life.MaxPoints}" : "";
            if (m.Phase == CommBoardPhase.YourTurn) _status.text = $"YOUR TURN  {m.InputIndex}/{m.CurrentRound.Expected.Count}{hp}";
        }

        private int IndexOfSet()
        {
            var all = _flow.Chain?.Hover?.lockInSetIds;
            return all == null || _flow.Chain.CurrentSetId == null ? 0 : Math.Max(0, all.IndexOf(_flow.Chain.CurrentSetId));
        }

        private List<ExportShot> FindShots(string sceneId)
        {
            var manifest = _loader?.Manifest;
            var scene = manifest?.scenes?.FirstOrDefault(s => s.id == sceneId);
            var board = scene != null ? manifest.storyboards?.FirstOrDefault(b => b.id == scene.storyboardId) : null;
            return board?.shots != null ? new List<ExportShot>(board.shots) : new List<ExportShot>();
        }

        private string SceneName(string sceneId)
        {
            return _loader?.Manifest?.scenes?.FirstOrDefault(s => s.id == sceneId)?.name ?? sceneId;
        }

        // ---------- per-frame ----------

        private void FlushPendingAdvance()
        {
            var pending = _pendingAdvance;
            _pendingAdvance = PendingAdvance.None;
            if (pending == PendingAdvance.None || _flow == null) return;
            if (pending == PendingAdvance.CompleteCutscene)
            {
                _flow.CompleteCutscene();
                return;
            }
            if (pending == PendingAdvance.CompleteGateApproach)
            {
                _flow.CompleteGateApproach();
                return;
            }
            if (pending == PendingAdvance.CompleteLockInOutro)
            {
                var won = _flow.LockIn != null && _flow.LockIn.Phase == CommBoardPhase.Won;
                _flow.CompleteLockInOutro();
                if (won && _flow.LastPadsUnlocked.Count > 0) ShowBanner($"PAD {string.Join(", ", _flow.LastPadsUnlocked)} UNLOCKED");
            }
        }

        private void Update()
        {
            FlushPendingAdvance();
            if (_flow != null && _flow.State == World1FlowState.HoverRun && _flow.HoverRun != null && _flow.HoverRun.IsRunning)
            {
                // A hitch (or the first frame after starting the run) can deliver a
                // multi-second unscaledDeltaTime. Simulating that in one go jumps
                // past every shard window and fails the run before a tap can land.
                var dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
                _flow.HoverRun.Tick(dt);
                _hoverView?.Tick(dt);
                if (_flow.State == World1FlowState.HoverRun) RefreshHover(null);
            }

            if (_flow == null) return;
            if (_banner != null && _banner.enabled && Time.unscaledTime > _bannerUntil) _banner.enabled = false;
            if (_flow.State == World1FlowState.Cutscene && _callouts.CurrentPhase == ShotCalloutPlayback.Phase.Typing)
            {
                _callouts.Tick(Time.unscaledDeltaTime);
                RefreshCalloutUi();
            }

            RefreshInteractable();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            ReadDebugKeys();
#endif
        }

        /// <summary>Pads and lanes only take a press when the game is waiting for one (disabled look otherwise).</summary>
        private void RefreshInteractable()
        {
            if (_flow == null) return;
            var padsLive = IsLockInAwaitingPress;
            foreach (var kv in _padButtons)
            {
                if (kv.Value.interactable != padsLive) kv.Value.interactable = padsLive;
            }

            var lanesLive = _flow.State == World1FlowState.HoverRun && _flow.HoverRun != null && _flow.HoverRun.IsRunning;
            for (int i = 0; i < _laneButtons.Count; i++)
            {
                if (_laneButtons[i].interactable != lanesLive) _laneButtons[i].interactable = lanesLive;
            }

            var overlay = new[] { HoverLeftButton, HoverRightButton, HoverJumpButton, HoverDuckButton };
            for (int i = 0; i < overlay.Length; i++)
            {
                if (overlay[i] != null && overlay[i].interactable != lanesLive) overlay[i].interactable = lanesLive;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Editor and development-build shortcuts only. Touch (the on-screen controls) is the real input.</summary>
        private void ReadDebugKeys()
        {
            if (IsAwaitingTap)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) Tap();
                return;
            }

            if (_flow.State == World1FlowState.HoverRun)
            {
                if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) PressHover(HoverSteer.Left);
                if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) PressHover(HoverSteer.Right);
                if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.Space)) PressHover(HoverSteer.Jump);
                if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) PressHover(HoverSteer.Duck);
            }
            else if (IsLockInAwaitingPress)
            {
                for (int pad = 1; pad <= 9; pad++)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha0 + pad) || Input.GetKeyDown(KeyCode.Keypad0 + pad)) PressPad(pad);
                }
            }
        }
#endif

        // ---------- UI ----------

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            _canvas = BattleLayerStack.EnsureOverlayCanvas("World1Canvas", BattleLayerStack.Background);
            var root = _canvas.transform;

            // Full-bleed art behind everything; all text and controls sit in the safe area.
            var bg = new GameObject("Background", typeof(RectTransform));
            bg.transform.SetParent(root, false);
            BattleLayerStack.StretchFull((RectTransform)bg.transform);
            _background = bg.AddComponent<RawImage>();
            _background.color = Color.black;
            _background.raycastTarget = false;
            var fitter = bg.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 16f / 9f;

            _safe = PhoneLayout.CreateSafeAreaRoot(root, "SafeArea");

            _title = MakeText(_safe, "Title", PhoneLayout.World1.Title, 56);
            _banner = MakeText(_safe, "Banner", PhoneLayout.World1.Banner, 52);
            _banner.color = new Color(1f, 0.85f, 0.2f);
            _banner.enabled = false;
            _status = MakeText(_safe, "Status", PhoneLayout.World1.Status, 56);
            _prompt = MakeText(_safe, "Prompt", PhoneLayout.World1.Prompt, 40);
            _calloutView = ShotCalloutView.Create(_safe, _font);

            var controlsGo = new GameObject("Controls", typeof(RectTransform));
            controlsGo.transform.SetParent(_safe, false);
            _controls = (RectTransform)controlsGo.transform;
            SetNormRect(_controls, PhoneLayout.World1.Controls);

            // Lanes: three tall thirds, 1-based labels, the lit one highlighted.
            _lanePanel = MakeStretchPanel(_controls, "Lanes");
            for (int i = 1; i <= 3; i++)
            {
                var lane = i;
                var go = MakeButton(_lanePanel, LaneButtonPrefix + lane, "Lane " + lane, 56, () => PressLane(lane));
                var marker = new GameObject("LitMarker", typeof(RectTransform));
                marker.transform.SetParent(go.transform, false);
                BattleLayerStack.StretchFull((RectTransform)marker.transform);
                var outline = marker.AddComponent<Image>();
                outline.color = new Color(1f, 1f, 1f, 0.28f);
                outline.raycastTarget = false;
                marker.SetActive(false);
                _laneLitMarkers.Add(marker);
                _laneButtons.Add(go.GetComponent<Button>());
            }

            LayoutLanes(3);

            // Pads: a 4-column grid, all unlocked pads big enough for a thumb.
            _padPanel = MakeStretchPanel(_controls, "Pads");
            var max = Math.Max(4, AdventureSessionService.Current.Comm?.MaxPadCount ?? 8);
            for (int p = 1; p <= max; p++)
            {
                var pad = p;
                var go = MakeButton(_padPanel, PadButtonPrefix + pad, pad.ToString(), 72, () => PressPad(pad));
                SetNormRect((RectTransform)go.transform, PhoneLayout.World1.Pad(pad, max));
                var glow = new GameObject("Glow", typeof(RectTransform));
                glow.transform.SetParent(go.transform, false);
                BattleLayerStack.StretchFull((RectTransform)glow.transform);
                var img = glow.AddComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0f);
                img.raycastTarget = false;
                glow.transform.SetAsFirstSibling();
                _padImages[pad] = img;
                _padButtons[pad] = go.GetComponent<Button>();
            }

            _lanePanel.gameObject.SetActive(false);
            _padPanel.gameObject.SetActive(false);

            _hoverView = HoverRunView.Create(_safe, _font, action => PressHover(action));

            var shardGo = MakeButton(_safe, World1HoverConfig.ApproachShardName, "SHARD", 48, CollectApproachShard);
            SetNormRect((RectTransform)shardGo.transform, PhoneLayout.World1.ApproachShard);
            shardGo.GetComponent<Image>().color = new Color(0.2f, 0.95f, 1f, 0.85f);
            _approachShard = shardGo.GetComponent<Button>();
            shardGo.SetActive(false);

            _mentorSlotLabel = MakeText(_safe, "MentorLineHook", PhoneLayout.World1.Status, 40);
            _mentorSlotLabel.color = new Color(0.7f, 0.85f, 1f, 0.9f);
            _mentorSlotLabel.gameObject.SetActive(false);

            // Last, so it sits on top: a transparent full-screen button for "Tap to continue".
            var tapGo = new GameObject(ContinueTargetName, typeof(RectTransform));
            tapGo.transform.SetParent(root, false);
            BattleLayerStack.StretchFull((RectTransform)tapGo.transform);
            var tapImg = tapGo.AddComponent<Image>();
            tapImg.color = new Color(0f, 0f, 0f, 0f);
            tapImg.raycastTarget = true;
            _continueTarget = tapGo.AddComponent<Button>();
            _continueTarget.targetGraphic = tapImg;
            _continueTarget.transition = Selectable.Transition.None;
            _continueTarget.navigation = new Navigation { mode = Navigation.Mode.None };
            _continueTarget.onClick.AddListener(() => Tap());
            tapGo.SetActive(false);
        }

        private void LayoutLanes(int count)
        {
            for (int i = 0; i < _laneButtons.Count; i++)
            {
                var active = i < count;
                _laneButtons[i].gameObject.SetActive(active);
                if (active) SetNormRect((RectTransform)_laneButtons[i].transform, PhoneLayout.World1.Lane(i, count));
            }
        }

        private static void SetNormRect(RectTransform rt, PhoneLayout.NormRect r)
        {
            rt.anchorMin = new Vector2(r.X, r.Y);
            rt.anchorMax = new Vector2(r.X + r.W, r.Y + r.H);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
        }

        private void FlashPad(int pad, float seconds)
        {
            if (_padImages.TryGetValue(pad, out var img)) StartCoroutine(CoFlash(img, seconds));
        }

        private static IEnumerator CoFlash(Image img, float seconds)
        {
            img.color = new Color(0.3f, 1f, 1f, 0.9f);
            yield return new WaitForSecondsRealtime(seconds);
            if (img != null) img.color = new Color(1f, 1f, 1f, 0f);
        }

        private void ShowBanner(string text)
        {
            _banner.text = text;
            _banner.enabled = true;
            _bannerUntil = Time.unscaledTime + 2.5f;
            Debug.Log($"[World1] {text}");
        }

        private void SetPrompt(string text)
        {
            _prompt.text = text ?? "";
        }

        private bool IsMentorStep => _flow != null && _flow.CurrentStep != null && _flow.CurrentStep.IsMentor;

        /// <summary>
        /// Empty hooks after the mentor storyboard for Matt's future mini-game lines.
        /// No dialogue is written here. Until those lines exist, this is false so the
        /// 1-shot, 0-callout mentor storyboard advances on a single tap.
        /// </summary>
        private static bool MentorSlotsHaveContent => false;

        private bool TryAdvanceMentorSlot()
        {
            if (!IsMentorStep) return false;
            if (!MentorSlotsHaveContent) return false;
            if (_mentorSlotIndex < 0)
            {
                _mentorSlotIndex = 0;
                ShowMentorSlot();
                return true;
            }

            _mentorSlotIndex++;
            if (_mentorSlotIndex < World1HoverConfig.MentorLineSlotCount)
            {
                ShowMentorSlot();
                return true;
            }

            EndMentorSlots();
            return false;
        }

        private void ShowMentorSlot()
        {
            _callouts.Clear();
            _calloutView?.Hide();
            if (_mentorSlotLabel != null)
            {
                _mentorSlotLabel.gameObject.name = World1HoverConfig.MentorSlotPrefix + _mentorSlotIndex;
                _mentorSlotLabel.gameObject.SetActive(true);
                // Marker only — no story text.
                _mentorSlotLabel.text = "";
            }

            _title.text = World1HoverConfig.MentorSlotPrefix + " " + (_mentorSlotIndex + 1) + "/" + World1HoverConfig.MentorLineSlotCount;
            SetPrompt("Tap to continue");
        }

        private void EndMentorSlots()
        {
            _mentorSlotIndex = -1;
            if (_mentorSlotLabel != null) _mentorSlotLabel.gameObject.SetActive(false);
        }

        private void BeginGateApproachUi()
        {
            _background.texture = null;
            _background.color = new Color(0.05f, 0.07f, 0.1f, 1f);
            _title.text = "Gate approach";
            _status.text = "";
            SetPrompt("Tap to continue");
            if (_approachShard != null)
            {
                // Sit above the full-screen continue target so the optional shard is tappable.
                _approachShard.transform.SetParent(_canvas.transform, true);
                _approachShard.transform.SetAsLastSibling();
                _approachShard.gameObject.SetActive(true);
            }
        }

        private Text MakeText(Transform parent, string name, PhoneLayout.NormRect rect, int fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            SetNormRect((RectTransform)go.transform, rect);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 24;
            t.resizeTextMaxSize = fontSize;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            return t;
        }

        private static RectTransform MakeStretchPanel(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            BattleLayerStack.StretchFull(rt);
            return rt;
        }

        private GameObject MakeButton(Transform parent, string name, string label, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = PadFace;
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(onClick);
            var t = MakeText(go.transform, "Label", new PhoneLayout.NormRect(0f, 0f, 1f, 1f), fontSize);
            t.text = label;
            return go;
        }
    }
}
