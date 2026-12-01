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
    /// Runs World 1 in the Adventure_World1 scene: Forge cutscenes (tap only), hover runs and their comm
    /// lock-ins, then hands the Gate to Adventure_Puzzle. Logic lives in <see cref="World1Flow"/>; this only
    /// draws it and reads legacy Input (mouse, touch, Space/Return, number keys). Attached automatically when
    /// the scene loads, like ShellBootstrap does for the battle.
    /// </summary>
    public sealed class World1Director : MonoBehaviour
    {
        private const float TapDebounceSec = 0.25f;
        private const float DefaultWatchStepSec = 0.5f;

        public static World1Director Active { get; private set; }

        /// <summary>World to play (null = the content's start world). Set by GameFlowManager.</summary>
        public static string PendingWorldId { get; set; }

        private static bool _hooked;

        private World1Flow _flow;
        private ForgeExportLoader _loader;
        private Font _font;
        private Canvas _canvas;
        private RawImage _background;
        private Text _title;
        private Text _status;
        private Text _prompt;
        private Text _banner;
        private RectTransform _lanePanel;
        private RectTransform _padPanel;
        private readonly List<Button> _laneButtons = new List<Button>();
        private readonly Dictionary<int, Image> _padImages = new Dictionary<int, Image>();
        private List<ExportShot> _shots = new List<ExportShot>();
        private int _shotIndex;
        private float _tapReadyAt;
        private bool _skipWatch;
        private bool _lockInLoopRunning;
        private IDisposable _missFeedback;
        private float _bannerUntil;

        public World1Flow Flow => _flow;
        public ShellContinueScreen ContinueScreen { get; private set; }
        public int ShotIndex => _shotIndex;
        public int ShotCount => _shots.Count;
        public bool IsAwaitingTap => _flow != null && (_flow.State == World1FlowState.Cutscene || _flow.State == World1FlowState.LockInOutro);
        public bool IsWatching { get; private set; }
        public bool IsLockInAwaitingPress => _flow?.LockIn != null && _flow.State == World1FlowState.LockIn && _flow.LockIn.Phase == CommBoardPhase.YourTurn;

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
            _flow = new World1Flow(AdventureSessionService.Current, PendingWorldId);
            _flow.StateChanged += OnStateChanged;
            Debug.Log($"[World1] {(_flow.IsReplay ? "Continue (world-start replay)" : "New game")} world={_flow.WorldId} steps: {string.Join(" > ", _flow.Steps)}");
            _flow.Start();
        }

        // ---------- public input (UI, keys, tests) ----------

        /// <summary>Tap: next cutscene shot, or dismiss the lock-in result card.</summary>
        public bool Tap()
        {
            if (_flow == null || Time.unscaledTime < _tapReadyAt) return false;
            if (_flow.State == World1FlowState.Cutscene)
            {
                _tapReadyAt = Time.unscaledTime + TapDebounceSec;
                if (_shotIndex + 1 < _shots.Count)
                {
                    _shotIndex++;
                    ShowShot();
                }
                else
                {
                    _flow.CompleteCutscene();
                }

                return true;
            }

            if (_flow.State == World1FlowState.LockInOutro)
            {
                _tapReadyAt = Time.unscaledTime + TapDebounceSec;
                var won = _flow.LockIn != null && _flow.LockIn.Phase == CommBoardPhase.Won;
                _flow.CompleteLockInOutro();
                if (won && _flow.LastPadsUnlocked.Count > 0) ShowBanner($"PAD {string.Join(", ", _flow.LastPadsUnlocked)} UNLOCKED");
                return true;
            }

            return false;
        }

        public bool PressLane(int lane)
        {
            if (_flow?.State != World1FlowState.HoverRun || _flow.HoverRun == null) return false;
            var run = _flow.HoverRun;
            var passed = run.PressLane(lane);
            if (_flow.State == World1FlowState.HoverRun) RefreshHover(passed ? null : "Wrong lane: dodge to the lit lane");
            return passed;
        }

        public CommPressResult PressPad(int pad)
        {
            if (!IsLockInAwaitingPress) return CommPressResult.Ignored;
            var result = _flow.LockIn.Press(pad);
            FlashPad(pad, 0.15f);
            RefreshLockIn();
            return result;
        }

        /// <summary>Test hook: the correct input for whatever is waiting (lane or pad).</summary>
        public bool DebugPressExpected()
        {
            if (_flow?.State == World1FlowState.HoverRun && _flow.HoverRun != null) return PressLane(_flow.HoverRun.TargetLane);
            if (IsLockInAwaitingPress)
            {
                var round = _flow.LockIn.CurrentRound;
                return PressPad(round.Expected[_flow.LockIn.InputIndex]) != CommPressResult.Ignored;
            }

            return false;
        }

        /// <summary>Test hook: a wrong pad during a lock-in.</summary>
        public bool DebugPressWrong()
        {
            if (!IsLockInAwaitingPress) return false;
            var expected = _flow.LockIn.CurrentRound.Expected[_flow.LockIn.InputIndex];
            var wrong = _flow.LockIn.Pads.FirstOrDefault(p => p != expected);
            return PressPad(wrong) == CommPressResult.Miss;
        }

        /// <summary>Test hook: end the current watch playback now.</summary>
        public void DebugFinishWatchImmediate() => _skipWatch = true;

        /// <summary>Test hook: ignore the tap debounce.</summary>
        public void DebugClearTapDebounce() => _tapReadyAt = 0f;

        // ---------- flow ----------

        private void OnStateChanged(World1FlowState state)
        {
            _lanePanel.gameObject.SetActive(state == World1FlowState.HoverRun);
            _padPanel.gameObject.SetActive(state == World1FlowState.LockIn || state == World1FlowState.LockInOutro);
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
                    BeginLockInUi();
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
                    Debug.Log("[World1] Sequence done without a battle step → Results");
                    GameFlowManager.Instance.CompleteEncounter(true);
                    break;
            }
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
            _shotIndex = 0;
            _title.text = SceneName(sceneId) ?? "";
            Debug.Log($"[World1] Step {_flow.StepIndex}: cutscene {SceneName(sceneId)} ({sceneId}) shots={_shots.Count}");
            ShowShot();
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
            SetPrompt("Tap to continue");
        }

        private void BeginHoverUi()
        {
            _background.texture = null;
            _background.color = new Color(0.04f, 0.06f, 0.12f, 1f);
            _title.text = $"Hover run {IndexOfSet() + 1}/{_flow.Chain.Hover.lockInSetIds.Count}";
            SetPrompt(null);
            for (int i = 0; i < _laneButtons.Count; i++) _laneButtons[i].gameObject.SetActive(i < _flow.HoverRun.Lanes);
            RefreshHover(null);
        }

        private void RefreshHover(string note)
        {
            var run = _flow.HoverRun;
            if (run == null) return;
            _status.text = $"Checkpoint {run.Passed + 1}/{run.Checkpoints}: lane {run.TargetLane}" + (note != null ? "\n" + note : "");
            for (int i = 0; i < _laneButtons.Count; i++)
            {
                var img = _laneButtons[i].GetComponent<Image>();
                img.color = i + 1 == run.TargetLane ? new Color(0.2f, 0.9f, 1f) : new Color(0.15f, 0.2f, 0.3f);
            }
        }

        private void BeginLockInUi()
        {
            _title.text = $"Lock-in {IndexOfSet() + 1}/{_flow.Chain.Hover.lockInSetIds.Count}";
            var pads = _flow.LockIn.Pads ?? new List<int>();
            foreach (var kv in _padImages) kv.Value.transform.parent.gameObject.SetActive(pads.Contains(kv.Key));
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
            _skipWatch = false;
            var round = module.CurrentRound;
            _status.text = $"WATCH  (round {module.RoundIndex + 1}/{module.TotalRounds})";
            var step = module.Settings != null && module.Settings.playbackStepSec > 0f ? module.Settings.playbackStepSec : DefaultWatchStepSec;
            yield return new WaitForSecondsRealtime(0.3f);
            for (int i = 0; round != null && i < round.Playback.Count && !_skipWatch; i++)
            {
                FlashPad(round.Playback[i], step * 0.8f);
                var t = 0f;
                while (t < step && !_skipWatch)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            IsWatching = false;
        }

        private void RefreshLockIn()
        {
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

        // ---------- input ----------

        private void Update()
        {
            if (_flow == null) return;
            if (_banner != null && _banner.enabled && Time.unscaledTime > _bannerUntil) _banner.enabled = false;

            if (IsAwaitingTap)
            {
                if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                    (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began))
                {
                    Tap();
                }

                return;
            }

            if (_flow.State == World1FlowState.HoverRun)
            {
                for (int lane = 1; lane <= 9; lane++)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha0 + lane) || Input.GetKeyDown(KeyCode.Keypad0 + lane)) PressLane(lane);
                }

                if (Input.GetKeyDown(KeyCode.LeftArrow)) PressLane(1);
                if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow)) PressLane(2);
                if (Input.GetKeyDown(KeyCode.RightArrow)) PressLane(3);
            }
            else if (IsLockInAwaitingPress)
            {
                for (int pad = 1; pad <= 9; pad++)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha0 + pad) || Input.GetKeyDown(KeyCode.Keypad0 + pad)) PressPad(pad);
                }
            }
        }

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

            var bg = new GameObject("Background", typeof(RectTransform));
            bg.transform.SetParent(root, false);
            BattleLayerStack.StretchFull((RectTransform)bg.transform);
            _background = bg.AddComponent<RawImage>();
            _background.color = Color.black;
            _background.raycastTarget = false;
            var fitter = bg.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 16f / 9f;

            _title = MakeText(root, "Title", new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1600, 90), 48);
            _status = MakeText(root, "Status", new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1600, 200), 54);
            _prompt = MakeText(root, "Prompt", new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1200, 70), 36);
            _banner = MakeText(root, "Banner", new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1600, 90), 56);
            _banner.color = new Color(1f, 0.85f, 0.2f);
            _banner.enabled = false;

            _lanePanel = MakePanel(root, "Lanes", new Vector2(0f, -180f), new Vector2(1200, 260));
            for (int i = 1; i <= 3; i++)
            {
                var lane = i;
                _laneButtons.Add(MakeButton(_lanePanel, "Lane" + lane, "LANE " + lane, new Vector2((lane - 2) * 400f, 0f), new Vector2(360, 220), () => PressLane(lane)).GetComponent<Button>());
            }

            _padPanel = MakePanel(root, "Pads", new Vector2(0f, -200f), new Vector2(1700, 300));
            var max = Math.Max(4, AdventureSessionService.Current.Comm?.MaxPadCount ?? 8);
            for (int p = 1; p <= max; p++)
            {
                var pad = p;
                var x = ((p - 1) % 4 - 1.5f) * 220f;
                var y = (p - 1) < 4 ? 70f : -80f;
                var go = MakeButton(_padPanel, "Pad" + pad, pad.ToString(), new Vector2(x, y), new Vector2(190, 130), () => PressPad(pad));
                var glow = new GameObject("Glow", typeof(RectTransform));
                glow.transform.SetParent(go.transform, false);
                BattleLayerStack.StretchFull((RectTransform)glow.transform);
                var img = glow.AddComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0f);
                img.raycastTarget = false;
                _padImages[pad] = img;
            }

            _lanePanel.gameObject.SetActive(false);
            _padPanel.gameObject.SetActive(false);
        }

        private void FlashPad(int pad, float seconds)
        {
            if (_padImages.TryGetValue(pad, out var img)) StartCoroutine(CoFlash(img, seconds));
        }

        private static IEnumerator CoFlash(Image img, float seconds)
        {
            img.color = new Color(0.3f, 1f, 1f, 0.85f);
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

        private Text MakeText(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            return t;
        }

        private static RectTransform MakePanel(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private GameObject MakeButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.15f, 0.2f, 0.3f);
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(onClick);
            var t = MakeText(go.transform, "Label", new Vector2(0.5f, 0.5f), Vector2.zero, size, 40);
            t.text = label;
            return go;
        }
    }
}
