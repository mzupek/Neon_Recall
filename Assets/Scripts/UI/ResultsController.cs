using System.Collections;
using System.Collections.Generic;
using UnityEngine;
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

        [SerializeField] private float _fadeOverride = -1f;

        private ResultsThemeConfig _theme;
        private ResultsAssetLoader _assets;
        private CanvasGroup _fadeGroup;
        private RectTransform _tabletRoot;
        private Image _tabletBg;
        private Image _outcomeImage;
        private TextMeshProUGUI _scoreText;
        private TextMeshProUGUI _hpText;
        private Button _primaryButton;
        private Button _titleButton;
        private bool _victory;

        private void Start()
        {
            _theme = ResultsThemeConfig.ResolveFromDefinition();
            _assets = new ResultsAssetLoader();

            EnsureCanvasAndEventSystem(out Canvas canvas);
            ClearLegacyScaffold(canvas.transform);
            BuildTabletUi(canvas);
            ApplyOutcome();
            WireButtons();
            ApplyMusicPolicy();
            StartCoroutine(FadeIn());
        }

        private void EnsureCanvasAndEventSystem(out Canvas canvas)
        {
            canvas = Object.FindFirstObjectByType<Canvas>();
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
            }

            if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            _fadeGroup = canvas.GetComponent<CanvasGroup>();
            if (_fadeGroup == null) _fadeGroup = canvas.gameObject.AddComponent<CanvasGroup>();
            _fadeGroup.alpha = 0f;
            _fadeGroup.interactable = true;
            _fadeGroup.blocksRaycasts = true;
        }

        private void ClearLegacyScaffold(Transform canvasRoot)
        {
            // Remove old navy labels / duplicate role nodes so only one of each remains after rebuild.
            var doomed = new List<GameObject>();
            foreach (Transform child in canvasRoot)
            {
                string n = child.name;
                if (n == "Background" || n == "Title" || n == "Score" || n == "HP" ||
                    n == "TitleText" || n == "ScoreText" || n == "HPText" ||
                    n == "RetryButton" || n == "TitleButton" || n == "NextButton" ||
                    n == "TabletRoot" || n == OutcomeTitleName)
                {
                    doomed.Add(child.gameObject);
                }
            }

            foreach (var go in doomed)
            {
                Destroy(go);
            }
        }

        private void BuildTabletUi(Canvas canvas)
        {
            _tabletRoot = new GameObject("TabletRoot", typeof(RectTransform)).GetComponent<RectTransform>();
            _tabletRoot.SetParent(canvas.transform, false);
            StretchCenter(_tabletRoot);
            LayoutRebuilder.ForceRebuildLayoutImmediate(canvas.transform as RectTransform);
            ApplyCoverCrop(_tabletRoot, 16f / 9f);

            _tabletBg = CreateImage("WristTablet", _tabletRoot, stretch: true);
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

            // Forge layers sit on the 16:9 tablet; rotation ~352° matches device glass.
            float rot = -8f;

            _outcomeImage = CreateImage(OutcomeTitleName, _tabletRoot, stretch: false);
            PlaceNormalized(_outcomeImage.rectTransform, 0.504f, 0.343f, 583f, 163f, 1f, rot);

            _scoreText = CreateTmp(ScoreLabelName, _tabletRoot, 36);
            PlaceNormalized(_scoreText.rectTransform, 0.512f, 0.445f, 420f, 64f, 1f, rot);
            _scoreText.alignment = TextAlignmentOptions.Center;
            _scoreText.color = new Color(0.55f, 1f, 1f, 1f);
            _scoreText.fontStyle = FontStyles.Bold;

            _hpText = CreateTmp(HpLabelName, _tabletRoot, 34);
            PlaceNormalized(_hpText.rectTransform, 0.522f, 0.525f, 420f, 64f, 1f, rot);
            _hpText.alignment = TextAlignmentOptions.Center;
            _hpText.color = new Color(0.35f, 0.95f, 0.45f, 1f);
            _hpText.fontStyle = FontStyles.Bold;

            // Primary + Title buttons created per variant in ApplyOutcome (positions shared).
            _primaryButton = CreateImageButton("PrimaryButton", _tabletRoot);
            PlaceNormalized(_primaryButton.GetComponent<RectTransform>(), 0.46f, 0.635f, 268f, 113f, 0.7f, rot);

            _titleButton = CreateImageButton(TitleButtonName, _tabletRoot);
            PlaceNormalized(_titleButton.GetComponent<RectTransform>(), 0.615f, 0.60f, 268f, 113f, 0.7f, rot);
            ApplyButtonSprite(_titleButton, _theme.assets.titleButton, _theme.assets.titleButtonIdleState, "TITLE");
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
                _outcomeImage.preserveAspect = true;
                var rt = _outcomeImage.rectTransform;
                float w = titleTex.width;
                float h = titleTex.height;
                PlaceNormalized(rt, 0.504f, 0.343f, w, h, 1f, -8f);
            }

            int score = flow != null ? flow.Score : 0;
            int hp = flow != null ? flow.PlayerHP : 0;
            int maxHp = flow != null ? flow.PlayerMaxHP : 100;
            if (_scoreText != null) _scoreText.text = $"SCORE {score}";
            if (_hpText != null)
            {
                _hpText.text = $"HP {hp} / {maxHp}";
                _hpText.color = hp > maxHp * 0.5f
                    ? new Color(0.35f, 0.95f, 0.45f, 1f)
                    : new Color(1f, 0.85f, 0.25f, 1f);
            }

            if (_victory)
            {
                _primaryButton.gameObject.name = NextButtonName;
                ApplyButtonSprite(_primaryButton, _theme.assets.nextButton, _theme.assets.nextButtonIdleState, "NEXT");
            }
            else
            {
                _primaryButton.gameObject.name = RetryButtonName;
                ApplyButtonSprite(_primaryButton, _theme.assets.retryButton, _theme.assets.retryButtonIdleState, "RETRY");
            }

            // Enforce single label per role after rebuild.
            DestroyDuplicateRoleLabels(transform.root);
            Debug.Log($"[ResultsController] {( _victory ? "VICTORY" : "MISSION FAILED" )} score={score} hp={hp}/{maxHp}");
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
                // MVP: NEXT returns to Title (single-battle).
                _primaryButton.onClick.AddListener(() => flow.ReturnToTitle());
            }
            else
            {
                _primaryButton.onClick.AddListener(() => flow.RetryAdventure());
            }

            _titleButton.onClick.RemoveAllListeners();
            _titleButton.onClick.AddListener(() => flow.ReturnToTitle());
        }

        private void ApplyMusicPolicy()
        {
            var music = ShellMusicService.Ensure();
            // No Victory/Defeat beds in Forge audio library → silence. Never stack.
            music.StopMusic();
            music.SilenceForeignAudio();
        }

        private IEnumerator FadeIn()
        {
            float dur = _fadeOverride >= 0f ? _fadeOverride : Mathf.Max(0.05f, _theme.fadeInSeconds);
            float t = 0f;
            if (_fadeGroup != null) _fadeGroup.alpha = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                if (_fadeGroup != null) _fadeGroup.alpha = Mathf.Clamp01(t / dur);
                yield return null;
            }
            if (_fadeGroup != null) _fadeGroup.alpha = 1f;
        }

        private static void ApplyCoverCrop(RectTransform tablet, float aspect)
        {
            var parent = tablet.parent as RectTransform;
            if (parent == null) return;
            // Use canvas pixel rect; force rebuild first.
            Canvas.ForceUpdateCanvases();
            float pw = parent.rect.width;
            float ph = parent.rect.height;
            if (pw < 2f || ph < 2f)
            {
                // Fallback until first layout pass — stretch then fix next frame via sizeDelta.
                tablet.anchorMin = Vector2.zero;
                tablet.anchorMax = Vector2.one;
                tablet.offsetMin = Vector2.zero;
                tablet.offsetMax = Vector2.zero;
                return;
            }

            float parentAspect = pw / ph;
            Vector2 size;
            if (parentAspect > aspect)
            {
                // Wider than 16:9 — match width, crop top/bottom.
                size = new Vector2(pw, pw / aspect);
            }
            else
            {
                // Taller — match height, crop sides.
                size = new Vector2(ph * aspect, ph);
            }

            tablet.anchorMin = tablet.anchorMax = new Vector2(0.5f, 0.5f);
            tablet.pivot = new Vector2(0.5f, 0.5f);
            tablet.sizeDelta = size;
            tablet.anchoredPosition = Vector2.zero;
        }

        private void LateUpdate()
        {
            // Keep cover-crop correct when Game view aspect changes (tests / device).
            if (_tabletRoot != null) ApplyCoverCrop(_tabletRoot, 16f / 9f);
        }

        private void ApplyButtonSprite(Button button, string assetId, string idleStateId, string fallbackLabel)
        {
            var img = button.GetComponent<Image>();
            var tex = _assets.LoadState(assetId, idleStateId) ?? _assets.LoadImage(assetId);
            if (tex != null)
            {
                img.sprite = SpriteFromTexture(tex);
                img.color = Color.white;
                img.preserveAspect = true;
            }
            else
            {
                img.color = new Color(0.1f, 0.35f, 0.55f, 0.9f);
            }

            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (label == null)
            {
                label = CreateTmp("Label", button.transform, 28);
                StretchFull(label.rectTransform);
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
            }
            // Keep a TMP caption so nearly-transparent Forge buttons stay readable.
            label.text = fallbackLabel;
            label.color = Color.white;
            label.fontStyle = FontStyles.Bold;
        }

        private static Button CreateImageButton(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(268, 113);
            var img = go.AddComponent<Image>();
            img.raycastTarget = true;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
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

        private static void PlaceNormalized(RectTransform rt, float x, float y, float pixelW, float pixelH, float scale, float rotZ)
        {
            var parent = rt.parent as RectTransform;
            float refW = parent != null && parent.rect.width > 1f ? parent.rect.width : 1920f;
            float refH = parent != null && parent.rect.height > 1f ? parent.rect.height : 1080f;
            float sx = refW / 1920f;
            float sy = refH / 1080f;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(pixelW * scale * sx, pixelH * scale * sy);
            rt.anchoredPosition = new Vector2((x - 0.5f) * refW, (0.5f - y) * refH);
            rt.localEulerAngles = new Vector3(0f, 0f, rotZ);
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
                if (tmp == null) continue;
                string role = NormalizeRole(tmp.gameObject.name);
                if (role != "score" && role != "hp" && role != "title" && role != "outcometitle") continue;
                // Button labels named Label are fine to duplicate across buttons.
                if (tmp.gameObject.name == "Label") continue;
                if (!seen.Add(role))
                {
                    Debug.Log($"[ResultsController] Removing duplicate role label {tmp.gameObject.name}");
                    Object.Destroy(tmp.gameObject);
                }
            }
        }

        private static string NormalizeRole(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            name = name.Replace("Text", "").Replace("Label", "");
            return name.ToLowerInvariant();
        }

        // --- Test hooks ---
        public bool IsVictoryVariant => _victory;
        public TextMeshProUGUI ScoreText => _scoreText;
        public TextMeshProUGUI HpText => _hpText;
        public Button PrimaryButton => _primaryButton;
        public Button TitleButton => _titleButton;
        public Image OutcomeImage => _outcomeImage;
    }
}
