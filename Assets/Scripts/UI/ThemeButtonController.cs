using NeonRecall.Game.Theme;
using NeonRecall.Progression;
using UnityEngine;
using UnityEngine.UI;

#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.UI
{
    /// <summary>
    /// Controller for theme selection buttons.
    /// Handles unlock status display and theme selection.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ThemeButtonController : MonoBehaviour
    {
        [Header("Theme Configuration")]
        [Tooltip("The WorldData asset for this theme.")]
        [SerializeField] private WorldData _themeData;

        [Header("UI References")]
        [SerializeField] private Image _themeIcon;
        [SerializeField] private Image _lockOverlay;
        [SerializeField] private Image _disabledOverlay;
        
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        [SerializeField] private TextMeshProUGUI _themeNameText;
#else
        [SerializeField] private Text _themeNameText;
#endif

        [Header("System References")]
        [SerializeField] private ThemeManager _themeManager;
        [SerializeField] private ProgressionManager _progressionManager;

        private Button _button;
        private bool _isUnlocked = false;
        private bool _isInitialized = false;

        private void Awake()
        {
            // Get button component
            _button = GetComponent<Button>();

            // Auto-find system references if not assigned
            if (_themeManager == null)
                _themeManager = FindObjectOfType<ThemeManager>();

            if (_progressionManager == null)
                _progressionManager = FindObjectOfType<ProgressionManager>();

            // Auto-find UI elements if not assigned
            if (_themeIcon == null)
                _themeIcon = transform.Find("ThemeIcon")?.GetComponent<Image>();

            if (_lockOverlay == null)
                _lockOverlay = transform.Find("LockOverlay")?.GetComponent<Image>();

            if (_disabledOverlay == null)
                _disabledOverlay = transform.Find("DisabledOverlay")?.GetComponent<Image>();

            if (_themeNameText == null)
            {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                _themeNameText = transform.Find("ThemeNameText")?.GetComponent<TextMeshProUGUI>();
#else
                _themeNameText = transform.Find("ThemeNameText")?.GetComponent<Text>();
#endif
            }

            // Subscribe to button click
            if (_button != null)
            {
                _button.onClick.AddListener(OnButtonClicked);
            }

            // Subscribe to unlock events to auto-update when themes unlock
            if (_progressionManager != null)
            {
                _progressionManager.OnThemeUnlocked += OnThemeUnlocked;
            }
        }

        private void Start()
        {
            // Delay UI updates until Canvas is fully initialized
            // This prevents GUI errors when UI elements are accessed too early
            _isInitialized = true;
            UpdateUnlockStatus();
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(OnButtonClicked);
            }

            if (_progressionManager != null)
            {
                _progressionManager.OnThemeUnlocked -= OnThemeUnlocked;
            }
        }

        /// <summary>
        /// Called when a theme is unlocked - updates this button if it matches.
        /// </summary>
        private void OnThemeUnlocked(WorldData unlockedTheme)
        {
            if (unlockedTheme == _themeData)
            {
                UpdateUnlockStatus();
            }
        }

        /// <summary>
        /// Updates the unlock status display for this theme.
        /// </summary>
        public void UpdateUnlockStatus()
        {
            // Safety check: Don't update UI until initialization is complete
            // This prevents GUI errors when Canvas isn't ready
            if (!_isInitialized)
            {
                return;
            }

            if (_themeData == null || _progressionManager == null)
            {
                Debug.LogWarning("[ThemeButtonController] Theme data or ProgressionManager is null!");
                return;
            }

            // Check if theme is unlocked
            _isUnlocked = _progressionManager.IsThemeUnlocked(_themeData);

            // Update button interactability
            if (_button != null)
            {
                _button.interactable = _isUnlocked;
            }

            // Show/hide lock overlay - with safety checks to prevent GUI errors
            if (_lockOverlay != null && _lockOverlay.gameObject != null)
            {
                try
            {
                _lockOverlay.gameObject.SetActive(!_isUnlocked);
            }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[ThemeButtonController] Error setting lock overlay active state: {ex.Message}");
                }
            }

            // Show/hide disabled overlay - with safety checks to prevent GUI errors
            if (_disabledOverlay != null && _disabledOverlay.gameObject != null)
            {
                try
            {
                _disabledOverlay.gameObject.SetActive(!_isUnlocked);
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[ThemeButtonController] Error setting disabled overlay active state: {ex.Message}");
                }
            }

            // Update theme name text
            if (_themeNameText != null && _themeData != null)
            {
                _themeNameText.text = _themeData.WorldName;
            }

            // Update theme icon
            if (_themeIcon != null && _themeData != null)
            {
                _themeIcon.sprite = _themeData.WorldIcon;
            }
        }

        /// <summary>
        /// Called when button is clicked.
        /// </summary>
        private void OnButtonClicked()
        {
            if (_themeData == null)
            {
                Debug.LogWarning("[ThemeButtonController] Theme data is null!");
                return;
            }

            if (!_isUnlocked)
            {
                Debug.Log($"[ThemeButtonController] Theme {_themeData.WorldName} is locked!");
                // Optionally show unlock requirement message
                return;
            }

            if (_themeManager != null)
            {
                _themeManager.SelectTheme(_themeData);
                Debug.Log($"[ThemeButtonController] Theme selected: {_themeData.WorldName}");
            }
            else
            {
                Debug.LogError("[ThemeButtonController] ThemeManager not found!");
            }
        }

        /// <summary>
        /// Sets the theme data for this button.
        /// </summary>
        public void SetThemeData(WorldData themeData)
        {
            _themeData = themeData;
            UpdateUnlockStatus();
        }
    }
}

