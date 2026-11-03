using NeonRecall.Game.Config;
using NeonRecall.Game.Modes;
using UnityEngine;
using UnityEngine.UI;

#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.UI
{
    /// <summary>
    /// Controls the Arcade menu panel. Difficulty is baked into the campaign now, so
    /// the panel shows PLAY (new game from level 1). Worlds are not selectable: every
    /// run advances through them.
    /// </summary>
    public class EndlessArcadeMenuController : MonoBehaviour
    {
        [Header("Panel References")]
        [SerializeField] private GameObject _modeSelectionPanel;
        [SerializeField] private GameObject _endlessArcadePanel;

        [Header("Difficulty Selection")]
        [SerializeField] private Button _easyButton;
        [SerializeField] private Button _normalButton;
        [SerializeField] private Button _hardButton;
        [SerializeField] private DifficultyProfile _easyProfile;
        [SerializeField] private DifficultyProfile _normalProfile;
        [SerializeField] private DifficultyProfile _hardProfile;

        [Header("Start Button")]
        [SerializeField] private Button _startButton;

        [Header("Theme Display (retired - worlds now progress like Mario levels)")]
        [SerializeField] private UnityEngine.UI.Image _themeIconImage;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        [SerializeField] private TextMeshProUGUI _themeNameText;
#else
        [SerializeField] private Text _themeNameText;
#endif
        [SerializeField] private Button _changeThemeButton;

        [Header("System References")]
        [SerializeField] private GameModeController _gameModeController;

        private DifficultyProfile _selectedDifficulty;

        // Neon-sign button art (Resources so no scene surgery is needed). The word is
        // baked into the art, so labels are hidden when the sprite loads.
        private const string PlaySpritePath = "UI/Button_Play";
        private Sprite _playSprite;

        private void Awake()
        {
            // Hide in Adventure mode - Adventure uses battle screen, not Classic start menu
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Adventure_Puzzle")
            {
                gameObject.SetActive(false);
                Debug.Log("[EndlessArcadeMenuController] Disabled in Adventure_Puzzle scene");
                return;
            }
            
            // Ensure canvas has proper scaler for mobile safe areas
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                SafeAreaCanvasSetup.EnsureOnCanvas(canvas);
            }
            
            // Auto-find system references if not assigned
            if (_gameModeController == null)
                _gameModeController = FindObjectOfType<GameModeController>();

            // Worlds are no longer player-selectable: every run starts at World 1
            // and advances through the rotation. Hide the old theme picker UI.
            HideThemePickerUi();

            // Difficulty is baked into the arcade progression - the buttons are retired
            HideDifficultyButtons();

            // Auto-find panels if not assigned
            if (_modeSelectionPanel == null)
                _modeSelectionPanel = GameObject.Find("ModeSelectionPanel");

            if (_endlessArcadePanel == null)
                _endlessArcadePanel = gameObject;

            // The start button becomes the single PLAY button (always ready)
            _playSprite = Resources.Load<Sprite>(PlaySpritePath);
            if (_startButton != null)
            {
                _startButton.onClick.AddListener(OnStartClicked);
                _startButton.interactable = true;
                
                // Center and size button for main action prominence
                EnsureButtonCentered(_startButton);
                
                if (_playSprite != null)
                {
                    ApplyNeonSprite(_startButton, _playSprite);
                }
                else
                {
                    SetButtonLabel(_startButton, "PLAY");
                }
            }

            // Single mode: back button has nowhere to go, keep it hidden
            HideBackButtons();
        }

        /// <summary>
        /// Hides any back button under the arcade panel. This controller lives on a
        /// sibling object, so the panel must be searched - not this transform.
        /// </summary>
        private void HideBackButtons()
        {
            GameObject searchRoot = _endlessArcadePanel != null ? _endlessArcadePanel : gameObject;
            foreach (var button in searchRoot.GetComponentsInChildren<Button>(true))
            {
                string buttonName = button.gameObject.name.ToLowerInvariant();
                if (buttonName.Contains("back") && !buttonName.Contains("background"))
                {
                    button.gameObject.SetActive(false);
                }
            }
        }

        private void OnEnable()
        {
            // Self-heal after global menu restore logic
            HideDifficultyButtons();
            HideBackButtons();
        }

        private void Start()
        {
            // Position after one frame so any scene layout scripts (e.g.
            // DifficultyButtonLayout.Start) have already run and can't clobber us.
            if (_startButton != null)
            {
                StartCoroutine(PositionStyledButtons());
            }
        }
        
        /// <summary>
        /// Ensures PLAY button is large and centered horizontally under the logo.
        /// Called immediately in Awake for fallback positioning.
        /// </summary>
        private void EnsureButtonCentered(Button button)
        {
            RectTransform rt = button.GetComponent<RectTransform>();
            if (rt == null) return;
            
            // Center horizontally, place below logo
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            
            // Large button size (at least 400x100 for prominence)
            if (rt.sizeDelta.magnitude < 100f) // If button is too small
            {
                rt.sizeDelta = new Vector2(400f, 100f);
            }
            
            // Place below center (where logo is)
            if (Mathf.Abs(rt.anchoredPosition.y) < 50f) // If button is near center
            {
                rt.anchoredPosition = new Vector2(0f, -200f);
            }
        }

        /// <summary>
        /// Centers the neon PLAY sign below the logo and stacks CONTINUE under it,
        /// sized relative to the canvas so both reference resolutions work.
        /// </summary>
        private System.Collections.IEnumerator PositionStyledButtons()
        {
            yield return null;

            Canvas canvas = _startButton.GetComponentInParent<Canvas>();
            RectTransform canvasRect = canvas != null ? (RectTransform)canvas.transform : null;
            float canvasHeight = canvasRect != null ? canvasRect.rect.height : 1080f;

            // Use larger button size (50% of canvas height for prominence)
            float width = canvasHeight * 0.5f;

            if (_playSprite != null)
            {
                Vector2 playSize = GetStyledButtonSize(_playSprite, width);
                float playCenterY = -canvasHeight * 0.16f;
                LayoutStyledButton((RectTransform)_startButton.transform, playSize,
                    canvasRect, new Vector2(0f, playCenterY));
            }
            else
            {
                // Fallback sizing if sprite didn't load
                RectTransform rt = (RectTransform)_startButton.transform;
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(width * 0.8f, 120f);
                rt.anchoredPosition = new Vector2(0f, -canvasHeight * 0.16f);
            }
        }

        /// <summary>
        /// Button size derived from each sprite's own aspect (the sign art varies),
        /// at a shared width so the stacked buttons line up.
        /// </summary>
        private static Vector2 GetStyledButtonSize(Sprite sprite, float width)
        {
            float aspect = sprite.rect.width / sprite.rect.height;
            return new Vector2(width, width / aspect);
        }

        /// <summary>
        /// Sizes the button and places it at a canvas-space position (offset from the
        /// canvas center). Positioning in canvas space matters because the buttons'
        /// parent panel is not itself centered on the canvas.
        /// </summary>
        private static void LayoutStyledButton(RectTransform rect, Vector2 size,
            RectTransform canvasRect, Vector2 canvasOffsetFromCenter)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;

            if (canvasRect != null)
            {
                // Canvas local origin sits at its pivot; shift to the rect center first
                Vector2 centerFromPivot = new Vector2(
                    (0.5f - canvasRect.pivot.x) * canvasRect.rect.width,
                    (0.5f - canvasRect.pivot.y) * canvasRect.rect.height);
                Vector3 localPoint = new Vector3(
                    centerFromPivot.x + canvasOffsetFromCenter.x,
                    centerFromPivot.y + canvasOffsetFromCenter.y,
                    0f);
                rect.position = canvasRect.TransformPoint(localPoint);
            }
            else
            {
                rect.anchoredPosition = canvasOffsetFromCenter;
            }
        }

        /// <summary>
        /// Swaps a button's visual for a neon-sign sprite. The word is baked into
        /// the art, so any child text labels are hidden.
        /// </summary>
        private static void ApplyNeonSprite(Button button, Sprite sprite)
        {
            Image image = button.GetComponent<Image>();
            if (image == null)
            {
                image = button.gameObject.AddComponent<Image>();
                button.targetGraphic = image;
            }

            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.color = Color.white;

#if TMP_PRESENT || UNITY_TEXTMESHPRO
            foreach (var tmp in button.GetComponentsInChildren<TMP_Text>(true))
            {
                tmp.gameObject.SetActive(false);
            }
#endif
            foreach (var legacy in button.GetComponentsInChildren<Text>(true))
            {
                legacy.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Hides the retired Easy/Normal/Hard buttons (difficulty is baked now).
        /// The tiles are all named "StartButton" in the scene, so the reliable handle
        /// is their parent DifficultySelectionContainer - keep it disabled.
        /// </summary>
        private void HideDifficultyButtons()
        {
            if (_easyButton != null)
                _easyButton.gameObject.SetActive(false);

            if (_normalButton != null)
                _normalButton.gameObject.SetActive(false);

            if (_hardButton != null)
                _hardButton.gameObject.SetActive(false);

            GameObject panel = _endlessArcadePanel != null ? _endlessArcadePanel : gameObject;
            foreach (Transform child in panel.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.ToLowerInvariant().Contains("difficulty") &&
                    child.gameObject.activeSelf)
                {
                    child.gameObject.SetActive(false);
                }
            }
        }


        /// <summary>
        /// Sets a button's child text label (TMP preferred, legacy Text fallback).
        /// </summary>
        private static void SetButtonLabel(Button button, string text)
        {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var tmp = button.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null)
            {
                tmp.text = text;
                return;
            }
#endif
            var legacy = button.GetComponentInChildren<Text>(true);
            if (legacy != null)
            {
                legacy.text = text;
            }
        }

        /// <summary>
        /// Hides the retired theme picker elements (icon, name label, change button)
        /// so the menu no longer offers theme switching.
        /// </summary>
        private void HideThemePickerUi()
        {
            if (_themeIconImage != null)
                _themeIconImage.gameObject.SetActive(false);

            if (_themeNameText != null)
                _themeNameText.gameObject.SetActive(false);

            if (_changeThemeButton != null)
                _changeThemeButton.gameObject.SetActive(false);

            GameObject themeSelectionPanel = GameObject.Find("ThemeSelectionPanel");
            if (themeSelectionPanel != null)
            {
                themeSelectionPanel.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            // Unsubscribe from button clicks
            if (_startButton != null)
                _startButton.onClick.RemoveAllListeners();
        }

        /// <summary>
        /// Kept for compatibility with DifficultyButtonController (difficulty is baked
        /// now - selection has no effect on the run).
        /// </summary>
        public void OnDifficultySelected(DifficultyProfile difficultyProfile)
        {
            _selectedDifficulty = difficultyProfile;
            Debug.Log("[EndlessArcadeMenuController] Difficulty buttons are retired - ramping is baked into the campaign.");
        }

        /// <summary>
        /// PLAY: starts the campaign with the baked difficulty ramp.
        /// </summary>
        public void OnStartClicked()
        {
            if (_gameModeController == null)
            {
                Debug.LogError("[EndlessArcadeMenuController] Cannot start - GameModeController not found!");
                return;
            }

            // Hide panel
            if (_endlessArcadePanel != null)
            {
                _endlessArcadePanel.SetActive(false);
            }

            Debug.Log("[EndlessArcadeMenuController] PLAY - starting the arcade campaign.");
            _gameModeController.StartArcadeRun();
        }

        /// <summary>
        /// Called when Back button is clicked.
        /// </summary>
        public void OnBackClicked()
        {
            Debug.Log("[EndlessArcadeMenuController] Back clicked - returning to mode selection");

            if (_modeSelectionPanel != null)
            {
                _modeSelectionPanel.SetActive(true);
            }

            if (_endlessArcadePanel != null)
            {
                _endlessArcadePanel.SetActive(false);
            }

            // Reset selection
            _selectedDifficulty = null;
            if (_startButton != null)
            {
                _startButton.interactable = false;
            }
        }

    }
}

