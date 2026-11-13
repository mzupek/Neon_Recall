using UnityEngine;
using UnityEngine.UI;
using NeonRecall.Game.Modes;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.Shell
{
    /// <summary>
    /// Settings overlay with music/SFX volume sliders and Classic Arcade entry.
    /// Classic mode itself is untouched — this only routes to LoadClassicMode.
    /// </summary>
    public class ShellSettingsPanel : MonoBehaviour
    {
        public const string ClassicButtonName = "ClassicArcadeButton";

        private GameObject _root;
        private Slider _musicSlider;
        private Slider _sfxSlider;
        private Button _classicButton;

        public bool IsOpen => _root != null && _root.activeSelf;
        public Button ClassicButton => _classicButton;

        public void Build(Transform parent)
        {
            // Rebuild cleanly if called again (Title rebuild).
            if (_root != null)
            {
                Destroy(_root);
                _root = null;
            }

            _root = new GameObject("SettingsPanel");
            _root.transform.SetParent(parent, false);
            var rt = _root.AddComponent<RectTransform>();
            Stretch(rt);

            var dim = _root.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.72f);

            var card = new GameObject("Card");
            card.transform.SetParent(_root.transform, false);
            var cardRt = card.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(520, 380);
            card.AddComponent<Image>().color = new Color(0.08f, 0.12f, 0.18f, 0.96f);

            CreateTitle(card.transform, "SETTINGS");
            _musicSlider = CreateVolumeRow(card.transform, "Music", new Vector2(0, 70), AudioVolumeService.MusicVolume, v =>
            {
                AudioVolumeService.SetMusicVolume(v);
            });
            _sfxSlider = CreateVolumeRow(card.transform, "SFX", new Vector2(0, 0), AudioVolumeService.SfxVolume, v =>
            {
                AudioVolumeService.SetSfxVolume(v);
            });

            _classicButton = CreateButton(card.transform, ClassicButtonName, "CLASSIC ARCADE", new Vector2(0, -80), OnClassic);
            CreateButton(card.transform, "BackButton", "BACK", new Vector2(0, -150), Close);
            _root.SetActive(false);
        }

        private void OnClassic()
        {
            Debug.Log("[ShellSettingsPanel] Classic Arcade → Gameplay");
            Close();
            GameStateService.Instance?.DisarmFadeRaycasts();
            GameFlowManager.Instance.LoadClassicMode();
        }

        public void Open()
        {
            AudioVolumeService.EnsureLoaded();
            if (_musicSlider != null) _musicSlider.SetValueWithoutNotify(AudioVolumeService.MusicVolume);
            if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(AudioVolumeService.SfxVolume);
            if (_root != null) _root.SetActive(true);
        }

        public void Close()
        {
            if (_root != null) _root.SetActive(false);
        }

        private Slider CreateVolumeRow(Transform parent, string label, Vector2 pos, float value, System.Action<float> onChanged)
        {
            var row = new GameObject(label + "Row");
            row.transform.SetParent(parent, false);
            var rt = row.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(440, 48);
            rt.anchoredPosition = pos;

            CreateUiText(row.transform, label, new Vector2(-160, 0), 200, 22);

            var sliderObj = new GameObject("Slider");
            sliderObj.transform.SetParent(row.transform, false);
            var srt = sliderObj.AddComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.5f, 0.5f);
            srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.sizeDelta = new Vector2(240, 24);
            srt.anchoredPosition = new Vector2(70, 0);

            var bg = new GameObject("Background");
            bg.transform.SetParent(sliderObj.transform, false);
            var bgRt = bg.AddComponent<RectTransform>();
            Stretch(bgRt);
            bg.AddComponent<Image>().color = new Color(0.2f, 0.2f, 0.25f);

            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderObj.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            Stretch(faRt);
            faRt.offsetMin = new Vector2(5, 0);
            faRt.offsetMax = new Vector2(-5, 0);

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fillRt = fill.AddComponent<RectTransform>();
            Stretch(fillRt);
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = new Color(0.2f, 0.85f, 1f);

            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderObj.transform, false);
            var haRt = handleArea.AddComponent<RectTransform>();
            Stretch(haRt);

            var handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            var hRt = handle.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(24, 28);
            handle.AddComponent<Image>().color = Color.white;

            var slider = sliderObj.AddComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = hRt;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            slider.onValueChanged.AddListener(v => onChanged(v));
            return slider;
        }

        private Button CreateButton(Transform parent, string name, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(200, 48);
            rt.anchoredPosition = pos;
            var img = obj.AddComponent<Image>();
            img.color = new Color(0.12f, 0.35f, 0.45f, 0.95f);
            var btn = obj.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            CreateUiText(obj.transform, label, Vector2.zero, 200, 22);
            return btn;
        }

        private void CreateTitle(Transform parent, string text)
        {
            CreateUiText(parent, text, new Vector2(0, 120), 400, 36);
        }

        private static void CreateUiText(Transform parent, string text, Vector2 pos, float width, float size)
        {
            var obj = new GameObject("Text_" + text);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, size + 12);
            rt.anchoredPosition = pos;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
#else
            var label = obj.AddComponent<Text>();
            label.text = text;
            label.fontSize = Mathf.RoundToInt(size);
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#endif
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
