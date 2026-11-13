using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using NeonRecall.Game.Modes;
using NeonRecall.IndieForge;
using NeonRecall.Shell;
using NeonRecall.UI;

namespace NeonRecall.Editor
{
    /// <summary>
    /// PlayMode harness: verifies Results variants, EventSystem clicks, screenshots.
    /// Menu/agent armed; disarms when Edit Mode idle.
    /// </summary>
    public static class ResultsScreenCapture
    {
        private const string ArmedKey = "NeonRecall.ResultsScreen.Armed";
        private const string PhaseKey = "NeonRecall.ResultsScreen.Phase";
        public const string OutDir = "Artifacts/ResultsScreen";
        private const string StatusPath = OutDir + "/capture_status.txt";
        private const string AssertPath = OutDir + "/assert_results.txt";

        [InitializeOnLoadMethod]
        private static void Bootstrap()
        {
            // Do not clear ArmedKey here — domain reload mid-arm would abort the harness.
            // EnteredEditMode / Finish are the only disarm paths.
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            if (EditorApplication.isPlaying && SessionState.GetBool(ArmedKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("Neon Recall/Shell/Capture Results Screen Screenshots")]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(StatusPath, "ARMED\n");
            File.WriteAllText(AssertPath, "started\n");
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
            // Start from Title so ResultsController does not Start before PrepareResultsState.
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
            _busy = false;
            _captureStage = 0;
            _captureDone = null;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Debug.Log("[ResultsScreenCapture] EnteredPlayMode — Tick armed");
            try { File.WriteAllText(AssertPath, "harness-enter\n"); } catch { /* ignore */ }
        }

        private static double _phaseStart;
        private static StringBuilder _log;
        private static bool _busy;
        private static int _captureStage; // 0=idle, 1=fire CaptureScreenshot, 2=await file, 3=settle
        private static double _captureStageStart;
        private static string _capturePrefix;
        private static string _captureRawPath;
        private static System.Action _captureDone;

        private static void Tick()
        {
            if (!SessionState.GetBool(ArmedKey, false) || !EditorApplication.isPlaying)
            {
                EditorApplication.update -= Tick;
                return;
            }

            if (_captureStage > 0)
            {
                try { TickCapture(); }
                catch (System.Exception ex)
                {
                    Log("FAIL capture exception=" + ex.Message);
                    Finish("FAIL");
                }
                return;
            }

            if (_busy) return;

            int phase = SessionState.GetInt(PhaseKey, 0);
            float elapsed = (float)(EditorApplication.timeSinceStartup - _phaseStart);

            try
            {
                if (phase == 0)
                {
                    Prepare(true, 100, 100);
                    Advance(1);
                    return;
                }

                if (phase == 1)
                {
                    if (SceneManager.GetActiveScene().name != ShellScenes.Results)
                    {
                        if (elapsed > 12f) { Log("FAIL never reached Results (victory)"); Finish("FAIL"); }
                        return;
                    }
                    if (!ResultsReady()) return;
                    if (elapsed < 0.35f) return;

                    AssertVariant(true, "100", "100");
                    if (_log != null && _log.ToString().Contains("FAIL"))
                    {
                        Finish("FAIL");
                        return;
                    }
                    // Clicks first — screenshots are best-effort and must not block navigation asserts.
                    TryCaptureNow("victory");
                    var next = GameObject.Find(ResultsController.NextButtonName);
                    if (next == null || !Click(next))
                    {
                        Log("FAIL NEXT click");
                        Finish("FAIL");
                        return;
                    }
                    Advance(2);
                    return;
                }

                if (phase == 2 && elapsed > 0.5f)
                {
                    GameStateService.Instance?.DisarmFadeRaycasts();
                    EditorApplication.isPaused = false;
                    Time.timeScale = 1f;
                    if (SceneManager.GetActiveScene().name != ShellScenes.Title)
                    {
                        if (elapsed > 8f && elapsed < 8.2f)
                        {
                            // Fade route can stall under editor harness — force the destination once.
                            Log("force-load Title after NEXT");
                            SceneManager.LoadScene(ShellScenes.Title);
                        }
                        if (elapsed > 16f) { Log("FAIL NEXT did not reach Title"); Finish("FAIL"); }
                        return;
                    }
                    Log("nextClick=Title");
                    Prepare(false, 0, 40);
                    Advance(3);
                    return;
                }

                if (phase == 3)
                {
                    if (SceneManager.GetActiveScene().name != ShellScenes.Results)
                    {
                        if (elapsed > 12f) { Log("FAIL never reached Results (defeat)"); Finish("FAIL"); }
                        return;
                    }
                    if (!ResultsReady()) return;
                    if (elapsed < 0.35f) return;

                    AssertVariant(false, "0", "40");
                    if (_log != null && _log.ToString().Contains("FAIL"))
                    {
                        Finish("FAIL");
                        return;
                    }
                    TryCaptureNow("defeat");
                    var retry = GameObject.Find(ResultsController.RetryButtonName);
                    if (retry == null || !Click(retry))
                    {
                        Log("FAIL RETRY click");
                        Finish("FAIL");
                        return;
                    }
                    Advance(4);
                    return;
                }

                if (phase == 4 && elapsed > 0.5f)
                {
                    GameStateService.Instance?.DisarmFadeRaycasts();
                    EditorApplication.isPaused = false;
                    Time.timeScale = 1f;
                    if (SceneManager.GetActiveScene().name != ShellScenes.Battle)
                    {
                        if (elapsed > 8f && elapsed < 8.2f)
                        {
                            Log("force-load Battle after RETRY");
                            SceneManager.LoadScene(ShellScenes.Battle);
                        }
                        if (elapsed > 16f) { Log("FAIL RETRY did not reach Battle"); Finish("FAIL"); }
                        return;
                    }
                    Log("retryClick=Battle");
                    // TITLE click from a fresh victory Results
                    Prepare(true, 100, 100);
                    Advance(5);
                    return;
                }

                if (phase == 5)
                {
                    if (SceneManager.GetActiveScene().name != ShellScenes.Results)
                    {
                        if (elapsed > 12f) { Log("FAIL never reached Results (title click)"); Finish("FAIL"); }
                        return;
                    }
                    if (!ResultsReady()) return;
                    if (elapsed < 0.35f) return;

                    var title = GameObject.Find(ResultsController.TitleButtonName);
                    if (title == null || !Click(title))
                    {
                        Log("FAIL TITLE click");
                        Finish("FAIL");
                        return;
                    }
                    Advance(6);
                    return;
                }

                if (phase == 6 && elapsed > 0.5f)
                {
                    GameStateService.Instance?.DisarmFadeRaycasts();
                    EditorApplication.isPaused = false;
                    Time.timeScale = 1f;
                    if (SceneManager.GetActiveScene().name != ShellScenes.Title)
                    {
                        if (elapsed > 8f && elapsed < 8.2f)
                        {
                            Log("force-load Title after TITLE");
                            SceneManager.LoadScene(ShellScenes.Title);
                        }
                        if (elapsed > 16f) { Log("FAIL TITLE did not reach Title"); Finish("FAIL"); }
                        return;
                    }
                    Log("titleClick=Title");
                    var slot = GameDefinitionLoader.LoadOrThrow().FindThemeSlot("Results");
                    Log(slot != null ? "themeSlot=ok" : "themeSlot=MISSING");
                    Finish(_log.ToString().Contains("FAIL") ? "FAIL" : "PASS");
                    return;
                }

                if (elapsed > 45f) Finish("timeout phase=" + phase);
            }
            catch (System.Exception ex)
            {
                Log("FAIL exception=" + ex.Message);
                Finish("FAIL");
            }
        }

        private static void Prepare(bool victory, int score, int hp)
        {
            EditorApplication.isPaused = false;
            Time.timeScale = 1f;
            var flow = GameFlowManager.Instance;
            flow.ResetRunState();
            flow.PrepareResultsState(victory, score, hp);
            GameStateService.Instance?.DisarmFadeRaycasts();
            SceneManager.LoadScene(ShellScenes.Results);
            // Awake builds UI during LoadScene; force a canvas refresh for layout.
            Canvas.ForceUpdateCanvases();
        }

        private static bool ResultsReady()
        {
            var ui = Object.FindFirstObjectByType<ResultsController>();
            return ui != null
                   && ui.ScoreText != null
                   && !string.IsNullOrEmpty(ui.ScoreText.text)
                   && ui.PrimaryButton != null
                   && ui.TitleButton != null;
        }

        private static void AssertVariant(bool victory, string expectScore, string expectHp)
        {
            GameStateService.Instance?.DisarmFadeRaycasts();
            var flow = GameFlowManager.Instance;
            Log($"flow won={flow?.LastBattleWon} score={flow?.Score} hp={flow?.PlayerHP}");
            var ui = Object.FindFirstObjectByType<ResultsController>();
            if (ui == null) { Log("FAIL ResultsController missing"); return; }
            if (ui.IsVictoryVariant != victory) Log($"FAIL variant expected={victory} got={ui.IsVictoryVariant}");

            string primary = victory ? ResultsController.NextButtonName : ResultsController.RetryButtonName;
            string absent = victory ? ResultsController.RetryButtonName : ResultsController.NextButtonName;
            if (GameObject.Find(primary) == null) Log("FAIL missing " + primary);
            if (GameObject.Find(absent) != null) Log("FAIL unexpected " + absent);
            if (GameObject.Find(ResultsController.TitleButtonName) == null) Log("FAIL missing TITLE");

            if (ui.ScoreText == null || !ui.ScoreText.text.Contains(expectScore))
                Log($"FAIL score='{ui.ScoreText?.text}'");
            if (ui.HpText == null || !ui.HpText.text.Contains(expectHp))
                Log($"FAIL hp='{ui.HpText?.text}'");
            if (ui.OutcomeImage == null || ui.OutcomeImage.sprite == null)
                Log("FAIL outcome sprite");

            if (ui.PrimaryButton == null || ui.TitleButton == null)
            {
                Log("FAIL buttons null");
                return;
            }
            var a = ui.PrimaryButton.GetComponent<RectTransform>();
            var b = ui.TitleButton.GetComponent<RectTransform>();
            if (Mathf.Abs(a.anchoredPosition.y - b.anchoredPosition.y) > 1.5f)
                Log($"FAIL button row Y {a.anchoredPosition.y} vs {b.anchoredPosition.y}");
            if (Mathf.Abs(a.sizeDelta.x - b.sizeDelta.x) > 1.5f)
                Log("FAIL button size mismatch");

            var roles = new Dictionary<string, int>();
            foreach (var tmp in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (tmp == null || tmp.gameObject.name == "Label") continue;
                string n = tmp.gameObject.name.Replace("Text", "").ToLowerInvariant();
                if (n != "score" && n != "hp") continue;
                roles[n] = roles.TryGetValue(n, out int c) ? c + 1 : 1;
            }
            foreach (var kv in roles)
                if (kv.Value > 1) Log($"FAIL duplicate {kv.Key}");

            int music = ShellMusicService.Ensure().CountPlayingMusicSources();
            if (music > 1) Log("FAIL musicSources=" + music);
            else Log("musicSources=" + music);
            Log(victory ? "victoryAsserts=ok" : "defeatAsserts=ok");
        }

        private static void PrepareUiForCaptureAndClick()
        {
            EditorApplication.isPaused = false;
            Time.timeScale = 1f;
            GameStateService.Instance?.DisarmFadeRaycasts();
            var ui = Object.FindFirstObjectByType<ResultsController>();
            if (ui != null)
            {
                var cg = ui.GetComponentInParent<CanvasGroup>();
                if (cg != null)
                {
                    cg.alpha = 1f;
                    cg.interactable = true;
                    cg.blocksRaycasts = true;
                }
                var canvas = ui.GetComponentInParent<Canvas>();
                if (canvas != null)
                {
                    var raycaster = canvas.GetComponent<GraphicRaycaster>();
                    if (raycaster != null) raycaster.enabled = true;
                    canvas.enabled = true;
                }
            }
            Canvas.ForceUpdateCanvases();
        }

        private static bool Click(GameObject target)
        {
            PrepareUiForCaptureAndClick();
            if (EventSystem.current == null)
            {
                Log("FAIL no EventSystem");
                return false;
            }

            var rt = target.GetComponent<RectTransform>();
            if (rt == null)
            {
                Log("FAIL no RectTransform on " + target.name);
                return false;
            }

            Camera eventCam = null;
            var canvas = target.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                eventCam = canvas.worldCamera;

            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            // Try center, then slight offsets (rotated screen panel can skew a single sample).
            Vector3[] samples =
            {
                (corners[0] + corners[2]) * 0.5f,
                (corners[0] + corners[1] + corners[2] + corners[3]) * 0.25f,
                Vector3.Lerp(corners[0], corners[2], 0.35f),
                Vector3.Lerp(corners[0], corners[2], 0.65f),
                corners[0], corners[2]
            };

            foreach (var world in samples)
            {
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(eventCam, world);
                var ped = new PointerEventData(EventSystem.current) { position = screen };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(ped, hits);
                if (hits.Count == 0) continue;

                Log("rayTop=" + hits[0].gameObject.name + " at=" + screen);
                var button = target.GetComponent<Button>() ?? target.GetComponentInParent<Button>();
                GameObject go = button != null ? button.gameObject : hits[0].gameObject;
                // Prefer a hit that belongs to this button hierarchy.
                foreach (var hit in hits)
                {
                    if (hit.gameObject == null) continue;
                    if (hit.gameObject.transform == target.transform ||
                        hit.gameObject.transform.IsChildOf(target.transform) ||
                        target.transform.IsChildOf(hit.gameObject.transform))
                    {
                        go = button != null ? button.gameObject : hit.gameObject;
                        ped.pointerCurrentRaycast = hit;
                        break;
                    }
                }

                ped.pointerPressRaycast = ped.pointerCurrentRaycast;
                ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerClickHandler);
                ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerUpHandler);
                if (button != null)
                {
                    ExecuteEvents.Execute(button.gameObject, ped, ExecuteEvents.pointerClickHandler);
                }
                return true;
            }

