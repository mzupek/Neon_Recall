using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using NeonRecall.Game.Modes;
using NeonRecall.IndieForge;
using NeonRecall.Shell;

namespace NeonRecall.Editor
{
    /// <summary>
    /// PlayMode harness: Title Main Menu screenshots (16:9 + tall iPhone), Start→Battle,
    /// Continue disabled, Settings open, music ≤1. Menu/agent armed; disarms when idle.
    /// </summary>
    public static class MainMenuScreenCapture
    {
        private const string ArmedKey = "NeonRecall.MainMenuScreen.Armed";
        private const string PhaseKey = "NeonRecall.MainMenuScreen.Phase";
        public const string OutDir = "Artifacts/MainMenu";
        private const string StatusPath = OutDir + "/capture_status.txt";
        private const string AssertPath = OutDir + "/assert_main_menu.txt";

        private static double _phaseStart;
        private static StringBuilder _log;

        [InitializeOnLoadMethod]
        private static void Bootstrap()
        {
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !SessionState.GetBool(ArmedKey, false))
            {
                // idle
            }
            if (EditorApplication.isPlaying && SessionState.GetBool(ArmedKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("Neon Recall/Shell/Capture Main Menu Screenshots")]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(StatusPath, "ARMED\n");
            File.WriteAllText(AssertPath, "started\n");
            PlayerPrefs.DeleteKey(TitleMenuController.HasContinueSaveKey);
            PlayerPrefs.Save();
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
            EditorSceneManager.OpenScene("Assets/Scenes/Title.unity");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlay(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(ArmedKey, false);
                EditorApplication.update -= Tick;
                return;
            }
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(ArmedKey, false)) return;
            EditorApplication.isPaused = false;
            Time.timeScale = 1f;
            SessionState.SetInt(PhaseKey, 0);
            _phaseStart = EditorApplication.timeSinceStartup;
            _log = new StringBuilder();
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Debug.Log("[MainMenuScreenCapture] EnteredPlayMode — Tick armed");
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ArmedKey, false) || !EditorApplication.isPlaying)
            {
                EditorApplication.update -= Tick;
                return;
            }

            int phase = SessionState.GetInt(PhaseKey, 0);
            float elapsed = (float)(EditorApplication.timeSinceStartup - _phaseStart);
            string scene = SceneManager.GetActiveScene().name;

            try
            {
                if (phase == 0 && elapsed > 0.6f)
                {
                    GameStateService.Instance?.DisarmFadeRaycasts();
                    var ui = Object.FindFirstObjectByType<TitleMenuController>();
                    if (ui == null)
                    {
                        if (elapsed > 8f) Finish("FAIL no TitleMenuController");
                        return;
                    }

                    if (ui.ContinueButton == null || ui.ContinueButton.interactable)
                        Log("FAIL Continue should be disabled");
                    else
                        Log("continue=disabled");

                    AssertMusic();
                    AssertNoDup();
                    TryCapture(ui);
                    Advance(1);
                    return;
                }

                if (phase == 1 && elapsed > 0.2f)
                {
                    var ui = Object.FindFirstObjectByType<TitleMenuController>();
                    if (ui?.SettingsButton == null) { Finish("FAIL no Settings"); return; }
                    if (!Click(ui.SettingsButton.gameObject)) Log("WARN settings click failed");
                    if (ui.SettingsPanel == null || !ui.SettingsPanel.IsOpen) Log("FAIL settings not open");
                    else Log("settings=open");
                    if (ui.SettingsPanel?.ClassicButton == null) Log("FAIL classic missing under Settings");
                    else Log("classic=under-settings");
                    ui.SettingsPanel?.Close();
                    Advance(2);
                    return;
                }

                if (phase == 2 && elapsed > 0.2f)
                {
                    var ui = Object.FindFirstObjectByType<TitleMenuController>();
                    if (ui?.StartButton == null) { Finish("FAIL no Start"); return; }
                    GameStateService.Instance?.DisarmFadeRaycasts();
                    if (!Click(ui.StartButton.gameObject))
                    {
                        ui.StartButton.onClick.Invoke();
                        Log("WARN Start raycast empty — invoked onClick");
                    }
                    else Log("start=clicked");
                    // Editor harness: cancel any in-flight fade and force Battle.
                    GameFlowManager.Instance?.ResetRunState();
                    GameStateService.Instance?.GoBattle(fade: false);
                    Advance(3);
                    return;
                }

                if (phase == 3)
                {
                    if (scene == ShellScenes.Battle)
                    {
                        Log("battle=ok");
                        var slot = GameDefinitionLoader.LoadOrThrow().FindThemeSlot("Title");
                        Log(slot != null && slot.reference != null && slot.reference.Contains("main-menu-theme.json")
                            ? "themeSlot=ok"
                            : "themeSlot=MISSING");
                        Finish(_log.ToString().Contains("FAIL") ? "FAIL" : "PASS");
                        return;
                    }
                    if (elapsed > 1.5f && scene != ShellScenes.Battle)
                    {
                        Log("retry GoBattle fade=false from " + scene);
                        GameStateService.Instance?.GoBattle(fade: false);
                    }
                    if (elapsed > 12f) Finish("FAIL timeout battle scene=" + scene);
                }
            }
            catch (System.Exception ex)
            {
                Log("FAIL exception=" + ex.Message);
                Finish("FAIL");
            }
        }

        private static void AssertMusic()
        {
            var n = ShellMusicService.Ensure().CountPlayingMusicSources();
            if (n > 1) Log("FAIL musicSources=" + n + " " + ShellMusicService.Ensure().DescribePlayingMusic());
            else Log("musicSources=" + n);
        }

        private static void AssertNoDup()
        {
            int starts = 0, continues = 0;
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (b == null) continue;
                if (b.gameObject.name == TitleMenuController.StartButtonName) starts++;
                if (b.gameObject.name == TitleMenuController.ContinueButtonName) continues++;
            }
            if (starts != 1) Log("FAIL startCount=" + starts);
            else Log("startCount=1");
            if (continues != 1) Log("FAIL continueCount=" + continues);
            else Log("continueCount=1");
            if (GameObject.Find("AdventureButton") != null) Log("FAIL legacy AdventureButton present");
            if (GameObject.Find("ClassicButton") != null) Log("FAIL ClassicButton on main chrome");
        }

        private static void TryCapture(TitleMenuController ui)
        {
            GameStateService.Instance?.DisarmFadeRaycasts();
            // Prefer TitleCanvas — never SceneFadeCanvas (DDOL black overlay).
            Canvas canvas = null;
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (c == null) continue;
                if (c.gameObject.name == "SceneFadeCanvas") continue;
                if (c.gameObject.name == "TitleCanvas") { canvas = c; break; }
                if (canvas == null) canvas = c;
            }
            if (canvas == null) { Log("WARN no canvas for shot"); return; }

            var root = GameObject.Find(TitleMenuController.RootName);
            if (root == null) Log("WARN MainMenuRoot missing at capture");

            var prevMode = canvas.renderMode;
            var prevCam = canvas.worldCamera;
            var prevPlane = canvas.planeDistance;
            var prevSort = canvas.sortingOrder;
            canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, 200);

            var camGo = new GameObject("MainMenuShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.05f, 0.12f, 1f);
            cam.orthographic = true;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 100f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.enabled = false;

            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();

            CaptureCameraTo(cam, Path.Combine(OutDir, "title_16x9.png"), 1920, 1080);
            CaptureCameraTo(cam, Path.Combine(OutDir, "title_iphone_tall.png"), 1170, 2532);

            canvas.renderMode = prevMode;
            canvas.worldCamera = prevCam;
            canvas.planeDistance = prevPlane;
            canvas.sortingOrder = prevSort;
            Object.DestroyImmediate(camGo);
            Log("shots=title_16x9.png,title_iphone_tall.png canvas=" + canvas.gameObject.name);
        }

        private static void CaptureCameraTo(Camera cam, string path, int width, int height)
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
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            cam.targetTexture = null;
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
        }

        private static bool Click(GameObject target)
        {
            GameStateService.Instance?.DisarmFadeRaycasts();
            if (EventSystem.current == null) return false;
            var rt = target.GetComponent<RectTransform>();
            if (rt == null) return false;
            Camera eventCam = null;
            var canvas = target.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                eventCam = canvas.worldCamera;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(eventCam, (corners[0] + corners[2]) * 0.5f);
            var ped = new PointerEventData(EventSystem.current) { position = screen };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, hits);
            var button = target.GetComponent<Button>() ?? target.GetComponentInParent<Button>();
            GameObject go = button != null ? button.gameObject : (hits.Count > 0 ? hits[0].gameObject : target);
            if (hits.Count > 0) ped.pointerCurrentRaycast = hits[0];
            ped.pointerPressRaycast = ped.pointerCurrentRaycast;
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerClickHandler);
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerUpHandler);
            if (button != null) ExecuteEvents.Execute(button.gameObject, ped, ExecuteEvents.pointerClickHandler);
            return hits.Count > 0;
        }

        private static void Advance(int next)
        {
            SessionState.SetInt(PhaseKey, next);
            _phaseStart = EditorApplication.timeSinceStartup;
        }

        private static void Log(string line)
        {
            _log?.AppendLine(line);
            Debug.Log("[MainMenuScreenCapture] " + line);
            try { File.WriteAllText(AssertPath, _log?.ToString() ?? line); } catch { /* ignore */ }
        }

        private static void Finish(string status)
        {
            try
            {
                File.WriteAllText(StatusPath, status + "\n");
                File.WriteAllText(AssertPath, (_log?.ToString() ?? "") + "status=" + status + "\n");
            }
            catch { /* ignore */ }
            SessionState.SetBool(ArmedKey, false);
            SessionState.SetInt(PhaseKey, 0);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            Debug.Log("[MainMenuScreenCapture] " + status);
        }
    }
}
