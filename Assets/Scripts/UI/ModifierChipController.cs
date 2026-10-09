using NeonRecall.Game.Run;
using NeonRecall.Utilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Persistent on-screen chip showing the active level modifier (e.g. "ENTER
    /// BACKWARDS") for the whole twist level, so the rule stays visible after the
    /// intro card and phase banners have faded. Runtime-built - no scene wiring.
    /// </summary>
    public class ModifierChipController : MonoBehaviour
    {
        private const int CanvasSortingOrder = 100; // Above HUD, below pause menu (150)

        private GameObject _chipRoot;
        private Image _background;
        private TMP_Text _label;

        /// <summary>Finds the existing controller or creates one on its own canvas.</summary>
        public static ModifierChipController GetOrCreate()
        {
            var existing = FindObjectOfType<ModifierChipController>(true);
            if (existing != null)
            {
                return existing;
            }

            var canvasGo = new GameObject("ModifierChipCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CanvasSortingOrder;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            return canvasGo.AddComponent<ModifierChipController>();
        }

        private void Awake()
        {
            BuildUI();
            EventBus.OnRunStatusChanged += HandleRunStatusChanged;
        }

        private void OnDestroy()
        {
            EventBus.OnRunStatusChanged -= HandleRunStatusChanged;
        }

        /// <summary>Shows the chip with the given label and accent color.</summary>
        public void Show(string text, Color color)
        {
            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }

            _label.text = text;
            _label.color = color;
            _chipRoot.SetActive(true);
        }

        public void Hide()
        {
            _chipRoot.SetActive(false);
        }

        private void HandleRunStatusChanged(RunStatus status)
        {
            // The chip only makes sense during an active run (pause keeps it visible)
            if (status != RunStatus.Active && status != RunStatus.Paused)
            {
                Hide();
            }
        }

        private void BuildUI()
        {
            // Safe-area wrapper so the chip clears notches in landscape
            var safeGo = new GameObject("SafeArea", typeof(RectTransform));
            var safeRect = (RectTransform)safeGo.transform;
            safeRect.SetParent(transform, false);
            safeRect.anchorMin = Vector2.zero;
            safeRect.anchorMax = Vector2.one;
            safeRect.offsetMin = Vector2.zero;
            safeRect.offsetMax = Vector2.zero;
            safeGo.AddComponent<SafeAreaHandler>();

            _chipRoot = new GameObject("ModifierChip", typeof(RectTransform));
            var rect = (RectTransform)_chipRoot.transform;
            rect.SetParent(safeRect, false);
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -18f);
            rect.sizeDelta = new Vector2(460f, 54f);

            _background = _chipRoot.AddComponent<Image>();
            _background.color = new Color(0f, 0f, 0.03f, 0.65f);
            _background.raycastTarget = false;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            _label = labelGo.AddComponent<TextMeshProUGUI>();
            _label.fontSize = 32f;
            _label.fontStyle = FontStyles.Bold;
            _label.alignment = TextAlignmentOptions.Center;
            _label.raycastTarget = false;

            _chipRoot.SetActive(false);
        }
    }
}