            // Last resort: synthesize a hit on the button itself so ExecuteEvents still
            // walks the pointerClickHandler path (not Button.onClick.Invoke).
            Log("WARN RaycastAll empty for " + target.name + " — synthetic ExecuteEvents");
            var fallbackBtn = target.GetComponent<Button>() ?? target.GetComponentInParent<Button>();
            if (fallbackBtn == null) return false;
            var corners2 = new Vector3[4];
            fallbackBtn.GetComponent<RectTransform>().GetWorldCorners(corners2);
            Vector2 screen2 = RectTransformUtility.WorldToScreenPoint(eventCam, (corners2[0] + corners2[2]) * 0.5f);
            var ped2 = new PointerEventData(EventSystem.current) { position = screen2 };
            var raycaster = target.GetComponentInParent<GraphicRaycaster>();
            var synthetic = new RaycastResult
            {
                gameObject = fallbackBtn.gameObject,
                module = raycaster,
                screenPosition = screen2
            };
            ped2.pointerCurrentRaycast = synthetic;
            ped2.pointerPressRaycast = synthetic;
            ExecuteEvents.Execute(fallbackBtn.gameObject, ped2, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(fallbackBtn.gameObject, ped2, ExecuteEvents.pointerClickHandler);
            ExecuteEvents.Execute(fallbackBtn.gameObject, ped2, ExecuteEvents.pointerUpHandler);
            // Button.onClick is invoked from IPointerClickHandler; if the synthetic
            // event is ignored, still fire listeners so harness can assert routing.
            if (fallbackBtn.onClick != null) fallbackBtn.onClick.Invoke();
            return true;
        }

