using UnityEngine;
using UnityEngine.UI;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.Shell
{
    /// <summary>
    /// Runtime-built Adventure battle HUD: hero HP, 3-lock strip, round counter,
    /// WATCH / YOUR TURN / MISS callouts, and pause.
    /// </summary>
    public class ShellHud : MonoBehaviour
    {
        private Canvas _canvas;
        private RectTransform _safeArea;
        private Slider _hpSlider;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        private TMP_Text _hpLabel;
        private TMP_Text _roundLabel;
        private TMP_Text _calloutLabel;
#else
        private Text _hpLabel;
        private Text _roundLabel;
        private Text _calloutLabel;
#endif
        private CanvasGroup _rootGroup;
        private CanvasGroup _calloutGroup;
        private Button _pauseButton;
        private Coroutine _calloutRoutine;

        public Button PauseButton => _pauseButton;
        public CanvasGroup RootGroup => _rootGroup;

        public static ShellHud Create(Transform parent = null)
        {
            var go = new GameObject("ShellHud");
            if (parent != null) go.transform.SetParent(parent, false);
            var hud = go.AddComponent<ShellHud>();
            hud.Build();
            return hud;
        }

        public void Build()
        {
            EnsureCanvas();
            _rootGroup = gameObject.GetComponent<CanvasGroup>();
            if (_rootGroup == null) _rootGroup = gameObject.AddComponent<CanvasGroup>();
            CreateSafeArea();
            CreateHp();
            // Lock strip is owned by GateHack LockStripView (Forge housing + 3 indicators).
            CreateRoundCounter();
            CreateCallout();
            CreatePauseButton();
            SetHeroHp(100, 100);
            SetRound(1, 3);
            HideCalloutImmediate();
            SetVisible(false, immediate: true);
        }

        public void SetVisible(bool visible, bool immediate = false)
        {
            if (_rootGroup == null) return;
            if (immediate)
            {
                _rootGroup.alpha = visible ? 1f : 0f;
                _rootGroup.interactable = visible;
                _rootGroup.blocksRaycasts = visible;
                return;
            }
            StartCoroutine(FadeRoot(visible ? 1f : 0f, 0.35f, visible));
        }

        private System.Collections.IEnumerator FadeRoot(float target, float duration, bool interactable)
        {
            float start = _rootGroup.alpha;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                _rootGroup.alpha = Mathf.Lerp(start, target, t / duration);
                yield return null;
            }
            _rootGroup.alpha = target;
            _rootGroup.interactable = interactable;
            _rootGroup.blocksRaycasts = interactable;
        }

        private void EnsureCanvas()
        {
            // Always use the dedicated HUD canvas — never share Stage/BattleCanvas or
            // anchors collapse to a tiny center rect over the pad.
            _canvas = BattleLayerStack.EnsureOverlayCanvas("BattleCanvas_Hud", BattleLayerStack.Hud);
            transform.SetParent(_canvas.transform, false);
            var rt = gameObject.GetComponent<RectTransform>();
            if (rt == null) rt = gameObject.AddComponent<RectTransform>();
            BattleLayerStack.StretchFull(rt);
            BattleLayerStack.ApplyNestedCanvas(gameObject, BattleLayerStack.Hud);
        }

        private void CreateSafeArea()
        {
            var obj = new GameObject("SafeArea");
            obj.transform.SetParent(transform, false);
            _safeArea = obj.AddComponent<RectTransform>();
            _safeArea.anchorMin = Vector2.zero;
            _safeArea.anchorMax = Vector2.one;
            _safeArea.offsetMin = Vector2.zero;
            _safeArea.offsetMax = Vector2.zero;
            ApplySafeArea(_safeArea);
        }

        private static void ApplySafeArea(RectTransform rt)
        {
            var safe = Screen.safeArea;
            var min = safe.position;
            var max = safe.position + safe.size;
            min.x /= Mathf.Max(1, Screen.width);
            min.y /= Mathf.Max(1, Screen.height);
            max.x /= Mathf.Max(1, Screen.width);
            max.y /= Mathf.Max(1, Screen.height);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void CreateHp()
        {
            var box = new GameObject("HeroHP");
            box.transform.SetParent(_safeArea, false);
            var rt = box.AddComponent<RectTransform>();
            // Bottom-left near hero — clear of centered pad.
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(24f, 36f);
            rt.sizeDelta = new Vector2(280, 56);

            _hpLabel = CreateLabel(box.transform, "HPLabel", "HP 100/100", 22, TextAnchor.MiddleLeft);
            var labelRt = _hpLabel.rectTransform;
            labelRt.anchorMin = new Vector2(0, 0.5f);
            labelRt.anchorMax = new Vector2(1, 1);
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;

            var sliderObj = new GameObject("HPSlider");
            sliderObj.transform.SetParent(box.transform, false);
            var srt = sliderObj.AddComponent<RectTransform>();
            srt.anchorMin = new Vector2(0, 0);
            srt.anchorMax = new Vector2(1, 0.45f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            var bg = new GameObject("Background");
            bg.transform.SetParent(sliderObj.transform, false);
            var bgRt = bg.AddComponent<RectTransform>();
            Stretch(bgRt);
            bg.AddComponent<Image>().color = new Color(0.15f, 0.15f, 0.15f, 0.9f);

            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderObj.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            Stretch(faRt);

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fillRt = fill.AddComponent<RectTransform>();
            Stretch(fillRt);
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = new Color(0.2f, 0.95f, 0.45f, 1f);

            _hpSlider = sliderObj.AddComponent<Slider>();
            _hpSlider.minValue = 0f;
            _hpSlider.maxValue = 1f;
            _hpSlider.value = 1f;
            _hpSlider.fillRect = fillRt;
            _hpSlider.targetGraphic = fillImg;
            _hpSlider.interactable = false;
        }

        private void CreateRoundCounter()
        {
            var obj = new GameObject("RoundCounter");
            obj.transform.SetParent(_safeArea, false);
            var rt = obj.AddComponent<RectTransform>();
            // Top-center, just above the lock strip — never over the pad.
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -18f);
            rt.sizeDelta = new Vector2(320, 36);
            _roundLabel = CreateLabel(obj.transform, "RoundLabel", "LOCK 1/3", 26, TextAnchor.MiddleCenter);
            Stretch(_roundLabel.rectTransform);
        }

        private void CreateCallout()
        {
            var obj = new GameObject("Callout");
            obj.transform.SetParent(_safeArea, false);
            var rt = obj.AddComponent<RectTransform>();
            // High under LOCK strip — clear of pad buttons.
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(900, 100);
            rt.anchoredPosition = new Vector2(0f, -160f);
            _calloutGroup = obj.AddComponent<CanvasGroup>();
            _calloutGroup.alpha = 0f;
            _calloutLabel = CreateLabel(obj.transform, "CalloutLabel", "WATCH", 72, TextAnchor.MiddleCenter);
            Stretch(_calloutLabel.rectTransform);
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            _calloutLabel.fontStyle = FontStyles.Bold;
#else
            _calloutLabel.fontStyle = FontStyle.Bold;
#endif
            _calloutLabel.color = new Color(0f, 1f, 1f);
        }

        private void CreatePauseButton()
        {
            var obj = new GameObject("PauseButton");
            obj.transform.SetParent(_safeArea, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-24, -24);
            rt.sizeDelta = new Vector2(64, 64);

            var img = obj.AddComponent<Image>();
            img.color = new Color(0f, 0.85f, 0.95f, 0.55f);
            _pauseButton = obj.AddComponent<Button>();
            _pauseButton.targetGraphic = img;

            var label = CreateLabel(obj.transform, "Label", "||", 28, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            label.color = Color.white;
        }

        private NeonRecall.Title.HeartsDisplay _hearts;

        /// <summary>The hearts row that replaced the HP number (null until ShowHearts).</summary>
        public NeonRecall.Title.HeartsDisplay Hearts => _hearts;

        /// <summary>Step 3: show the shared life as hearts in the hero box instead of "HP x/y" and the bar.</summary>
        public NeonRecall.Title.HeartsDisplay ShowHearts(AdventureLens.Core.Life.IPlayerLife life)
        {
            if (life == null) return null;
            var box = _hpSlider != null ? _hpSlider.transform.parent : (_hpLabel != null ? _hpLabel.transform.parent : null);
            if (box == null) return null;
            if (_hpLabel != null) _hpLabel.gameObject.SetActive(false);
            if (_hpSlider != null) _hpSlider.gameObject.SetActive(false);
            if (_hearts == null) _hearts = NeonRecall.Title.HeartsDisplay.Create(box, 34f, 4f);
            _hearts.Bind(life);
            return _hearts;
        }

        private RectTransform _droneBar;
        private Image _droneFill;

        /// <summary>SW10: Gate hack drone bar, a visual of hack progress only (1 = full, 0 = hacked). Hidden with a negative value.</summary>
        public void SetDroneHp(float fraction)
        {
            if (fraction < 0f)
            {
                if (_droneBar != null) _droneBar.gameObject.SetActive(false);
                return;
            }

            if (_droneBar == null)
            {
                var obj = new GameObject("DroneHP");
                obj.transform.SetParent(_safeArea != null ? _safeArea : transform, false);
                _droneBar = obj.AddComponent<RectTransform>();
                _droneBar.anchorMin = _droneBar.anchorMax = new Vector2(0.5f, 1f);
                _droneBar.pivot = new Vector2(0.5f, 1f);
                _droneBar.anchoredPosition = new Vector2(0f, -60f);
                _droneBar.sizeDelta = new Vector2(420f, 18f);
                obj.AddComponent<Image>().color = new Color(0.15f, 0.15f, 0.15f, 0.9f);
                var fill = new GameObject("Fill");
                fill.transform.SetParent(obj.transform, false);
                var frt = fill.AddComponent<RectTransform>();
                frt.anchorMin = Vector2.zero;
                frt.anchorMax = Vector2.one;
                frt.offsetMin = frt.offsetMax = Vector2.zero;
                frt.pivot = new Vector2(0f, 0.5f);
                _droneFill = fill.AddComponent<Image>();
                _droneFill.color = new Color(0.95f, 0.25f, 0.3f, 1f);
            }

            _droneBar.gameObject.SetActive(true);
            var rt = _droneFill.rectTransform;
            rt.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
        }

        public float DroneHpShown => _droneFill != null && _droneBar.gameObject.activeSelf ? _droneFill.rectTransform.anchorMax.x : -1f;

        public void SetHeroHp(int current, int max)
        {
            max = Mathf.Max(1, max);
            current = Mathf.Clamp(current, 0, max);
            if (_hpSlider != null) _hpSlider.value = (float)current / max;
            if (_hpLabel != null) _hpLabel.text = $"HP {current}/{max}";
        }

        public void SetLocksOpened(int opened)
        {
            // Lock visuals live on LockStripView; kept for API compatibility.
        }

        public void SetRound(int current, int max)
        {
            if (_roundLabel != null)
            {
                _roundLabel.text = $"LOCK {Mathf.Max(1, current)}/{Mathf.Max(1, max)}";
            }
        }

        /// <summary>
        /// Show a callout. Persistent callouts (YOUR TURN / WATCH) stay until Hide/replaced.
        /// Flash callouts (MISS / UNLOCKED) auto-fade.
        /// </summary>
        public void ShowCallout(string text, bool persistent = false)
        {
            if (_calloutLabel == null || _calloutGroup == null) return;
            _calloutLabel.text = text;
            if (_calloutRoutine != null) StopCoroutine(_calloutRoutine);
            if (persistent)
            {
                _calloutGroup.alpha = 1f;
                _calloutRoutine = null;
            }
            else
            {
                _calloutRoutine = StartCoroutine(FadeCallout());
            }
        }

        public void HideCalloutImmediate()
        {
            if (_calloutRoutine != null)
            {
                StopCoroutine(_calloutRoutine);
                _calloutRoutine = null;
            }
            if (_calloutGroup != null) _calloutGroup.alpha = 0f;
        }

        private System.Collections.IEnumerator FadeCallout()
        {
            float t = 0f;
            while (t < 0.2f)
            {
                t += Time.unscaledDeltaTime;
                _calloutGroup.alpha = t / 0.2f;
                yield return null;
            }
            _calloutGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(0.9f);
            t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                _calloutGroup.alpha = 1f - (t / 0.35f);
                yield return null;
            }
            _calloutGroup.alpha = 0f;
            _calloutRoutine = null;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

#if TMP_PRESENT || UNITY_TEXTMESHPRO
        private static TMP_Text CreateLabel(Transform parent, string name, string text, float size, TextAnchor anchor)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();
            var tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = ToTmp(anchor);
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static TextAlignmentOptions ToTmp(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                default: return TextAlignmentOptions.Center;
            }
        }
#else
        private static Text CreateLabel(Transform parent, string name, string text, float size, TextAnchor anchor)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();
            var label = obj.AddComponent<Text>();
            label.text = text;
            label.fontSize = Mathf.RoundToInt(size);
            label.alignment = anchor;
            label.color = Color.white;
            label.raycastTarget = false;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return label;
        }
#endif
    }
}
