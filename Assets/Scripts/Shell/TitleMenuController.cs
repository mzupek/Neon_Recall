using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using NeonRecall.Game.Modes;
using NeonRecall.IndieForge;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.Shell
{
    /// <summary>
    /// Forge Main Menu Start Page on Title.unity: cover-crop BG, logo flourish,
    /// live Start / disabled Continue / Quit + Settings. Help deferred. Adventure is the only mode.
    /// </summary>
    public class TitleMenuController : MonoBehaviour
    {
        public const string StartButtonName = "StartButton";
        public const string ContinueButtonName = "ContinueButton";
        public const string QuitButtonName = "QuitButton";
        public const string SettingsButtonName = "SettingsButton";
        public const string HelpButtonName = "HelpButton";
        public const string LogoName = "MainMenuLogo";
        public const string FooterName = "FooterCredit";
        public const string RootName = "MainMenuRoot";
        public const string HasContinueSaveKey = "NeonRecall.HasContinueSave";

        private MainMenuThemeConfig _theme;
        private MainMenuAssetLoader _assets;
        private Canvas _canvas;
        private RectTransform _root;
        private Image _logoImage;
        private RectTransform _logoRt;
        private Button _start;
        private Button _continue;
        private Button _quit;
        private Button _settings;
        private Button _help;
        private ShellSettingsPanel _settingsPanel;
        private Sprite _logoEnergized;
        private Sprite _logoGlitch;
        private bool _built;
        private bool _flourishStarted;
        private Vector2 _logoBasePos;

        /// <summary>A thin world-map save exists on disk (or the legacy prefs marker is set).</summary>
        public static bool HasContinueSave =>
            NeonRecall.Shell.Framework.WorldMapSave.Exists || PlayerPrefs.GetInt(HasContinueSaveKey, 0) == 1;

        public Button StartButton => _start;
        public Button ContinueButton => _continue;
        public Button QuitButton => _quit;
        public Button SettingsButton => _settings;
        public ShellSettingsPanel SettingsPanel => _settingsPanel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttachBootstrap()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureOnTitleScene();
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (scene.name == ShellScenes.Title) EnsureOnTitleScene();
        }

        private static void EnsureOnTitleScene()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != ShellScenes.Title) return;
            if (Object.FindFirstObjectByType<TitleMenuController>() != null) return;
            var go = new GameObject("TitleMenuController");
            go.AddComponent<TitleMenuController>();
        }

        private void Awake()
        {
            BuildIfNeeded();
        }

        private void OnEnable()
        {
            BuildIfNeeded();
        }

        private void Start()
        {
            BuildIfNeeded();
            BeginFlourishIfNeeded();
        }

        private void BuildIfNeeded()
        {
            if (_built) return;
            _built = true;

            Time.timeScale = 1f;
            AudioVolumeService.EnsureLoaded();
            GameStateService.Ensure().SyncStateFromActiveScene();

            foreach (var other in Object.FindObjectsByType<TitleMenuController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (other != null && other != this)
                {
                    Debug.LogWarning("[TitleMenuController] Destroying duplicate on " + other.gameObject.name);
                    Destroy(other.gameObject);
                }
            }

            _theme = MainMenuThemeConfig.ResolveFromDefinition();
            _assets = new MainMenuAssetLoader();

            EnsureCanvasAndEventSystem();
            GameStateService.Instance?.DisarmFadeRaycasts();
            ClearLegacyScaffold(_canvas.transform);
            BuildMenuUi();
            WireButtons();
            ApplyMusicPolicy();
            GameStateService.Instance?.DisarmFadeRaycasts();
            Debug.Log("[TitleMenuController] Main Menu Start Page ready (Start/Continue/Settings/Quit)");
        }

        private void BeginFlourishIfNeeded()
        {
            if (_flourishStarted) return;
            _flourishStarted = true;
            StartCoroutine(LogoFlourishOnce());
        }

        private void EnsureCanvasAndEventSystem()
        {
            _canvas = Object.FindFirstObjectByType<Canvas>();
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (c != null && (c.gameObject.name == "TitleCanvas" || c.gameObject.name.Contains("Title")))
                {
                    _canvas = c;
                    break;
                }
            }

            if (_canvas == null)
            {
                var go = new GameObject("TitleCanvas");
                _canvas = go.AddComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                go.AddComponent<GraphicRaycaster>();
            }
            else
            {
                var scaler = _canvas.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920, 1080);
                    scaler.matchWidthOrHeight = 0.5f;
                }
                if (_canvas.GetComponent<GraphicRaycaster>() == null)
                {
                    _canvas.gameObject.AddComponent<GraphicRaycaster>();
                }
            }

            _canvas.sortingOrder = Mathf.Max(_canvas.sortingOrder, 100);

            var systems = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            EventSystem keep = null;
            foreach (var es in systems)
            {
                if (es == null) continue;
                if (keep == null) keep = es;
                else Destroy(es.gameObject);
            }
            if (keep == null)
            {
                var esGo = new GameObject("EventSystem");
                keep = esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
            }
            else
            {
                keep.gameObject.SetActive(true);
                keep.enabled = true;
                if (keep.GetComponent<StandaloneInputModule>() == null &&
                    keep.GetComponent<BaseInputModule>() == null)
                {
                    keep.gameObject.AddComponent<StandaloneInputModule>();
                }
            }
        }

        private void ClearLegacyScaffold(Transform canvasRoot)
        {
            var doomed = new List<GameObject>();
            foreach (Transform child in canvasRoot)
            {
                string n = child.name;
                if (n == "AdventureButton" || n == "ClassicButton" || n == "SettingsButton" ||
                    n == "QuitButton" || n == "ExitButton" || n == RootName ||
                    n == "Background" || n == "TitleBackground" || n == "Logo" ||
                    n == StartButtonName || n == ContinueButtonName || n == HelpButtonName ||
                    n == SettingsButtonName || n == QuitButtonName || n == LogoName ||
                    n == FooterName || n == "SettingsPanel")
                {
                    doomed.Add(child.gameObject);
                }
            }

            // Also retire any leftover Adventure/Classic text buttons elsewhere under canvas.
            foreach (var btn in canvasRoot.GetComponentsInChildren<Button>(true))
            {
                if (btn == null) continue;
                string n = btn.gameObject.name.ToLowerInvariant();
                if (n.Contains("adventure") || n.Contains("classic") || n == "start" || n == "play")
                {
                    if (!doomed.Contains(btn.gameObject)) doomed.Add(btn.gameObject);
                }
            }

            foreach (var go in doomed)
            {
                if (go == null) continue;
                go.SetActive(false);
                foreach (var g in go.GetComponentsInChildren<Graphic>(true))
                {
                    if (g != null) g.raycastTarget = false;
                }
                Destroy(go);
            }
        }

        private void BuildMenuUi()
        {
            _root = new GameObject(RootName, typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(_canvas.transform, false);
            StretchCenter(_root);
            Canvas.ForceUpdateCanvases();
            if (_theme.coverCrop) ApplyCoverCrop(_root, 16f / 9f);

            var bg = CreateImage("Background", _root, stretch: true);
            bg.raycastTarget = false;
            var bgTex = _assets.LoadImage(_theme.assets.background);
            if (bgTex != null)
            {
                bg.sprite = SpriteFromTexture(bgTex);
                bg.color = Color.white;
                bg.preserveAspect = false;
            }
            else
            {
                bg.color = new Color(0.02f, 0.05f, 0.12f, 1f);
            }

            _logoImage = CreateImage(LogoName, _root, stretch: false);
            _logoImage.raycastTarget = false;
            _logoRt = _logoImage.rectTransform;
            _logoEnergized = SpriteFromTexture(_assets.LoadState(_theme.assets.logo, _theme.assets.logoEnergizedState)
                              ?? _assets.LoadImage(_theme.assets.logo));
            _logoGlitch = SpriteFromTexture(_assets.LoadState(_theme.assets.logo, _theme.assets.logoGlitchState)
                            ?? _assets.LoadImage(_theme.assets.logo));
            if (_logoEnergized != null)
            {
                _logoImage.sprite = _logoEnergized;
                _logoImage.color = Color.white;
                _logoImage.preserveAspect = true;
            }
            PlaceForge(_logoRt, _theme.layout.logo, baseSize: 256f);
            _logoBasePos = _logoRt.anchoredPosition;

            _start = CreateSpriteButton(StartButtonName, _root, _theme.assets.startButton,
                _theme.assets.startIdleState, _theme.assets.startHoverState,
                _theme.assets.startPressedState, _theme.assets.startDisabledState);
            PlaceForge(_start.GetComponent<RectTransform>(), _theme.layout.start, baseSize: 520f, height: 110f);

            _continue = CreateSpriteButton(ContinueButtonName, _root, _theme.assets.continueButton,
                _theme.assets.continueIdleState, _theme.assets.continueHoverState,
                _theme.assets.continuePressedState, _theme.assets.continueDisabledState);
            PlaceForge(_continue.GetComponent<RectTransform>(), _theme.layout.@continue, baseSize: 520f, height: 110f);
            ApplyContinueAvailability();

            _quit = CreateSpriteButton(QuitButtonName, _root, _theme.assets.quitButton,
                _theme.assets.quitIdleState, _theme.assets.quitHoverState,
                _theme.assets.quitPressedState, _theme.assets.quitDisabledState);
            PlaceForge(_quit.GetComponent<RectTransform>(), _theme.layout.quit, baseSize: 520f, height: 110f);

            // Corner icons live on the canvas (not the cover-cropped root) so tall phones
            // don't crop them when the 16:9 plate bleeds left/right.
            _settings = CreateSpriteButton(SettingsButtonName, _canvas.transform, _theme.assets.settingsIcon,
                _theme.assets.settingsIdleState, _theme.assets.settingsHoverState,
                _theme.assets.settingsPressedState, null);
            PlaceScreenSafeCorner(_settings.GetComponent<RectTransform>(), left: true, size: 96f);

            _help = CreateSpriteButton(HelpButtonName, _canvas.transform, _theme.assets.helpIcon,
                _theme.assets.helpIdleState, null, null, null);
            PlaceScreenSafeCorner(_help.GetComponent<RectTransform>(), left: false, size: 96f);
            // Help deferred for MVP.
            _help.gameObject.SetActive(false);

            CreateFooter();

            _settingsPanel = gameObject.GetComponent<ShellSettingsPanel>();
            if (_settingsPanel == null) _settingsPanel = gameObject.AddComponent<ShellSettingsPanel>();
            _settingsPanel.Build(_canvas.transform);
        }

        private void CreateFooter()
        {
            var go = new GameObject(FooterName);
            go.transform.SetParent(_root, false);
            var rt = go.AddComponent<RectTransform>();
            PlaceForge(rt, _theme.layout.footer, baseSize: 600f, height: 40f);
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = "Adventure Lens Games  2026";
            tmp.fontSize = 22;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.75f, 0.9f, 1f, 0.85f);
            tmp.raycastTarget = false;
#else
            var text = go.AddComponent<Text>();
            text.text = "Adventure Lens Games  2026";
            text.fontSize = 22;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.75f, 0.9f, 1f, 0.85f);
            text.raycastTarget = false;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#endif
        }

        private void ApplyContinueAvailability()
        {
            if (_continue == null) return;
            bool can = HasContinueSave;
            _continue.interactable = can;
            if (!can)
            {
                var disabled = SpriteFromTexture(_assets.LoadState(_theme.assets.continueButton, _theme.assets.continueDisabledState));
                var img = _continue.targetGraphic as Image;
                if (disabled != null && img != null) img.sprite = disabled;
            }
        }

        private void WireButtons()
        {
            if (_start != null)
            {
                _start.onClick.RemoveAllListeners();
                _start.onClick.AddListener(OnStart);
            }
            if (_continue != null)
            {
                _continue.onClick.RemoveAllListeners();
                _continue.onClick.AddListener(OnContinue);
            }
            if (_quit != null)
            {
                _quit.onClick.RemoveAllListeners();
                _quit.onClick.AddListener(OnQuit);
            }
            if (_settings != null)
            {
                _settings.onClick.RemoveAllListeners();
                _settings.onClick.AddListener(OnSettings);
            }
        }

        private void ApplyMusicPolicy()
        {
            var music = ShellMusicService.Ensure();
            music.SilenceForeignAudio();
            var clip = LoadTitleMusic();
            if (clip != null)
            {
                music.PlayMusicImmediate(clip, loop: true);
            }
            else
            {
                music.StopMusic();
            }
        }

        private AudioClip LoadTitleMusic()
        {
            if (!string.IsNullOrEmpty(_theme.musicPath))
            {
                var clip = LoadClipAtAssetPath(_theme.musicPath);
                if (clip != null) return clip;
            }

            // Resources fallbacks (device-safe).
            string[] resourceKeys =
            {
                _theme.musicResourcesFallback,
                "Audio/Cyberpunk_World_2_loop",
                "Audio/Music/Cyberpunk_World_2_loop"
            };
            foreach (var key in resourceKeys)
            {
                if (string.IsNullOrEmpty(key)) continue;
                var clip = Resources.Load<AudioClip>(key);
                if (clip != null) return clip;
            }
            return null;
        }

        private static AudioClip LoadClipAtAssetPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            try
            {
                var adb = System.Type.GetType("UnityEditor.AssetDatabase, UnityEditor");
                var method = adb?.GetMethod("LoadAssetAtPath", new[] { typeof(string), typeof(System.Type) });
                if (method != null)
                {
                    var clip = method.Invoke(null, new object[] { assetPath, typeof(AudioClip) }) as AudioClip;
                    if (clip != null) return clip;
                }
            }
            catch { /* ignore */ }

            // Strip Assets/Resources/ for Resources.Load
            const string prefix = "Assets/Resources/";
            if (assetPath.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
            {
                string key = assetPath.Substring(prefix.Length);
                int dot = key.LastIndexOf('.');
                if (dot > 0) key = key.Substring(0, dot);
                return Resources.Load<AudioClip>(key);
            }
            return null;
        }

        private IEnumerator LogoFlourishOnce()
        {
            var f = _theme.flourish ?? new MainMenuThemeConfig.MainMenuFlourish();
            float t0 = Time.unscaledTime;
            bool sfxDone = false, energizedDone = false, glitchDone = false, restoreDone = false;

            // Buttons stay live the entire time — flourish is non-blocking polish.
            while (!restoreDone)
            {
                float t = Time.unscaledTime - t0;
                if (!sfxDone && t >= f.sfxAtSec)
                {
                    sfxDone = true;
                    var sfx = _assets.LoadAudio(_theme.assets.shortCircuitSfx);
                    if (sfx != null) ShellMusicService.Ensure().PlaySfx(sfx, 1f);
                }
                if (!energizedDone && t >= f.energizedAtSec)
                {
                    energizedDone = true;
                    if (_logoImage != null && _logoEnergized != null) _logoImage.sprite = _logoEnergized;
                }
                if (!glitchDone && t >= f.glitchAtSec)
                {
                    glitchDone = true;
                    if (_logoImage != null && _logoGlitch != null) _logoImage.sprite = _logoGlitch;
                    StartCoroutine(ShakeLogo(f.shakeDurationSec, f.shakeIntensity));
                }
                if (!restoreDone && t >= f.restoreAtSec)
                {
                    restoreDone = true;
                    if (_logoImage != null && _logoEnergized != null) _logoImage.sprite = _logoEnergized;
                }
                yield return null;
            }
            GameStateService.Instance?.DisarmFadeRaycasts();
        }

        private IEnumerator ShakeLogo(float duration, float intensity)
        {
            if (_logoRt == null) yield break;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float damp = 1f - Mathf.Clamp01(t / duration);
                float ox = (Mathf.PerlinNoise(t * 40f, 0.1f) - 0.5f) * 2f * intensity * damp;
                float oy = (Mathf.PerlinNoise(0.3f, t * 40f) - 0.5f) * 2f * intensity * damp;
                _logoRt.anchoredPosition = _logoBasePos + new Vector2(ox, oy);
                yield return null;
            }
            _logoRt.anchoredPosition = _logoBasePos;
        }

        private void OnStart()
        {
            Debug.Log("[TitleMenuController] Start → World 1 intro, then the world map");
            Time.timeScale = 1f;
            GameStateService.Instance?.DisarmFadeRaycasts();
            GameFlowManager.Instance.StartNewGame();
        }

        private void OnContinue()
        {
            if (!HasContinueSave)
            {
                Debug.Log("[TitleMenuController] Continue ignored (no save)");
                return;
            }
            Debug.Log("[TitleMenuController] Continue → saved world map");
            GameStateService.Instance?.DisarmFadeRaycasts();
            GameFlowManager.Instance.ContinueSavedGame();
        }

        private void OnSettings()
        {
            GameStateService.Instance?.DisarmFadeRaycasts();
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

        private void LateUpdate()
        {
            if (_root != null && _theme != null && _theme.coverCrop)
            {
                ApplyCoverCrop(_root, 16f / 9f);
            }
            // Keep fade overlay disarmed while Title is live.
            if (Time.frameCount % 30 == 0)
            {
                GameStateService.Instance?.DisarmFadeRaycasts();
            }
        }

        private Button CreateSpriteButton(
            string name,
            Transform parent,
            string assetId,
            string idleState,
            string hoverState,
            string pressedState,
            string disabledState)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            img.raycastTarget = true;
            var idle = SpriteFromTexture(_assets.LoadState(assetId, idleState) ?? _assets.LoadImage(assetId));
            if (idle != null)
            {
                img.sprite = idle;
                img.color = Color.white;
                img.preserveAspect = true;
            }
            else
            {
                img.color = new Color(0.08f, 0.45f, 0.55f, 0.95f);
            }

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.SpriteSwap;
            var state = new SpriteState
            {
                highlightedSprite = SpriteFromTexture(_assets.LoadState(assetId, hoverState)),
                pressedSprite = SpriteFromTexture(_assets.LoadState(assetId, pressedState)),
                disabledSprite = SpriteFromTexture(_assets.LoadState(assetId, disabledState))
            };
            btn.spriteState = state;
            return btn;
        }

        private static Image CreateImage(string name, Transform parent, bool stretch)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            if (stretch) StretchFull(rt);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Forge storyboard y is top-origin; Unity UI y is bottom-origin.
        /// </summary>
        private static void PlaceForge(RectTransform rt, MainMenuThemeConfig.NormPose pose, float baseSize, float height = -1f)
        {
            if (rt == null || pose == null) return;
            float w = baseSize * Mathf.Max(0.1f, pose.scale);
            float h = height > 0f ? height * Mathf.Max(0.1f, pose.scale) : w;
            // Logo scale 2.4 on 256 → ~614; buttons scale 1 on 520×110.
            rt.anchorMin = rt.anchorMax = new Vector2(pose.x, 1f - pose.y);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = Vector2.zero;
        }

        private static void PlaceScreenSafeCorner(RectTransform rt, bool left, float size)
        {
            if (rt == null) return;
            float inset = 48f;
            if (left)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(inset, -inset);
            }
            else
            {
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-inset, -inset);
            }
            rt.sizeDelta = new Vector2(size, size);
        }

        private static void ApplyCoverCrop(RectTransform root, float aspect)
        {
            var parent = root.parent as RectTransform;
            if (parent == null) return;
            Canvas.ForceUpdateCanvases();
            float pw = parent.rect.width;
            float ph = parent.rect.height;
            if (pw < 2f || ph < 2f)
            {
                StretchFull(root);
                return;
            }

            float parentAspect = pw / ph;
            Vector2 size = parentAspect > aspect
                ? new Vector2(pw, pw / aspect)
                : new Vector2(ph * aspect, ph);

            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = size;
            root.anchoredPosition = Vector2.zero;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchCenter(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1920, 1080);
            rt.anchoredPosition = Vector2.zero;
        }

        private static Sprite SpriteFromTexture(Texture2D tex)
        {
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