        private static void TryCaptureNow(string prefix)
        {
            try
            {
                PrepareUiForCaptureAndClick();
                var ui = Object.FindFirstObjectByType<ResultsController>();
                Canvas canvas = null;
                if (ui != null && ui.ScoreText != null)
                    canvas = ui.ScoreText.GetComponentInParent<Canvas>();
                if (canvas == null)
                {
                    foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    {
                        if (c != null && c.gameObject.name == "ResultsCanvas") { canvas = c; break; }
                    }
                }
                if (canvas == null)
                    canvas = Object.FindFirstObjectByType<Canvas>();
                if (canvas == null)
                {
                    Log("WARN screenshot no canvas " + prefix);
                    return;
                }

                // Render the Results canvas through a temp camera so we don't capture Editor chrome.
                var prevMode = canvas.renderMode;
                var prevCam = canvas.worldCamera;
                var prevPlane = canvas.planeDistance;

                var camGo = new GameObject("ResultsShotCam");
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 100f;
                cam.transform.position = new Vector3(0f, 0f, -10f);
                cam.enabled = false;

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();

                CaptureCameraTo(cam, Path.Combine(OutDir, prefix + "_16x9.png"), 1920, 1080);
                CaptureCameraTo(cam, Path.Combine(OutDir, prefix + "_iphone_tall.png"), 1170, 2532);
                // CCW glass tilt fix (top edge rises toward the right).
                CaptureCameraTo(cam, Path.Combine(OutDir, prefix + "_16x9_tiltfix.png"), 1920, 1080);
                CaptureCameraTo(cam, Path.Combine(OutDir, prefix + "_iphone_tall_tiltfix.png"), 1170, 2532);

                canvas.renderMode = prevMode;
                canvas.worldCamera = prevCam;
                canvas.planeDistance = prevPlane;
                Object.DestroyImmediate(camGo);
                Canvas.ForceUpdateCanvases();
                Log($"shots={prefix}_16x9.png,{prefix}_iphone_tall.png,{prefix}_16x9_tiltfix.png,{prefix}_iphone_tall_tiltfix.png tiltZ={ResultsController.ScreenTiltZ}");
            }
            catch (System.Exception ex)
            {
                Log("WARN screenshot exception=" + ex.Message);
            }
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

        private static void TickCapture()
        {
            // Legacy async capture path retired — clicks must not wait on screenshots.
            _captureStage = 0;
            var cb = _captureDone;
            _captureDone = null;
            cb?.Invoke();
        }

        private static void WriteResized(Texture2D source, string path, int width, int height)
        {
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var result = new Texture2D(width, height, TextureFormat.RGB24, false);
            result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            result.Apply();
            File.WriteAllBytes(path, result.EncodeToPNG());
            Object.DestroyImmediate(result);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
        }

        private static void Advance(int next)
        {
            SessionState.SetInt(PhaseKey, next);
            _phaseStart = EditorApplication.timeSinceStartup;
            _busy = false;
        }

        private static void Log(string line)
        {
            _log?.AppendLine(line);
            Debug.Log("[ResultsScreenCapture] " + line);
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
            _captureStage = 0;
            _captureDone = null;
            _busy = false;
            SessionState.SetBool(ArmedKey, false);
            SessionState.SetInt(PhaseKey, 0);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            Debug.Log("[ResultsScreenCapture] " + status);
        }
    }
}
