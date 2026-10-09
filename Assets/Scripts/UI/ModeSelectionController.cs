using System.Collections;
using UnityEngine;
using UnityEngine.UI;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.UI
{
    /// <summary>
    /// Single-mode menu router: the mode picker is retired (Arcade is the only mode),
    /// so the menu goes straight to the arcade panel with its PLAY button.
    /// The mode-selection and Progressive panels stay in the scene but are kept hidden.
    /// </summary>
    public class ModeSelectionController : MonoBehaviour
    {
        [Header("Panel References")]
        [SerializeField] private GameObject _modeSelectionPanel;
        [SerializeField] private GameObject _endlessArcadePanel;
        [SerializeField] private GameObject _levelProgressionPanel;

        [Header("Mode Availability")]
        [Tooltip("Progressive (Guided Levels) mode is still in development. While disabled, clicking its button shows a notice instead of opening the menu.")]
        [SerializeField] private bool _levelProgressionEnabled = false;
        [Tooltip("How long the 'in development' notice stays on screen (seconds).")]
        [SerializeField] private float _noticeDuration = 2.2f;

        private GameObject _noticeRoot;
        private CanvasGroup _noticeCanvasGroup;
        private Coroutine _noticeCoroutine;

        private void Awake()
        {
            // Auto-find panels if not assigned
            if (_modeSelectionPanel == null)
            {
                _modeSelectionPanel = GameObject.Find("ModeSelectionPanel");
            }

            if (_endlessArcadePanel == null)
            {
                _endlessArcadePanel = GameObject.Find("EndlessArcadePanel");
            }

            if (_levelProgressionPanel == null)
            {
                _levelProgressionPanel = GameObject.Find("LevelProgressionPanel");
            }

            // Initialize panel states
            ShowModeSelection();
        }

        /// <summary>
        /// Called when Endless Arcade button is clicked.
        /// </summary>
        public void OnEndlessArcadeSelected()
        {
            Debug.Log("[ModeSelectionController] Endless Arcade selected");
            
            if (_endlessArcadePanel != null)
            {
                _endlessArcadePanel.SetActive(true);
                ReactivateChildButtons(_endlessArcadePanel);
            }

            if (_modeSelectionPanel != null)
            {
                _modeSelectionPanel.SetActive(false);
            }

            if (_levelProgressionPanel != null)
            {
                _levelProgressionPanel.SetActive(false);
            }
        }

        /// <summary>
        /// Called when Level Progression button is clicked.
        /// While the mode is in development, shows a notice instead of opening it.
        /// </summary>
        public void OnLevelProgressionSelected()
        {
            Debug.Log("[ModeSelectionController] Level Progression selected");

            if (!_levelProgressionEnabled)
            {
                ShowInDevelopmentNotice();
                return;
            }

            if (_levelProgressionPanel != null)
            {
                _levelProgressionPanel.SetActive(true);
                ReactivateChildButtons(_levelProgressionPanel);
            }

            if (_modeSelectionPanel != null)
            {
                _modeSelectionPanel.SetActive(false);
            }

            if (_endlessArcadePanel != null)
            {
                _endlessArcadePanel.SetActive(false);
            }
        }

        /// <summary>
        /// Shows the menu. With the mode picker retired, this routes straight to the
        /// arcade panel (PLAY), keeping mode-selection and Progressive panels hidden.
        /// Kept under its old name because GameModeController calls it when a run ends.
        /// </summary>
        public void ShowModeSelection()
        {
            if (_modeSelectionPanel != null)
            {
                _modeSelectionPanel.SetActive(false);
            }

            if (_levelProgressionPanel != null)
            {
                _levelProgressionPanel.SetActive(false);
            }

            if (_endlessArcadePanel != null)
            {
                _endlessArcadePanel.SetActive(true);
                ActivateParentCanvas(_endlessArcadePanel.transform);
                // Self-heal: gameplay code hides menu buttons globally by name when a run
                // starts. If the restore missed any (e.g. after a duplicate start request),
                // the panel would show up empty - so force our own buttons back on.
                ReactivateChildButtons(_endlessArcadePanel);
            }
        }

        /// <summary>
        /// Re-activates every Button GameObject under the given panel, so the panel
        /// never renders empty because an external system deactivated its buttons.
        /// </summary>
        private static void ReactivateChildButtons(GameObject panel)
        {
            foreach (var button in panel.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                // Retired UI must never be resurrected: the theme picker (worlds
                // progress automatically), the difficulty buttons (ramping is baked
                // into the arcade progression), and the back button (single mode).
                string buttonName = button.gameObject.name.ToLowerInvariant();
                if (buttonName == "changethemebutton" ||
                    buttonName.Contains("easy") ||
                    buttonName.Contains("normal") ||
                    buttonName.Contains("hard") ||
                    buttonName.Contains("back"))
                {
                    continue;
                }

                // Gated entries (CONTINUE/ENDLESS) manage their own visibility -
                // forcing them on here would bypass the unlock check.
                if (buttonName.Contains("continue") || buttonName.Contains("endless"))
                {
                    continue;
                }

                // The retired difficulty tiles are all named "StartButton", so name
                // checks can't tell them apart from the real PLAY button - but they
                // live under DifficultySelectionContainer, which stays disabled.
                if (IsUnderDifficultyContainer(button.transform))
                {
                    continue;
                }

                if (!button.gameObject.activeSelf)
                {
                    button.gameObject.SetActive(true);
                }
            }
        }

        /// <summary>
        /// True if the transform sits inside a difficulty-selection container
        /// (retired UI whose children must stay hidden).
        /// </summary>
        private static bool IsUnderDifficultyContainer(Transform transform)
        {
            for (Transform parent = transform.parent; parent != null; parent = parent.parent)
            {
                if (parent.name.ToLowerInvariant().Contains("difficulty"))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Shows a short "in development" toast on its own overlay canvas, so no
        /// menu/HUD canvas state can hide it.
        /// </summary>
        private void ShowInDevelopmentNotice()
        {
            BuildNoticeIfNeeded();
            if (_noticeRoot == null)
            {
                return;
            }

            _noticeRoot.SetActive(true);
            if (_noticeCoroutine != null)
            {
                StopCoroutine(_noticeCoroutine);
            }
            _noticeCoroutine = StartCoroutine(NoticeRoutine());
        }

        private IEnumerator NoticeRoutine()
        {
            const float fadeIn = 0.2f;
            const float fadeOut = 0.4f;
            float hold = Mathf.Max(0.5f, _noticeDuration - fadeIn - fadeOut);

            for (float elapsed = 0f; elapsed < fadeIn; elapsed += Time.deltaTime)
            {
                _noticeCanvasGroup.alpha = Mathf.Clamp01(elapsed / fadeIn);
                yield return null;
            }
            _noticeCanvasGroup.alpha = 1f;

            yield return new WaitForSeconds(hold);

            for (float elapsed = 0f; elapsed < fadeOut; elapsed += Time.deltaTime)
            {
                _noticeCanvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / fadeOut);
                yield return null;
            }

            _noticeRoot.SetActive(false);
            _noticeCoroutine = null;
        }

        private void BuildNoticeIfNeeded()
        {
            if (_noticeRoot != null)
            {
                return;
            }

            var canvasGo = new GameObject("ModeNoticeCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6000;

            // Match the scaling of the rest of the UI
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            var reference = FindObjectOfType<CanvasScaler>();
            if (reference != null)
            {
                scaler.uiScaleMode = reference.uiScaleMode;
                scaler.referenceResolution = reference.referenceResolution;
                scaler.screenMatchMode = reference.screenMatchMode;
                scaler.matchWidthOrHeight = reference.matchWidthOrHeight;
                scaler.referencePixelsPerUnit = reference.referencePixelsPerUnit;
            }

            _noticeRoot = new GameObject("InDevelopmentNotice", typeof(RectTransform));
            var rootRect = (RectTransform)_noticeRoot.transform;
            rootRect.SetParent(canvasGo.transform, false);
            rootRect.anchorMin = new Vector2(0.5f, 0.5f);
            rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.sizeDelta = new Vector2(560f, 120f);

            _noticeCanvasGroup = _noticeRoot.AddComponent<CanvasGroup>();
            _noticeCanvasGroup.alpha = 0f;
            _noticeCanvasGroup.interactable = false;
            _noticeCanvasGroup.blocksRaycasts = false;

            var bgGo = new GameObject("Background", typeof(RectTransform));
            var bgRect = (RectTransform)bgGo.transform;
            bgRect.SetParent(rootRect, false);
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            var bgImage = bgGo.AddComponent<Image>();
            bgImage.color = new Color(0.05f, 0.05f, 0.12f, 0.92f);
            bgImage.raycastTarget = false;

#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var textGo = new GameObject("Text", typeof(RectTransform));
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(rootRect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(16f, 8f);
            textRect.offsetMax = new Vector2(-16f, -8f);
            var text = textGo.AddComponent<TextMeshProUGUI>();
            text.text = "PROGRESSIVE MODE\n<size=70%>IN DEVELOPMENT - COMING SOON!</size>";
            text.fontSize = 30f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(1f, 0.9f, 0.4f, 1f);
            text.raycastTarget = false;
#endif

            _noticeRoot.SetActive(false);
        }

        /// <summary>
        /// Walks up the hierarchy and activates the first parent Canvas found.
        /// </summary>
        private void ActivateParentCanvas(Transform child)
        {
            Transform parent = child.parent;
            while (parent != null)
            {
                Canvas canvas = parent.GetComponent<Canvas>();
                if (canvas != null)
                {
                    if (!canvas.gameObject.activeSelf)
                    {
                        canvas.gameObject.SetActive(true);
                    }
                    return;
                }
                parent = parent.parent;
            }
        }
    }
}

