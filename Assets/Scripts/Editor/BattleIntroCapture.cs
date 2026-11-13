using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;
using NeonRecall.Game.Modes;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Captures Gate Drone VS intro card (mid-anim + hold 16:9 / tall) and runs a
    /// full win + full loss playthrough while collecting console errors/warnings.
    /// Menu-armed only; disarms on finish / EditMode.
    /// </summary>
    public static class BattleIntroCapture
    {
        private const string ArmedKey = "NeonRecall.BattleIntro.Armed";
        private const string PhaseKey = "NeonRecall.BattleIntro.Phase";
        private const string ShotsOnlyKey = "NeonRecall.BattleIntro.ShotsOnly";
        private const string OutDir = "Artifacts/BattleIntro";
        private const string StatusPath = OutDir + "/capture_status.txt";
        private const string ConsolePath = OutDir + "/console_playthrough.txt";

        private static readonly List<string> _errors = new List<string>();
        private static readonly List<string> _warnings = new List<string>();
        private static double _phaseStart;
        private static bool _subscribed;
        private static bool _midCaptured;
        private static bool _holdCaptured;

        [InitializeOnLoadMethod]
        private static void Boot()
        {
            if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool(ArmedKey, false);
                SessionState.SetInt(PhaseKey, 0);
            }
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
        }

        [MenuItem("Neon Recall/Shell/Capture Battle Intro VS Card")]
        public static void Run()
        {
            SessionState.SetBool(ShotsOnlyKey, false);
            ArmAndEnter();
        }

        /// <summary>Capture mid + hold shots only (no win/loss console pass).</summary>
        public static void RunShotsOnly()
        {
            SessionState.SetBool(ShotsOnlyKey, true);
            ArmAndEnter();
        }

        private static void ArmAndEnter()
        {
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(StatusPath, "ARMED\n");
            if (!SessionState.GetBool(ShotsOnlyKey, false))
                File.WriteAllText(ConsolePath, "ARMED\n");
            SessionState.SetBool(ArmedKey, true);
            SessionState.SetInt(PhaseKey, 0);
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += EnterPlay;
                return;
            }
            EnterPlay();
        }

        private static void EnterPlay()
        {
            SessionState.SetBool(ArmedKey, true);
            EditorSceneManager.OpenScene("Assets/Scenes/Adventure_Puzzle.unity");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlay(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(ArmedKey, false);
                EditorApplication.update -= Tick;
                Unsubscribe();
                return;
            }
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(ArmedKey, false)) return;

            _errors.Clear();
            _warnings.Clear();
            _midCaptured = false;
            _holdCaptured = false;
            Subscribe();
            SessionState.SetInt(PhaseKey, 0);
            _phaseStart = EditorApplication.timeSinceStartup;
            // Pause + Step so cue coroutines advance one frame per editor tick.
            EditorApplication.isPaused = true;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Log("EnteredPlayMode");
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ArmedKey, false) || !EditorApplication.isPlaying)
            {
                EditorApplication.update -= Tick;
                return;
            }

            try
            {
                EditorApplication.Step();
            }
            catch (System.Exception ex)
            {
                Log("WARN Step failed: " + ex.Message);
            }

            int phase = SessionState.GetInt(PhaseKey, 0);
            float elapsed = (float)(EditorApplication.timeSinceStartup - _phaseStart);
            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            var enc = GateDroneEncounter.Active;
            string scene = SceneManager.GetActiveScene().name;

            // 0: Drive Establish → VS (do not advance until VS is active — tap needs debounce Steps).
            if (phase == 0)
            {
                if (presenter == null)
                {
                    if (elapsed > 20f) Fail("missing presenter");
                    return;
                }

                if (presenter.ActiveCueId == PresentationShotCues.VsIntro)
                {
                    Log("entered VS phase=" + presenter.ActiveCuePhase);
                    Advance(1);
                    return;
                }

                if (presenter.ActiveCuePhase == CuePhase.Playing && elapsed > 2f)
                    presenter.DebugTapContinue();
                else if (presenter.ActiveCuePhase == CuePhase.Holding)
                    presenter.DebugTapContinue();

                if (elapsed > 90f)
                {
                    Fail("timeout establish→vs active=" + presenter.ActiveCueId + " phase=" + presenter.ActiveCuePhase);
                    return;
                }
                return;
            }

            // 1: VS playing — mid frame, then hold shots
            if (phase == 1)
            {
                if (presenter == null)
                {
                    if (elapsed > 20f) Fail("missing presenter");
                    return;
                }

                if (!_midCaptured &&
                    presenter.ActiveCueId == PresentationShotCues.VsIntro &&
                    elapsed > 0.15f)
                {
                    // Stop cue playback coroutines so Step cannot overwrite the posed frame.
                    presenter.Player?.StopTimelinesKeepFrame();
                    presenter.Player?.DebugSetVersusCardProgress(0.35f);
                    Canvas.ForceUpdateCanvases();
                    CaptureScreenSync("vs_mid_anim.png");
                    _midCaptured = true;
                    Log("mid-anim cue=" + presenter.ActiveCueId + " phase=" + presenter.ActiveCuePhase);
                    return;
                }

                if (presenter.ActiveCueId == PresentationShotCues.VsIntro &&
                    presenter.ActiveCuePhase == CuePhase.Playing)
                {
                    presenter.DebugTapContinue();
                }

                if (presenter.ActiveCueId == PresentationShotCues.VsIntro &&
                    presenter.ActiveCuePhase == CuePhase.Holding)
                {
                    if (!_holdCaptured)
                    {
                        presenter.Player?.StopTimelinesKeepFrame();
                        presenter.Player?.SnapVersusCardToHold();
                        CaptureHoldAspects();
                        _holdCaptured = true;
                        Log("hold shots");
                        if (SessionState.GetBool(ShotsOnlyKey, false))
                        {
                            Finish("ok-shots");
                            return;
                        }
                    }
                    presenter.DebugTapContinue();
                    return;
                }

                // After hold dismiss, cue Id clears / phase Completes — move on.
                if (_holdCaptured &&
                    (presenter.ActiveCuePhase == CuePhase.Completed ||
                     presenter.ActiveCuePhase == CuePhase.Idle ||
                     !presenter.IsCuePlaying))
                {
                    Advance(2);
                    return;
                }

                if (elapsed > 50f)
                {
                    Fail("timeout vs hold active=" + presenter.ActiveCueId + " phase=" + presenter.ActiveCuePhase);
                    return;
                }
                return;
            }

            // 2: Dismiss VS / story / how-to / countdown → force win path
            if (phase == 2)
            {
                if (presenter != null && presenter.IsCuePlaying)
                {
                    presenter.DebugTapContinue();
                    return;
                }
                // Countdown is not a CuePlayer beat — force-end boot if still stuck before watch.
                if (presenter != null && presenter.IsCuePlaying == false &&
                    GateDroneEncounter.Active != null &&
                    GateDroneEncounter.Active.Core != null &&
                    GateDroneEncounter.Active.Core.Phase == MemoryPhase.Idle &&
                    elapsed > 4f)
                {
                    presenter.DebugForceEndBoot();
                }
                if (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                    enc.DebugFinishWatchImmediate();
                if (elapsed > 1.2f)
                {
                    var host = Object.FindFirstObjectByType<ShellBattleHost>();
                    if (host != null) host.ReportWin();
                    else
                    {
                        GameFlowManager.Instance.PrepareResultsState(true, 100, 100);
                        GameFlowManager.Instance.CompleteEncounter(true);
                    }
                    Advance(3);
                }
                if (elapsed > 40f) { Fail("timeout win"); return; }
                return;
            }

            // 3: Results win → title
            if (phase == 3)
            {
                if (scene != ShellScenes.Results && elapsed > 1.5f)
                {
                    GameFlowManager.Instance.PrepareResultsState(true, 100, 100);
                    GameStateService.Instance?.GoResults(fade: false);
                }
                if (scene == ShellScenes.Results && elapsed > 1f)
                {
                    GameStateService.Instance?.DisarmFadeRaycasts();
                    GameFlowManager.Instance.ReturnToTitle();
                    GameStateService.Instance?.GoTitle(fade: false);
                    Advance(4);
                    return;
                }
                if (elapsed > 25f) { Fail("timeout win results"); return; }
                return;
            }

            // 4: Title → battle for loss
            if (phase == 4)
            {
                if (scene != ShellScenes.Title && elapsed > 1f)
                    GameStateService.Instance?.GoTitle(fade: false);
                if (scene == ShellScenes.Title && elapsed > 0.8f)
                {
                    GameStateService.Instance.GoBattle(fade: false);
                    Advance(5);
                    return;
                }
                if (elapsed > 20f) { Fail("timeout retitle"); return; }
                return;
            }

            // 5: Loss path — skip cues then ReportLoss
            if (phase == 5)
            {
                var p2 = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (p2 != null && p2.IsCuePlaying)
                {
                    if (elapsed > 0.3f) p2.DebugForceEndBoot();
                    return;
                }
                if (scene == ShellScenes.Battle && elapsed > 1f)
                {
                    var host = Object.FindFirstObjectByType<ShellBattleHost>();
                    if (host != null) host.ReportLoss();
                    else
                    {
                        GameFlowManager.Instance.PrepareResultsState(false, 0, 40);
                        GameFlowManager.Instance.CompleteEncounter(false);
                    }
                    Advance(6);
                    return;
                }
                if (elapsed > 30f) { Fail("timeout loss"); return; }
                return;
            }

            if (phase == 6)
            {
                if (scene != ShellScenes.Results && elapsed > 1.5f)
                {
                    GameFlowManager.Instance.PrepareResultsState(false, 0, 40);
                    GameStateService.Instance?.GoResults(fade: false);
                }
                if (scene == ShellScenes.Results && elapsed > 1f)
                {
                    Finish("ok");
                    return;
                }
                if (elapsed > 25f) { Fail("timeout loss results"); return; }
            }
        }

        private static void CaptureHoldAspects()
        {
            // Camera-render battle overlay canvases — ScreenCapture often grabs Scene view
            // when the Editor harness is paused / Game view unfocused.
            CaptureOverlayAspect("vs_hold_16x9.png", 1920, 1080);
            CaptureOverlayAspect("vs_hold_gameview.png", 1920, 1080);
            CaptureOverlayAspect("vs_hold_iphone_tall.png", 1170, 2532);
        }

        private static void CaptureScreen(string file)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, file));
        }

        private static void CaptureScreenSync(string file)
        {
            // Prefer deterministic overlay render at Game-view-ish 16:9.
            CaptureOverlayAspect(file, 1920, 1080);
        }

        private static void CaptureOverlayAspect(string file, int width, int height)
        {
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (canvases == null || canvases.Length == 0)
            {
                CaptureScreen(file);
                return;
            }

            var camGo = new GameObject("BattleIntroCaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.02f, 0.05f, 1f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 100f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.enabled = false;
            cam.cullingMask = ~0;

            var restore = new List<(Canvas c, RenderMode mode, Camera world, float plane, int sort)>();
            foreach (var c in canvases)
            {
                if (c == null) continue;
                string n = c.gameObject.name ?? "";
                bool named =
                    n.StartsWith("BattleCanvas") ||
                    n.Contains("CueContinue") ||
                    n.Contains("Versus") ||
                    n.Contains("Storyboard") ||
                    n.Contains("Fighters") ||
                    n.Contains("Stage");
                bool sorted =
                    c.overrideSorting &&
                    c.sortingOrder >= BattleLayerStack.Background &&
                    c.sortingOrder <= BattleLayerStack.CuePrompt;
                if (!named && !sorted) continue;

                restore.Add((c, c.renderMode, c.worldCamera, c.planeDistance, c.sortingOrder));
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 1f;
                c.overrideSorting = true;
            }

            Canvas.ForceUpdateCanvases();
            try
            {
                float aspect = width / (float)height;
                cam.aspect = aspect;
                cam.orthographicSize = aspect >= 1f ? 5f : 5f / aspect;

                var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                var prev = RenderTexture.active;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                cam.targetTexture = null;
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                Log("shot " + file + " canvases=" + restore.Count);
            }
            finally
            {
                foreach (var r in restore)
                {
                    if (r.c == null) continue;
                    r.c.renderMode = r.mode;
                    r.c.worldCamera = r.world;
                    r.c.planeDistance = r.plane;
                    r.c.sortingOrder = r.sort;
                }
                Object.DestroyImmediate(camGo);
                Canvas.ForceUpdateCanvases();
            }
        }

        private static void Advance(int phase)
        {
            SessionState.SetInt(PhaseKey, phase);
            _phaseStart = EditorApplication.timeSinceStartup;
        }

        private static void Fail(string why)
        {
            Log("FAIL " + why);
            Finish("fail:" + why);
        }

        private static void Finish(string status)
        {
            Unsubscribe();
            EditorApplication.isPaused = false;
            var sb = new StringBuilder();
            sb.AppendLine("status=" + status);
            sb.AppendLine("errors=" + CountRealErrors());
            sb.AppendLine("warnings=" + CountRealWarnings());
            sb.AppendLine("rawErrors=" + _errors.Count);
            sb.AppendLine("rawWarnings=" + _warnings.Count);
            sb.AppendLine("--- ERRORS ---");
            foreach (var e in _errors)
            {
                if (!IsNoise(e)) sb.AppendLine(e);
            }
            sb.AppendLine("--- WARNINGS ---");
            foreach (var w in _warnings)
            {
                if (!IsNoise(w)) sb.AppendLine(w);
            }
            File.WriteAllText(ConsolePath, sb.ToString());
            File.AppendAllText(StatusPath, "DONE " + status + "\n");
            SessionState.SetBool(ArmedKey, false);
            SessionState.SetInt(PhaseKey, 0);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            Debug.Log("[BattleIntroCapture] " + status +
                      " err=" + CountRealErrors() + " warn=" + CountRealWarnings());
        }

        private static int CountRealErrors()
        {
            int n = 0;
            foreach (var e in _errors) if (!IsNoise(e)) n++;
            return n;
        }

        private static int CountRealWarnings()
        {
            int n = 0;
            foreach (var w in _warnings) if (!IsNoise(w)) n++;
            return n;
        }

        private static bool IsNoise(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return true;
            // Known Editor/Account noise — not game console.
            if (msg.IndexOf("Account API did not become accessible", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (msg.IndexOf("Serialization depth limit", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
        }

        private static void Subscribe()
        {
            if (_subscribed) return;
            Application.logMessageReceived += OnLog;
            _subscribed = true;
        }

        private static void Unsubscribe()
        {
            if (!_subscribed) return;
            Application.logMessageReceived -= OnLog;
            _subscribed = false;
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                _errors.Add(condition);
            else if (type == LogType.Warning)
                _warnings.Add(condition);
        }

        private static void Log(string line)
        {
            File.AppendAllText(StatusPath, line + "\n");
            Debug.Log("[BattleIntroCapture] " + line);
        }
    }
}
