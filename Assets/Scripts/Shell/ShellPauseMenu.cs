using UnityEngine;
using UnityEngine.UI;
using NeonRecall.Game.Modes;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.Shell
{
    /// <summary>
    /// Pause overlay: Resume, Settings, Quit to Title. Freezes time while open.
    /// </summary>
    public class ShellPauseMenu : MonoBehaviour
    {
        private Canvas _canvas;
        private GameObject _root;
        private ShellSettingsPanel _settings;
        private bool _paused;
        private float _timeScaleBeforePause = 1f;

        public bool IsPaused => _paused;

        public static ShellPauseMenu Create()
        {
            var go = new GameObject("ShellPauseMenu");
            var menu = go.AddComponent<ShellPauseMenu>();
            menu.Build();
            return menu;
        }

        public void Build()
        {
            EnsureCanvas();
            _root = new GameObject("PauseRoot");
            _root.transform.SetParent(_canvas.transform, false);
            var rt = _root.AddComponent<RectTransform>();
            Stretch(rt);

            var dim = _root.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.65f);

            var card = new GameObject("Card");
            card.transform.SetParent(_root.transform, false);
            var cardRt = card.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(420, 360);
            card.AddComponent<Image>().color = new Color(0.07f, 0.1f, 0.16f, 0.98f);

            CreateTitle(card.transform, "PAUSED");
            CreateMenuButton(card.transform, "Resume", new Vector2(0, 60), Resume);
            CreateMenuButton(card.transform, "Settings", new Vector2(0, 0), OpenSettings);
            CreateMenuButton(card.transform, "Quit to Title", new Vector2(0, -60), QuitToTitle);

            _settings = _root.AddComponent<ShellSettingsPanel>();
            _settings.Build(_canvas.transform);

            _root.SetActive(false);
        }

        public void Toggle()
        {
            if (_paused) Resume();
            else Pause();
        }

        public void Pause()
        {
            if (_paused) return;
            _paused = true;
            _timeScaleBeforePause = Time.timeScale <= 0f ? 1f : Time.timeScale;
            Time.timeScale = 0f;
            GameStateService.Ensure().Pause();
            if (_root != null) _root.SetActive(true);
            if (_settings != null && _settings.IsOpen) _settings.Close();
            Debug.Log("[ShellPauseMenu] Paused");
        }

        public void Resume()
        {
            if (!_paused) return;
            _paused = false;
            if (_settings != null) _settings.Close();
            if (_root != null) _root.SetActive(false);
            GameStateService.Ensure().Resume();
            Time.timeScale = _timeScaleBeforePause <= 0f ? 1f : _timeScaleBeforePause;
            Debug.Log("[ShellPauseMenu] Resumed");
        }

        private void OpenSettings()
        {
            if (_settings != null) _settings.Open();
        }

        private void QuitToTitle()
        {
            Resume();
            GameFlowManager.Instance.ReturnToTitle();
        }

        private void EnsureCanvas()
        {
            var existing = GameObject.Find("BattleCanvas");
            if (existing != null) _canvas = existing.GetComponent<Canvas>();
            if (_canvas == null)
            {
                var obj = new GameObject("BattleCanvas");
                _canvas = obj.AddComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 200;
                obj.AddComponent<CanvasScaler>();
                obj.AddComponent<GraphicRaycaster>();
            }
            else
            {
                _canvas.sortingOrder = Mathf.Max(_canvas.sortingOrder, 100);
            }
        }

        private void CreateMenuButton(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var obj = new GameObject(label.Replace(" ", "") + "Button");
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(280, 52);
            rt.anchoredPosition = pos;
            var img = obj.AddComponent<Image>();
            img.color = new Color(0.1f, 0.4f, 0.5f, 0.95f);
            var btn = obj.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            CreateLabel(obj.transform, label);
        }

        private void CreateTitle(Transform parent, string text)
        {
            var obj = new GameObject("Title");
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(360, 48);
            rt.anchoredPosition = new Vector2(0, 130);
            CreateLabel(obj.transform, text, 36);
        }

        private static void CreateLabel(Transform parent, string text, float size = 24)
        {
            var obj = new GameObject("Label");
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            Stretch(rt);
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

        private void OnDestroy()
        {
            if (_paused)
            {
                Time.timeScale = 1f;
            }
        }
    }
}
