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
    /// Controls the Level Progression menu panel.
    /// Auto-populates level buttons from LevelConfigs.
    /// </summary>
    public class LevelProgressionMenuController : MonoBehaviour
    {
        [Header("Panel References")]
        [SerializeField] private GameObject _modeSelectionPanel;
        [SerializeField] private GameObject _levelProgressionPanel;

        [Header("Level Selection")]
        [SerializeField] private Transform _levelSelectionContainer;
        [SerializeField] private GameObject _levelButtonPrefab;

        [Header("System References")]
        [SerializeField] private GameModeController _gameModeController;
        [SerializeField] private GuidedLevelMode _guidedLevelMode;

        private void Awake()
        {
            // Auto-find system references if not assigned
            if (_gameModeController == null)
                _gameModeController = FindObjectOfType<GameModeController>();

            if (_guidedLevelMode == null)
                _guidedLevelMode = FindObjectOfType<GuidedLevelMode>();

            // Auto-find panels if not assigned
            if (_modeSelectionPanel == null)
                _modeSelectionPanel = GameObject.Find("ModeSelectionPanel");

            if (_levelProgressionPanel == null)
                _levelProgressionPanel = gameObject;

            // Auto-find level selection container if not assigned
            if (_levelSelectionContainer == null)
            {
                _levelSelectionContainer = transform.Find("LevelSelectionContainer");
            }

            // Wire up back button (if exists)
            Button backButton = transform.Find("BackButton")?.GetComponent<Button>();
            if (backButton != null)
            {
                backButton.onClick.AddListener(OnBackClicked);
            }
        }

        private void OnEnable()
        {
            // Populate level buttons when panel is shown
            PopulateLevelButtons();
        }

        /// <summary>
        /// Populates level buttons from LevelConfigs.
        /// </summary>
        private void PopulateLevelButtons()
        {
            if (_levelSelectionContainer == null)
            {
                Debug.LogWarning("[LevelProgressionMenuController] Level selection container not found!");
                return;
            }

            // Get level configs from GuidedLevelMode or GameModeController
            LevelConfig[] levelConfigs = null;
            
            if (_guidedLevelMode != null)
            {
                levelConfigs = _guidedLevelMode.GetAllLevels();
            }
            else if (_gameModeController != null)
            {
                // Try to get from GameModeController (if exposed)
                // For now, we'll need to assign manually or get from GuidedLevelMode
            }

            if (levelConfigs == null || levelConfigs.Length == 0)
            {
                Debug.LogWarning("[LevelProgressionMenuController] No level configs found! Make sure GuidedLevelMode is initialized.");
                return;
            }

            // Clear existing buttons (if any)
            foreach (Transform child in _levelSelectionContainer)
            {
                if (child.GetComponent<LevelButtonController>() != null)
                {
                    Destroy(child.gameObject);
                }
            }

            // Create buttons for each level
            for (int i = 0; i < levelConfigs.Length; i++)
            {
                if (levelConfigs[i] == null) continue;

                CreateLevelButton(levelConfigs[i], i);
            }

            Debug.Log($"[LevelProgressionMenuController] Populated {levelConfigs.Length} level buttons");
        }

        /// <summary>
        /// Creates a level button for the given LevelConfig.
        /// </summary>
        private void CreateLevelButton(LevelConfig levelConfig, int index)
        {
            GameObject buttonObj;

            if (_levelButtonPrefab != null)
            {
                buttonObj = Instantiate(_levelButtonPrefab, _levelSelectionContainer);
            }
            else
            {
                // Create button manually if no prefab
                buttonObj = new GameObject($"Level{index + 1}Button");
                buttonObj.transform.SetParent(_levelSelectionContainer, false);
                
                Button button = buttonObj.AddComponent<Button>();
                Image image = buttonObj.AddComponent<Image>();
                
                // Add text for level name
                GameObject textObj = new GameObject("Text");
                textObj.transform.SetParent(buttonObj.transform, false);
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
                text.text = levelConfig.levelName;
                text.alignment = TextAlignmentOptions.Center;
#else
                Text text = textObj.AddComponent<Text>();
                text.text = levelConfig.levelName;
                text.alignment = TextAnchor.MiddleCenter;
#endif
            }

            buttonObj.name = $"LevelButton_{levelConfig.levelName}";

            // Add or get LevelButtonController
            LevelButtonController levelButtonController = buttonObj.GetComponent<LevelButtonController>();
            if (levelButtonController == null)
            {
                levelButtonController = buttonObj.AddComponent<LevelButtonController>();
            }

            // Set level config
            levelButtonController.SetLevelConfig(levelConfig);
        }

        /// <summary>
        /// Called when Back button is clicked.
        /// </summary>
        public void OnBackClicked()
        {
            Debug.Log("[LevelProgressionMenuController] Back clicked - returning to mode selection");

            if (_modeSelectionPanel != null)
            {
                _modeSelectionPanel.SetActive(true);
            }

            if (_levelProgressionPanel != null)
            {
                _levelProgressionPanel.SetActive(false);
            }
        }
    }
}

