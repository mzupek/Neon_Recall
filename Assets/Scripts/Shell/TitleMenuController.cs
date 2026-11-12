using UnityEngine;
using UnityEngine.UI;
using NeonRecall.Game.Modes;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.Shell
{
    /// <summary>
    /// Title shell menu: Adventure, Classic, Settings, Quit.
    /// Adventure → Gate Drone battle (no Backstory/Walk). Auto-wires at runtime.
    /// </summary>
    public class TitleMenuController : MonoBehaviour
    {
        private Button _adventure;
        private Button _classic;
        private Button _settings;
        private Button _quit;
        private ShellSettingsPanel _settingsPanel;
        private Canvas _canvas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttach()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != ShellScenes.Title) return;
            if (Object.FindFirstObjectByType<TitleMenuController>() != null) return;
            var go = new GameObject("TitleMenuController");
            go.AddComponent<TitleMenuController>();
        }

        private void Start()
        {
            AudioVolumeService.EnsureLoaded();
            GameStateService.Ensure().SyncStateFromActiveScene();
            EnsureCanvas();
            WireExistingButtons();
            EnsureSettingsAndQuit();
            Debug.Log("[TitleMenuController] Title menu ready (Adventure/Classic/Settings/Quit)");
        }

        private void EnsureCanvas()
        {
            _canvas = FindFirstObjectByType<Canvas>();
            if (_canvas == null)
            {
                var go = new GameObject("TitleCanvas");
                _canvas = go.AddComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                go.AddComponent<CanvasScaler>();
                go.AddComponent<GraphicRaycaster>();
            }

            if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }
        }

        private void WireExistingButtons()
        {
            _adventure = FindButton("Adventure", "Start", "AdventureButton");
            _classic = FindButton("Classic", "Play", "ClassicButton");

            if (_adventure != null)
            {
                _adventure.onClick.RemoveAllListeners();
                _adventure.onClick.AddListener(OnAdventure);
            }
            else
            {
                _adventure = CreateMenuButton("AdventureButton", "ADVENTURE", new Vector2(0, 80), OnAdventure);
            }

            if (_classic != null)
            {
                _classic.onClick.RemoveAllListeners();
                _classic.onClick.AddListener(OnClassic);
            }
            else
            {
                _classic = CreateMenuButton("ClassicButton", "CLASSIC", new Vector2(0, 10), OnClassic);
            }
        }

        private void EnsureSettingsAndQuit()
        {
            _settings = FindButton("Settings", "SettingsButton");
            _quit = FindButton("Quit", "QuitButton", "Exit");

            if (_settings == null)
            {
                _settings = CreateMenuButton("SettingsButton", "SETTINGS", new Vector2(0, -60), OnSettings);
            }
            else
            {
                _settings.onClick.RemoveAllListeners();
                _settings.onClick.AddListener(OnSettings);
            }

            if (_quit == null)
            {
                _quit = CreateMenuButton("QuitButton", "QUIT", new Vector2(0, -130), OnQuit);
            }
            else
            {
                _quit.onClick.RemoveAllListeners();
                _quit.onClick.AddListener(OnQuit);
            }

            var host = gameObject;
            _settingsPanel = host.GetComponent<ShellSettingsPanel>();
            if (_settingsPanel == null) _settingsPanel = host.AddComponent<ShellSettingsPanel>();
            _settingsPanel.Build(_canvas.transform);
        }

        private void OnAdventure()
        {
            Debug.Log("[TitleMenuController] Adventure → Gate Drone battle");
            GameFlowManager.Instance.StartNewGame();
        }

        private void OnClassic()
        {
            Debug.Log("[TitleMenuController] Classic → Gameplay");
            GameFlowManager.Instance.LoadClassicMode();
        }

        private void OnSettings()
        {
            _settingsPanel?.Open();
        }

        private void OnQuit()
        {
            Debug.Log("[TitleMenuController] Quit");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private Button CreateMenuButton(string name, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(_canvas.transform, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(280, 56);
            rt.anchoredPosition = pos;
            var img = obj.AddComponent<Image>();
            img.color = new Color(0.08f, 0.45f, 0.55f, 0.95f);
            var btn = obj.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var textGo = new GameObject("Label");
            textGo.transform.SetParent(obj.transform, false);
            var trt = textGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 28;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
#else
            var text = textGo.AddComponent<Text>();
            text.text = label;
            text.fontSize = 28;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#endif
            return btn;
        }

        private static Button FindButton(params string[] terms)
        {
            var buttons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var btn in buttons)
            {
                string n = btn.gameObject.name.ToLowerInvariant();
                foreach (var term in terms)
                {
                    if (n.Contains(term.ToLowerInvariant())) return btn;
                }
            }

            return null;
        }
    }
}
