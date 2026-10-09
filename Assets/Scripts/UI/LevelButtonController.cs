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
    /// Controller for individual level selection buttons.
    /// Handles level button clicks and displays level status.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class LevelButtonController : MonoBehaviour
    {
        [Header("Level Configuration")]
        [SerializeField] private LevelConfig _levelConfig;

        [Header("UI References")]
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        [SerializeField] private TextMeshProUGUI _levelNameText;
        [SerializeField] private TextMeshProUGUI _levelStatusText;
#else
        [SerializeField] private Text _levelNameText;
        [SerializeField] private Text _levelStatusText;
#endif
        [SerializeField] private UnityEngine.UI.Image _lockOverlay;

        [Header("System References")]
        [SerializeField] private GameModeController _gameModeController;

        private Button _button;
        private bool _isCompleted = false;
        private bool _isUnlocked = true; // First level always unlocked

        private void Awake()
        {
            _button = GetComponent<Button>();

            // Auto-find GameModeController if not assigned
            if (_gameModeController == null)
            {
                _gameModeController = FindObjectOfType<GameModeController>();
            }

            // Auto-find UI elements if not assigned
            if (_levelNameText == null)
            {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                _levelNameText = transform.Find("Text")?.GetComponent<TextMeshProUGUI>();
#else
                _levelNameText = transform.Find("Text")?.GetComponent<Text>();
#endif
            }

            if (_levelStatusText == null)
            {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                _levelStatusText = transform.Find("StatusText")?.GetComponent<TextMeshProUGUI>();
#else
                _levelStatusText = transform.Find("StatusText")?.GetComponent<Text>();
#endif
            }

            if (_lockOverlay == null)
            {
                _lockOverlay = transform.Find("LockOverlay")?.GetComponent<UnityEngine.UI.Image>();
            }

            // Subscribe to button click. GameModeController is resolved lazily at
            // click time: when this Awake runs mid-SetActive (e.g. the quit flow
            // re-activating the menu canvas), FindObjectOfType can miss it, and that
            // must not leave the button permanently unwired.
            if (_button != null)
            {
                _button.onClick.AddListener(OnButtonClicked);
            }
            else
            {
                Debug.LogError($"[LevelButtonController] Missing Button component on {gameObject.name}.");
            }
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(OnButtonClicked);
            }
        }

        private void Start()
        {
            // Update display after level config is set
            UpdateLevelStatus();
        }

        /// <summary>
        /// Sets the level config for this button.
        /// </summary>
        public void SetLevelConfig(LevelConfig levelConfig)
        {
            _levelConfig = levelConfig;
            UpdateLevelStatus();
        }

        /// <summary>
        /// Updates the level status display (name, completion, unlock status).
        /// </summary>
        public void UpdateLevelStatus()
        {
            if (_levelConfig == null)
            {
                Debug.LogWarning($"[LevelButtonController] Cannot update status - level config is null on {gameObject.name}");
                return;
            }

            // Update level name
            if (_levelNameText != null)
            {
                _levelNameText.text = _levelConfig.levelName;
            }

            // Update status text
            if (_levelStatusText != null)
            {
                if (_isCompleted)
                {
                    _levelStatusText.text = "Completed";
                }
                else if (_isUnlocked)
                {
                    _levelStatusText.text = "Available";
                }
                else
                {
                    _levelStatusText.text = "Locked";
                }
            }

            // Update lock overlay
            if (_lockOverlay != null)
            {
                _lockOverlay.gameObject.SetActive(!_isUnlocked);
            }

            // Update button interactability
            if (_button != null)
            {
                _button.interactable = _isUnlocked;
            }
        }

        /// <summary>
        /// Called when the button is clicked. Starts the level.
        /// </summary>
        private void OnButtonClicked()
        {
            if (_levelConfig == null)
            {
                Debug.LogError($"[LevelButtonController] Cannot start level - level config is null on {gameObject.name}!");
                return;
            }

            if (!_isUnlocked)
            {
                Debug.Log($"[LevelButtonController] Level {_levelConfig.levelName} is locked!");
                return;
            }

            // Late resolve in case the Awake-time lookup missed it
            if (_gameModeController == null)
            {
                _gameModeController = FindObjectOfType<GameModeController>();
            }

            if (_gameModeController == null)
            {
                Debug.LogError($"[LevelButtonController] Cannot start level - GameModeController is null!");
                return;
            }

            Debug.Log($"[LevelButtonController] Starting level: {_levelConfig.levelName}");
            _gameModeController.StartGuidedLevelRun(_levelConfig);
        }

        /// <summary>
        /// Sets the completion status of this level.
        /// </summary>
        public void SetCompleted(bool completed)
        {
            _isCompleted = completed;
            UpdateLevelStatus();
        }

        /// <summary>
        /// Sets the unlock status of this level.
        /// </summary>
        public void SetUnlocked(bool unlocked)
        {
            _isUnlocked = unlocked;
            UpdateLevelStatus();
        }
    }
}

