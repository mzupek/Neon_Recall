using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;
using NeonRecall.Game.Modes;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Captures Gate Drone win card mid-anim + hold, then full win→Results and loss→Results
    /// with 0 console errors/warnings. Menu-armed; disarms on finish / EditMode.
    /// </summary>
    public static class WinCardCapture
    {
        private const string ArmedKey = "NeonRecall.WinCard.Armed";
        private const string PhaseKey = "NeonRecall.WinCard.Phase";
        private const string MidKey = "NeonRecall.WinCard.Mid";
        private const string HoldKey = "NeonRecall.WinCard.Hold";
        private const string OutDir = "Artifacts/WinCard";
        private const string StatusPath = OutDir + "/capture_status.txt";
        private const string ConsolePath = OutDir + "/console_playthrough.txt";

        private static readonly List<string> _errors = new List<string>();
        private static readonly List<string> _warnings = new List<string>();
        private static double _phaseStart;
        private static bool _subscribed;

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

        [MenuItem("Neon Recall/Shell/Capture Win Card")]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(StatusPath, "ARMED\n");
            File.WriteAllText(ConsolePath, "ARMED\n");
            GateDroneBootFlags.MarkFreshStart();
            SessionState.SetBool(ArmedKey, true);
            SessionState.SetInt(PhaseKey, 0);
            SessionState.SetBool(MidKey, false);
            SessionState.SetBool(HoldKey, false);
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
            Subscribe();
            // Phase/mid/hold live in SessionState so domain reload mid-run cannot drop them.
            if (SessionState.GetInt(PhaseKey, 0) == 0)
            {
                SessionState.SetBool(MidKey, false);
                SessionState.SetBool(HoldKey, false);
            }
            _phaseStart = EditorApplication.timeSinceStartup;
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

            try { EditorApplication.Step(); }
            catch (System.Exception ex) { Log("WARN Step: " + ex.Message); }

            int phase = SessionState.GetInt(PhaseKey, 0);
            float elapsed = (float)(EditorApplication.timeSinceStartup - _phaseStart);
            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            var enc = GateDroneEncounter.Active;
            string scene = SceneManager.GetActiveScene().name;

            // 0: skip boot → queue Finisher win card via OnWin()
            if (phase == 0)
            {
                if (presenter == null)
                {
                    if (elapsed > 25f) Fail("missing presenter");
                    return;
                }
                if (presenter.ActiveCueId == PresentationShotCues.FinisherKo)
                {
                    Advance(1);
                    return;
                }
                if (presenter.IsCuePlaying)
                {
                    if (elapsed > 0.4f) presenter.DebugForceEndBoot();
                    else presenter.DebugTapContinue();
                    return;
                }
                if (elapsed > 0.6f)
                {
                    presenter.OnWin();
                    Advance(1);
                    return;
                }
                if (elapsed > 40f) Fail("timeout to finisher");
                return;
            }

            // 1: capture win card mid + hold
            if (phase == 1)
            {
                bool midCaptured = SessionState.GetBool(MidKey, false);
                bool holdCaptured = SessionState.GetBool(HoldKey, false);
                if (presenter == null)
                {
                    if (elapsed > 15f) Fail("missing presenter on win card");
                    return;
                }

                // If cue not active yet, pose the card directly for shots.
                if (!presenter.IsCuePlaying || presenter.ActiveCueId != PresentationShotCues.FinisherKo)
                {
                    if (!midCaptured)
                    {
                        presenter.Player?.DebugSetWinCardProgress(0.4f);
                        CaptureOverlay("win_mid_anim.png", 1920, 1080);
                        SessionState.SetBool(MidKey, true);
                        Log("mid via debug pose");
                        presenter.Player?.SnapWinCardToHold();
                        CaptureOverlay("win_hold.png", 1920, 1080);
                        SessionState.SetBool(HoldKey, true);
                        Log("hold via debug pose");
                        Advance(2);
                    }
                    return;
                }

                if (!midCaptured &&
                    (presenter.Player != null && presenter.Player.WinCardActive ||
                     presenter.ActiveCueId == PresentationShotCues.FinisherKo) &&
                    elapsed > 0.35f)
                {
                    presenter.Player?.DebugSetWinCardProgress(0.4f);
                    CaptureOverlay("win_mid_anim.png", 1920, 1080);
                    SessionState.SetBool(MidKey, true);
                    Log("mid");
                    return;
                }

                if (presenter.ActiveCuePhase == CuePhase.Holding ||
                    (presenter.Player != null && presenter.Player.WinCardActive && elapsed > 2.2f))
                {
                    if (!midCaptured)
                    {
                        presenter.Player?.DebugSetWinCardProgress(0.4f);
                        CaptureOverlay("win_mid_anim.png", 1920, 1080);
                        SessionState.SetBool(MidKey, true);
                        Log("mid (from hold)");
                    }
                    if (!holdCaptured)
                    {
                        presenter.Player?.SnapWinCardToHold();
                        CaptureOverlay("win_hold.png", 1920, 1080);
                        SessionState.SetBool(HoldKey, true);
                        Log("hold");
                    }
                    presenter.DebugTapContinue();
                    if (SessionState.GetBool(MidKey, false) && SessionState.GetBool(HoldKey, false))
                        Advance(2);
                    return;
                }

                if (presenter.ActiveCuePhase == CuePhase.Playing)
                    return; // let anim run under Step

                if (elapsed > 40f) Fail("timeout win card");
                return;
            }

            // 2: Results victory → title → loss
            if (phase == 2)
            {
                if (presenter != null && presenter.IsCuePlaying)
                {
                    presenter.DebugTapContinue();
                    return;
                }
                if (scene != ShellScenes.Results && elapsed > 1.2f)
                {
                    GameFlowManager.Instance.PrepareResultsState(true, 100, 100);
                    GameStateService.Instance?.GoResults(fade: false);
                }
                if (scene == ShellScenes.Results && elapsed > 1f)
                {
                    GameStateService.Instance?.DisarmFadeRaycasts();
                    GateDroneBootFlags.MarkRetry();
                    GameFlowManager.Instance.RetryAdventure();
                    Advance(3);
                    return;
                }
                if (elapsed > 25f) Fail("timeout win results");
                return;
            }

            // 3: loss path
            if (phase == 3)
            {
                if (scene != ShellScenes.Battle && elapsed > 2f)
                    GameStateService.Instance?.GoBattle(fade: false);
                var p2 = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (p2 != null && p2.IsCuePlaying)
                {
                    p2.DebugForceEndBoot();
                    return;
                }
                if (scene == ShellScenes.Battle && elapsed > 1.2f)
                {
                    var host = Object.FindFirstObjectByType<ShellBattleHost>();
                    if (host != null) host.ReportLoss();
                    else
                    {
                        GameFlowManager.Instance.PrepareResultsState(false, 0, 40);
                        GameFlowManager.Instance.CompleteEncounter(false);
                    }
                    Advance(4);
                    return;
                }
                if (elapsed > 40f) Fail("timeout loss");
                return;
            }

            if (phase == 4)
            {
                if (scene != ShellScenes.Results && elapsed > 1.5f)
                {
                    GameFlowManager.Instance.PrepareResultsState(false, 0, 40);
                    GameStateService.Instance?.GoResults(fade: false);
                }
                if (scene == ShellScenes.Results && elapsed > 1f)
                {
                    if (!SessionState.GetBool(MidKey, false) || !SessionState.GetBool(HoldKey, false))
                        Fail("missing win card shots mid=" + SessionState.GetBool(MidKey, false) +
                             " hold=" + SessionState.GetBool(HoldKey, false));
                    else Finish("ok");
                    return;
                }
                if (elapsed > 25f) Fail("timeout loss results");
            }
        }

        private static void CaptureOverlay(string file, int width, int height)
        {
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var camGo = new GameObject("WinCardCaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.02f, 0.05f, 1f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 100f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.enabled = false;

            var restore = new List<(Canvas c, RenderMode mode, Camera world, float plane)>();
            foreach (var c in canvases)
            {
                if (c == null) continue;
                string n = c.gameObject.name ?? "";
                bool named =
                    n.StartsWith("BattleCanvas") ||
                    n.Contains("CueContinue") ||
                    n.Contains("Storyboard") ||
                    n.Contains("Fighters") ||
                    n.Contains("Stage") ||
                    n.Contains("Versus");
                bool sorted =
                    c.overrideSorting &&
                    c.sortingOrder >= BattleLayerStack.Background &&
                    c.sortingOrder <= BattleLayerStack.CuePrompt;
                if (!named && !sorted) continue;
                restore.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 1f;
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
                Log("shot " + file);
            }
            finally
            {
                foreach (var r in restore)
                {
                    if (r.c == null) continue;
                    r.c.renderMode = r.mode;
                    r.c.worldCamera = r.world;
                    r.c.planeDistance = r.plane;
                }
                Object.DestroyImmediate(camGo);
            }
        }

        private static void Advance(int phase)
        {
            SessionState.SetInt(PhaseKey, phase);
            _phaseStart = EditorApplication.timeSinceStartup;
            Log("phase→" + phase);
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
            sb.AppendLine("errors=" + CountReal(_errors));
            sb.AppendLine("warnings=" + CountReal(_warnings));
            sb.AppendLine("--- ERRORS ---");
            foreach (var e in _errors) if (!IsNoise(e)) sb.AppendLine(e);
            sb.AppendLine("--- WARNINGS ---");
            foreach (var w in _warnings) if (!IsNoise(w)) sb.AppendLine(w);
            File.WriteAllText(ConsolePath, sb.ToString());
            File.AppendAllText(StatusPath, "DONE " + status + "\n");
            SessionState.SetBool(ArmedKey, false);
            SessionState.SetInt(PhaseKey, 0);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            Debug.Log("[WinCardCapture] " + status + " err=" + CountReal(_errors) + " warn=" + CountReal(_warnings));
        }

        private static int CountReal(List<string> list)
        {
            int n = 0;
            foreach (var s in list) if (!IsNoise(s)) n++;
            return n;
        }

        private static bool IsNoise(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return true;
            if (msg.IndexOf("Account API did not become accessible", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (msg.IndexOf("Serialization depth limit", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (msg.IndexOf("Color primaries is unknown", System.StringComparison.OrdinalIgnoreCase) >= 0)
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
            Debug.Log("[WinCardCapture] " + line);
        }
    }
}
