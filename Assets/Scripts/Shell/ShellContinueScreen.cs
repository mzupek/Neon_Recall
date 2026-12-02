using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using NeonRecall.Game.Modes;
using NeonRecall.Shell.Framework;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.Shell
{
    /// <summary>
    /// Adventure continue screen at 0 life: Continue (back to the world start, everything earned kept,
    /// hearts refilled) or Quit to map (Title until the world map exists). Unlimited, never paid, no timer:
    /// it waits for a tap, click or Enter. Placeholder look until Matt approves theme art.
    /// </summary>
    public class ShellContinueScreen : MonoBehaviour
    {
        public const string ContinueButtonName = "ContinueButton";
        public const string QuitButtonName = "QuitButton";

        private Canvas _canvas;
        private GameObject _root;
        private Button _continue;
        private Button _quit;
        private bool _chosen;

        public bool IsShowing => _root != null && _root.activeSelf;

        /// <summary>The on-screen Continue button (tests and layout checks).</summary>
        public Button ContinueButton => _continue;

        /// <summary>The on-screen Quit button.</summary>
        public Button QuitButton => _quit;

        /// <summary>Quit's label: "Quit to Map" once the world map exists, "Quit to Title" until then.</summary>
        public string QuitLabel { get; private set; }

        public static ShellContinueScreen Create()
        {
            var go = new GameObject("ShellContinueScreen");
            var screen = go.AddComponent<ShellContinueScreen>();
            screen.Build();
            return screen;
        }

        public void Build()
        {
            _canvas = BattleLayerStack.EnsureOverlayCanvas("BattleCanvas_Continue", BattleLayerStack.Pause + 10);
            _root = new GameObject("ContinueRoot");
            _root.transform.SetParent(_canvas.transform, false);
            var rt = _root.AddComponent<RectTransform>();
            Stretch(rt);
            _root.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

            // Phone-first: the card and its buttons sit in the safe area and grow with it (Continue was 300x56).
            var safe = PhoneLayout.CreateSafeAreaRoot(_root.transform, "SafeArea");
            var layout = PhoneLayout.Continue(PhoneLayout.CurrentSafeRefSize());
            var card = new GameObject("Card");
            card.transform.SetParent(safe, false);
            var cardRt = card.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = layout.CardSize;
            card.AddComponent<Image>().color = new Color(0.07f, 0.1f, 0.16f, 0.98f);

            CreateText(card.transform, "Title", "OUT OF HEARTS", new Vector2(0, layout.TitleY), new Vector2(layout.CardSize.x - 40f, 70), 52);
            CreateText(card.transform, "Body", "Continue from the start of the world.\nYou keep everything you've earned.",
                new Vector2(0, layout.BodyY), new Vector2(layout.CardSize.x - 60f, 120), 30);

            QuitLabel = StageMapService.IsAvailable ? "Quit to Map" : "Quit to Title";
            _continue = CreateButton(card.transform, ContinueButtonName, "Continue", new Vector2(0, layout.ContinueY), layout.ContinueButtonSize, 44, Continue);
            _quit = CreateButton(card.transform, QuitButtonName, QuitLabel, new Vector2(0, layout.QuitY), layout.QuitButtonSize, 34, QuitToMap);

            _root.SetActive(false);
        }

        public void Show()
        {
            _chosen = false;
            if (_root != null) _root.SetActive(true);
            // The overlay CanvasScaler may still be at scale 1 on the same frame the
            // canvas is created (card 780 / button 660 reference units then spill
            // off a 640-wide Game view). Flush so buttons sit on screen before a tap.
            Canvas.ForceUpdateCanvases();
            InputContextService.SetContext(InputContext.Menu);
            var es = EventSystem.current;
            if (es != null && _continue != null) es.SetSelectedGameObject(_continue.gameObject);
        }

        /// <summary>Back to the world start (unlimited, free).</summary>
        public void Continue()
        {
            if (_chosen) return;
            _chosen = true;
            GameFlowManager.Instance.ContinueFromWorldStart();
        }

        /// <summary>To the map (Title until the map exists). Same save either way.</summary>
        public void QuitToMap()
        {
            if (_chosen) return;
            _chosen = true;
            GameFlowManager.Instance.QuitToMap();
        }

        private Button CreateButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, float fontSize, UnityEngine.Events.UnityAction onClick)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var img = obj.AddComponent<Image>();
            img.color = new Color(0.1f, 0.4f, 0.5f, 0.95f);
            var btn = obj.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            CreateText(obj.transform, "Label", label, Vector2.zero, Vector2.zero, fontSize, stretch: true);
            return btn;
        }

        private static void CreateText(Transform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize, bool stretch = false)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            if (stretch)
            {
                Stretch(rt);
            }
            else
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = size;
                rt.anchoredPosition = pos;
            }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
#else
            var label = obj.AddComponent<Text>();
            label.text = text;
            label.fontSize = Mathf.RoundToInt(fontSize);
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
