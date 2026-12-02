using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using NeonRecall.Game.Modes;
using NeonRecall.IndieForge;
using NeonRecall.Shell;

namespace NeonRecall.UI
{
    /// <summary>
    /// Wrist-tablet Results menu. Assets come from Results theme / results-theme.json.
    /// Victory: NEXT + TITLE. Defeat: RETRY + TITLE. Live SCORE/HP TMP. One label per role.
    /// </summary>
    public class ResultsController : MonoBehaviour
    {
        public const string OutcomeTitleName = "OutcomeTitle";
        public const string ScoreLabelName = "ScoreText";
        public const string HpLabelName = "HPText";
        public const string NextButtonName = "NextButton";
        public const string RetryButtonName = "RetryButton";
        public const string TitleButtonName = "TitleButton";
        public const string ScreenPanelName = "ScreenPanel";

        private static readonly Color CyanText = new Color(0.45f, 1f, 1f, 1f);
        private static readonly Color GreenHp = new Color(0.35f, 0.95f, 0.45f, 1f);
        private static readonly Color YellowHp = new Color(1f, 0.85f, 0.25f, 1f);
        private static readonly Color ButtonFace = new Color(0.04f, 0.12f, 0.18f, 0.92f);
        private static readonly Color ButtonBorder = new Color(0.2f, 0.95f, 1f, 1f);

        [SerializeField] private float _fadeOverride = -1f;

        private ResultsThemeConfig _theme;
        private ResultsAssetLoader _assets;
        private CanvasGroup _fadeGroup;
        private RectTransform _tabletRoot;
        private RectTransform _screenPanel;
        private Image _tabletBg;
        private Image _outcomeImage;
        private TextMeshProUGUI _scoreText;
        private TextMeshProUGUI _hpText;
        private Button _primaryButton;
        private Button _titleButton;
        private bool _victory;
        private Canvas _canvas;

        private bool _built;

        private void Awake()
        {
            // Awake runs during LoadScene (including harness ticks on EditorApplication.update).
            // Start can be skipped if the player loop is paused — build UI here.
            BuildIfNeeded();
        }

        private void OnEnable()
        {
            BuildIfNeeded();
        }

        private void Start()
        {
            BuildIfNeeded();
            BeginFadeIfNeeded();
        }

        private void BuildIfNeeded()
        {
            if (_built) return;
            _built = true;

            Time.timeScale = 1f;

            // Only one live ResultsController may own the canvas UI.
            foreach (var other in Object.FindObjectsByType<ResultsController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (other != null && other != this)
                {
                    Debug.LogWarning("[ResultsController] Destroying duplicate instance on " + other.gameObject.name);
                    Destroy(other.gameObject);
                }
            }

            _theme = ResultsThemeConfig.ResolveFromDefinition();
            _assets = new ResultsAssetLoader();

            EnsureCanvasAndEventSystem(out _canvas);
            // SceneFadeCanvas (DDOL, sort 5000) must not eat clicks after the route fade.
            GameStateService.Instance?.DisarmFadeRaycasts();
            ClearLegacyScaffold(_canvas.transform);
            BuildTabletUi(_canvas);
            ApplyOutcome();
            WireButtons();
            ApplyMusicPolicy();
            BeginFadeIfNeeded();
        }

        private void BeginFadeIfNeeded()
        {
            if (_fadeGroup == null) return;
            // Always land fully visible — animated fade is cosmetic; dead clicks from alpha=0
            // coroutines that never tick under the editor harness are not worth it.
            _fadeGroup.alpha = 1f;
            _fadeGroup.interactable = true;
            _fadeGroup.blocksRaycasts = true;
            GameStateService.Instance?.DisarmFadeRaycasts();
        }

        private void EnsureCanvasAndEventSystem(out Canvas canvas)
        {
            canvas = Object.FindFirstObjectByType<Canvas>();
            // Prefer the authored ResultsCanvas when present.
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (c != null && c.gameObject.name == "ResultsCanvas")
                {
                    canvas = c;
                    break;
                }
            }

            if (canvas == null)
            {
                var canvasObj = new GameObject("ResultsCanvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = canvasObj.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                canvasObj.AddComponent<GraphicRaycaster>();
            }
            else
            {
                var scaler = canvas.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920, 1080);
                    scaler.matchWidthOrHeight = 0.5f;
                }
                if (canvas.GetComponent<GraphicRaycaster>() == null)
                {
                    canvas.gameObject.AddComponent<GraphicRaycaster>();
                }
            }

            canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, 100);

            // Exactly one live EventSystem with a working input module.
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
                var module = keep.GetComponent<StandaloneInputModule>();
                if (module != null) module.enabled = true;
            }

            _fadeGroup = canvas.GetComponent<CanvasGroup>();
            if (_fadeGroup == null) _fadeGroup = canvas.gameObject.AddComponent<CanvasGroup>();
            _fadeGroup.alpha = 0f;
            _fadeGroup.interactable = true;
            _fadeGroup.blocksRaycasts = true;
        }

        private void ClearLegacyScaffold(Transform canvasRoot)
        {
            var doomed = new List<GameObject>();
            foreach (Transform child in canvasRoot)
            {
                string n = child.name;
                if (n == "Background" || n == "Title" || n == "Score" || n == "HP" ||
                    n == "TitleText" || n == "ScoreText" || n == "HPText" ||
                    n == "RetryButton" || n == "TitleButton" || n == "NextButton" ||
                    n == "PrimaryButton" || n == "TabletRoot" || n == OutcomeTitleName ||
                    n == ScreenPanelName)
                {
                    doomed.Add(child.gameObject);
                }
            }

            // Disable raycasts immediately — Destroy is end-of-frame and would otherwise
            // leave dead Title/Retry hits sitting above the new buttons for a frame+.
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

        private void BuildTabletUi(Canvas canvas)
        {
            _tabletRoot = new GameObject("TabletRoot", typeof(RectTransform)).GetComponent<RectTransform>();
            _tabletRoot.SetParent(canvas.transform, false);
            StretchCenter(_tabletRoot);
            Canvas.ForceUpdateCanvases();
            ApplyCoverCrop(_tabletRoot, 16f / 9f);

            _tabletBg = CreateImage("WristTablet", _tabletRoot, stretch: true);
            _tabletBg.raycastTarget = false;
            var wrist = _assets.LoadImage(_theme.assets.wristTablet);
            if (wrist != null)
            {
                _tabletBg.sprite = SpriteFromTexture(wrist);
                _tabletBg.color = Color.white;
                _tabletBg.preserveAspect = false;
            }
            else
            {
                _tabletBg.color = new Color(0.05f, 0.08f, 0.14f, 1f);
            }

            // One content container for title + SCORE + HP + buttons. Rotated to match
            // the wrist-tablet glass (top edge rises toward the right / CCW).
            _screenPanel = new GameObject(ScreenPanelName, typeof(RectTransform)).GetComponent<RectTransform>();
            _screenPanel.SetParent(_tabletRoot, false);
            _screenPanel.anchorMin = _screenPanel.anchorMax = new Vector2(0.5f, 0.5f);
            _screenPanel.pivot = new Vector2(0.5f, 0.5f);
            LayoutScreenPanel();

            _outcomeImage = CreateImage(OutcomeTitleName, _screenPanel, stretch: false);
            _outcomeImage.raycastTarget = false;
            var titleRt = _outcomeImage.rectTransform;
            titleRt.anchorMin = titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -10f);
            titleRt.localEulerAngles = Vector3.zero;

            // Vertical rhythm inside the glass: title → score → hp → buttons.
            _scoreText = CreateTmp(ScoreLabelName, _screenPanel, 52);
            _scoreText.color = CyanText;
            _scoreText.fontStyle = FontStyles.Bold;
            _scoreText.rectTransform.localEulerAngles = Vector3.zero;

            _hpText = CreateTmp(HpLabelName, _screenPanel, 50);
            _hpText.color = GreenHp;
            _hpText.fontStyle = FontStyles.Bold;
            _hpText.rectTransform.localEulerAngles = Vector3.zero;

            _primaryButton = CreateCleanButton("PrimaryButton", _screenPanel, "NEXT");
            _titleButton = CreateCleanButton(TitleButtonName, _screenPanel, "TITLE");
            LayoutContent();
        }

        /// <summary>
        /// Tablet glass tilt from wrist-art screen corners (top-left lower, top-right higher → CCW).
        /// Measured ≈ +6.65° on Results Screen - Wrist Tablet; use +6.7 to match the bezel.
        /// </summary>
        public const float ScreenTiltZ = 6.7f;

        /// <summary>
        /// Inner-screen padding so VICTORY / MISSION FAILED stay inside the bezel.
        /// </summary>
        private const float TitleWidthPad = 0.72f;

        private void LayoutScreenPanel()
        {
            if (_screenPanel == null || _tabletRoot == null) return;
            float tw = _tabletRoot.rect.width > 1f ? _tabletRoot.rect.width : 1920f;
            float th = _tabletRoot.rect.height > 1f ? _tabletRoot.rect.height : 1080f;
            // Glass rect of the wrist art (fraction of the 16:9 plate).
            float glassW = tw * 0.38f;
            float glassH = th * 0.48f;
            // Under tall cover-crop the plate is wider than the canvas — clamp so the
            // content container tracks the *visible* screen area, not off-screen bezel.
            var parent = _tabletRoot.parent as RectTransform;
            float pw = parent != null && parent.rect.width > 1f ? parent.rect.width : tw;
            float ph = parent != null && parent.rect.height > 1f ? parent.rect.height : th;
            float panelW = Mathf.Min(glassW, pw * 0.70f);
            float panelH = Mathf.Min(glassH, ph * 0.40f);
            _screenPanel.sizeDelta = new Vector2(panelW, panelH);
            _screenPanel.anchoredPosition = new Vector2(tw * 0.035f, th * 0.055f);
            _screenPanel.localEulerAngles = new Vector3(0f, 0f, ScreenTiltZ);
        }

        private void LayoutContent()
        {
            if (_screenPanel == null) return;
            LayoutTitle();
            LayoutStatsColumn();
            LayoutButtonRow();
        }

        private void LayoutTitle()
        {
            if (_outcomeImage == null || _screenPanel == null) return;
            var titleRt = _outcomeImage.rectTransform;
            titleRt.anchorMin = titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -10f);
            titleRt.localEulerAngles = Vector3.zero;

            float panelW = Mathf.Max(120f, _screenPanel.rect.width);
            float panelH = Mathf.Max(120f, _screenPanel.rect.height);
            float maxW = panelW * TitleWidthPad;
            float maxH = panelH * 0.34f;

            var sprite = _outcomeImage.sprite;
            if (sprite != null && sprite.texture != null)
            {
                float tw = Mathf.Max(1f, sprite.rect.width);
                float th = Mathf.Max(1f, sprite.rect.height);
                float scale = Mathf.Min(maxW / tw, maxH / th);
                titleRt.sizeDelta = new Vector2(tw * scale, th * scale);
            }
            else
            {
                titleRt.sizeDelta = new Vector2(maxW, Mathf.Min(maxH, maxW * 0.35f));
            }
            _outcomeImage.preserveAspect = true;
        }

        private void LayoutStatsColumn()
        {
            if (_scoreText == null || _hpText == null || _screenPanel == null) return;
            float panelH = Mathf.Max(120f, _screenPanel.rect.height);
            float lineH = Mathf.Clamp(panelH * 0.11f, 48f, 72f);
            // Keep SCORE / HP between title and buttons, inside padded column.
            PlaceInScreenColumn(_scoreText.rectTransform, yNorm: 0.52f, height: lineH);
            PlaceInScreenColumn(_hpText.rectTransform, yNorm: 0.38f, height: lineH);
            _scoreText.rectTransform.localEulerAngles = Vector3.zero;
            _hpText.rectTransform.localEulerAngles = Vector3.zero;
            float font = Mathf.Clamp(panelH * 0.085f, 36f, 56f);
            _scoreText.fontSize = font;
            _hpText.fontSize = font;
        }

        private void LayoutButtonRow()
        {
            if (_primaryButton == null || _titleButton == null || _screenPanel == null) return;
            float panelW = Mathf.Max(200f, _screenPanel.rect.width);
            float panelH = Mathf.Max(200f, _screenPanel.rect.height);
            float btnW = Mathf.Clamp(panelW * 0.40f, 150f, 230f);
            float btnH = Mathf.Clamp(btnW * 0.40f, 56f, 88f);
            float gap = Mathf.Clamp(panelW * 0.05f, 14f, 32f);
            // Shared baseline near the bottom of the glass — clear of HP.
            float y = -panelH * 0.32f;

            var left = _primaryButton.GetComponent<RectTransform>();
            var right = _titleButton.GetComponent<RectTransform>();
            left.anchorMin = left.anchorMax = new Vector2(0.5f, 0.5f);
            right.anchorMin = right.anchorMax = new Vector2(0.5f, 0.5f);
            left.pivot = right.pivot = new Vector2(0.5f, 0.5f);
            left.sizeDelta = right.sizeDelta = new Vector2(btnW, btnH);
            left.anchoredPosition = new Vector2(-(btnW + gap) * 0.5f, y);
            right.anchoredPosition = new Vector2(+(btnW + gap) * 0.5f, y);
            // Local zero — share ScreenPanel tilt with title/SCORE/HP.
            left.localEulerAngles = Vector3.zero;
            right.localEulerAngles = Vector3.zero;
            left.SetAsLastSibling();
            right.SetAsLastSibling();
        }

        private static void PlaceInScreenColumn(RectTransform rt, float yNorm, float height)
        {
            rt.anchorMin = new Vector2(0.08f, yNorm);
            rt.anchorMax = new Vector2(0.92f, yNorm);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, height);
        }

        private void ApplyOutcome()
        {
            var flow = GameFlowManager.Instance;
            _victory = flow != null && flow.LastBattleWon == true;

            string titleId = _victory ? _theme.assets.victoryTitle : _theme.assets.missionFailedTitle;
            var titleTex = _assets.LoadImage(titleId);
            if (titleTex != null && _outcomeImage != null)
            {
                _outcomeImage.sprite = SpriteFromTexture(titleTex);
                _outcomeImage.color = Color.white;
            }

            LayoutContent();

            int score = flow != null ? flow.Score : 0;
            int hp = flow != null ? flow.PlayerHP : 0;
            int maxHp = flow != null ? flow.PlayerMaxHP : 100;
            if (_scoreText != null) _scoreText.text = $"SCORE {score}";
            if (_hpText != null)
            {
                _hpText.text = $"HP {hp} / {maxHp}";
                _hpText.color = hp > maxHp * 0.5f ? GreenHp : YellowHp;
            }

            if (NeonRecall.Title.NeonRecallLifeReport.TryTake(out var life))
            {
                ShowHearts(life);
                hp = life.Points;
                maxHp = life.MaxPoints;
            }

            if (_victory)
            {
                _primaryButton.gameObject.name = NextButtonName;
                SetButtonLabel(_primaryButton, "NEXT");
            }
            else
            {
                _primaryButton.gameObject.name = RetryButtonName;
                SetButtonLabel(_primaryButton, "RETRY");
            }
            SetButtonLabel(_titleButton, "TITLE");

            DestroyDuplicateRoleLabels(_canvas != null ? _canvas.transform : transform.root);
            Debug.Log($"[ResultsController] {(_victory ? "VICTORY" : "MISSION FAILED")} score={score} hp={hp}/{maxHp}");
        }

        /// <summary>Step 3: the Adventure battle's real hearts replace the stale "HP x / y" text.</summary>
        private void ShowHearts(NeonRecall.Title.LifeSnapshot life)
        {
            if (_hpText == null) return;
            var hearts = NeonRecall.Title.HeartsDisplay.Create(_hpText.transform.parent, 44f, 6f);
            hearts.gameObject.name = "ResultsHearts";
            hearts.ShowSnapshot(life);
            hearts.PlaceLike(_hpText.rectTransform);
            _hpText.gameObject.SetActive(false);
        }

        private void WireButtons()
        {
            var flow = GameFlowManager.Instance;
            if (flow == null)
            {
                Debug.LogError("[ResultsController] GameFlowManager missing");
                return;
            }

            _primaryButton.onClick.RemoveAllListeners();
            if (_victory)
            {
                _primaryButton.onClick.AddListener(() =>
                {
                    Debug.Log("[ResultsController] NEXT → world map");
                    Time.timeScale = 1f;
                    GameStateService.Instance?.DisarmFadeRaycasts();
                    flow.ReturnToMap();
                });
            }
            else
            {
                _primaryButton.onClick.AddListener(() =>
                {
                    Debug.Log("[ResultsController] RETRY → Battle");
                    Time.timeScale = 1f;
                    GameStateService.Instance?.DisarmFadeRaycasts();
                    flow.RetryAdventure();
                });
            }

            _titleButton.onClick.RemoveAllListeners();
            _titleButton.onClick.AddListener(() =>
            {
                Debug.Log("[ResultsController] TITLE → Title");
                Time.timeScale = 1f;
                GameStateService.Instance?.DisarmFadeRaycasts();
                flow.ReturnToTitle();
            });
        }

        private void ApplyMusicPolicy()
        {
            var music = ShellMusicService.Ensure();
            music.StopMusic();
            music.SilenceForeignAudio();
        }

        private IEnumerator FadeIn()
        {
            float dur = _fadeOverride >= 0f ? _fadeOverride : Mathf.Max(0.05f, _theme.fadeInSeconds);
            float t = 0f;
            if (_fadeGroup != null)
            {
                _fadeGroup.alpha = 0f;
                _fadeGroup.interactable = true;
                _fadeGroup.blocksRaycasts = true;
            }
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                if (_fadeGroup != null) _fadeGroup.alpha = Mathf.Clamp01(t / dur);
                yield return null;
            }
            if (_fadeGroup != null)
            {
                _fadeGroup.alpha = 1f;
                _fadeGroup.interactable = true;
                _fadeGroup.blocksRaycasts = true;
            }
            // Re-assert fade overlay cannot steal clicks after our menu is live.
            GameStateService.Instance?.DisarmFadeRaycasts();
        }

        private void LateUpdate()
        {
            if (_tabletRoot != null) ApplyCoverCrop(_tabletRoot, 16f / 9f);
            // Re-track glass rect under cover-crop and keep title clamped inside the bezel.
            LayoutScreenPanel();
            LayoutContent();
        }

        private static Button CreateCleanButton(string name, Transform parent, string label)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(220f, 92f);

            // Border plate
            var border = go.AddComponent<Image>();
            border.color = ButtonBorder;
            border.raycastTarget = true;

            var faceGo = new GameObject("Face");
            faceGo.transform.SetParent(go.transform, false);
            var faceRt = faceGo.AddComponent<RectTransform>();
            StretchFull(faceRt);
            faceRt.offsetMin = new Vector2(3f, 3f);
            faceRt.offsetMax = new Vector2(-3f, -3f);
            var face = faceGo.AddComponent<Image>();
            face.color = ButtonFace;
            face.raycastTarget = false;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = border;
            btn.transition = Selectable.Transition.ColorTint;
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.55f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.15f, 0.7f, 0.85f, 1f);
            btn.colors = colors;

            var tmp = CreateTmp("Label", go.transform, 42);
            StretchFull(tmp.rectTransform);
            tmp.raycastTarget = false;
            tmp.text = label;
            tmp.color = CyanText;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;

            return btn;
        }

        private static void SetButtonLabel(Button button, string text)
        {
            if (button == null) return;
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
            {
                label.text = text;
                label.color = CyanText;
                label.fontStyle = FontStyles.Bold;
                label.fontSize = 42;
                label.raycastTarget = false;
            }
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

        private static TextMeshProUGUI CreateTmp(string name, Transform parent, float fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            var font = Resources.Load<TMP_FontAsset>("Fonts/LegacyRuntime SDF");
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static void ApplyCoverCrop(RectTransform tablet, float aspect)
        {
            var parent = tablet.parent as RectTransform;
            if (parent == null) return;
            Canvas.ForceUpdateCanvases();
            float pw = parent.rect.width;
            float ph = parent.rect.height;
            if (pw < 2f || ph < 2f)
            {
                tablet.anchorMin = Vector2.zero;
                tablet.anchorMax = Vector2.one;
                tablet.offsetMin = Vector2.zero;
                tablet.offsetMax = Vector2.zero;
                return;
            }

            float parentAspect = pw / ph;
            Vector2 size = parentAspect > aspect
                ? new Vector2(pw, pw / aspect)
                : new Vector2(ph * aspect, ph);

            tablet.anchorMin = tablet.anchorMax = new Vector2(0.5f, 0.5f);
            tablet.pivot = new Vector2(0.5f, 0.5f);
            tablet.sizeDelta = size;
            tablet.anchoredPosition = Vector2.zero;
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
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void DestroyDuplicateRoleLabels(Transform root)
        {
            if (root == null) return;
            var seen = new HashSet<string>();
            foreach (var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (tmp == null || tmp.gameObject.name == "Label") continue;
                string role = tmp.gameObject.name.Replace("Text", "").Replace("Label", "").ToLowerInvariant();
                if (role != "score" && role != "hp" && role != "title" && role != "outcometitle") continue;
                if (!seen.Add(role))
                {
                    Debug.Log($"[ResultsController] Removing duplicate role label {tmp.gameObject.name}");
                    Object.Destroy(tmp.gameObject);
                }
            }
        }

        // --- Test hooks ---
        public bool IsVictoryVariant => _victory;
        public TextMeshProUGUI ScoreText => _scoreText;
        public TextMeshProUGUI HpText => _hpText;
        public Button PrimaryButton => _primaryButton;
        public Button TitleButton => _titleButton;
        public Image OutcomeImage => _outcomeImage;
        public RectTransform ScreenPanel => _screenPanel;
    }
}
