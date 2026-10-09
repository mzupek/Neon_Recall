using System.Collections;
using NeonRecall.Game.Config;
using NeonRecall.Game.Modes;
using NeonRecall.Game.Run;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;

#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.UI
{
    /// <summary>
    /// Controls the Game Over screen UI.
    /// Displays final score, depth, streak, and handles Play Again / Menu navigation.
    /// </summary>
    public class GameOverController : MonoBehaviour
    {
        [Header("Canvas")]
        [Tooltip("The Game Over Canvas GameObject. Should be disabled by default.")]
        [SerializeField] private GameObject _gameOverCanvas;

        [Header("Text Elements")]
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        [Tooltip("TextMeshPro Text element for displaying final score.")]
        [SerializeField] private TextMeshProUGUI _scoreText;
        
        [Tooltip("TextMeshPro Text element for displaying depth reached.")]
        [SerializeField] private TextMeshProUGUI _depthText;
        
        [Tooltip("TextMeshPro Text element for displaying best streak.")]
        [SerializeField] private TextMeshProUGUI _streakText;
#else
        [Tooltip("Unity Text element for displaying final score (fallback if TextMeshPro not available).")]
        [SerializeField] private Text _scoreText;
        
        [Tooltip("Unity Text element for displaying depth reached (fallback if TextMeshPro not available).")]
        [SerializeField] private Text _depthText;
        
        [Tooltip("Unity Text element for displaying best streak (fallback if TextMeshPro not available).")]
        [SerializeField] private Text _streakText;
#endif

        [Header("Buttons")]
        [Tooltip("Button to restart the game (Play Again).")]
        [SerializeField] private Button _playAgainButton;
        
        [Tooltip("Button to return to main menu.")]
        [SerializeField] private Button _menuButton;

        [Header("Animation")]
        [Tooltip("Fade-in duration for the game over screen (0 = instant).")]
        [SerializeField] private float _fadeInDuration = 0.5f;

        [Header("System References")]
        [Tooltip("Auto-found if not assigned. Handles starting new runs for Play Again button.")]
        [SerializeField] private GameModeController _gameModeController;

        private CanvasGroup _canvasGroup;
        private RunController _lastRunData = null;
        
        // Store run data needed for Play Again (since RunController gets destroyed)
        private DifficultyProfile _lastDifficultyProfile = null;
        private GameMode _lastGameMode = GameMode.EndlessArcade;
        private LevelConfig _lastLevelConfig = null;

        private void Awake()
        {
            // Auto-find GameModeController if not assigned
            if (_gameModeController == null)
            {
                _gameModeController = FindObjectOfType<GameModeController>();
            }

            // IMPORTANT: The GameObject with this script must be ENABLED for event subscriptions to work
            // The canvas GameObject can be disabled initially, but we'll enable it when showing

            // Get or create CanvasGroup for fade animation
            if (_gameOverCanvas != null)
            {
                _canvasGroup = _gameOverCanvas.GetComponent<CanvasGroup>();
                if (_canvasGroup == null)
                {
                    _canvasGroup = _gameOverCanvas.AddComponent<CanvasGroup>();
                }
            }
            else
            {
                Debug.LogError("[GameOverController] Game Over Canvas is not assigned! Please assign it in the Inspector.");
            }

            // Setup button listeners
            if (_playAgainButton != null)
            {
                _playAgainButton.onClick.AddListener(OnPlayAgainClicked);
            }
            else
            {
                Debug.LogWarning("[GameOverController] Play Again Button is not assigned!");
            }

            if (_menuButton != null)
            {
                _menuButton.onClick.AddListener(OnMenuClicked);
            }
            else
            {
                Debug.LogWarning("[GameOverController] Menu Button is not assigned!");
            }

            // Hide canvas initially (ensure it's disabled)
            HideGameOverScreen();
        }

        private void OnEnable()
        {
            // Subscribe to run failure and completion events
            EventBus.OnRunFailed += HandleRunFailed;
            EventBus.OnRunCompleted += HandleRunCompleted;
            Debug.Log("[GameOverController] Subscribed to OnRunFailed and OnRunCompleted events.");
        }

        private void OnDisable()
        {
            // Unsubscribe from events
            EventBus.OnRunFailed -= HandleRunFailed;
            EventBus.OnRunCompleted -= HandleRunCompleted;
            Debug.Log("[GameOverController] Unsubscribed from events.");
        }

        /// <summary>
        /// Handles run failure event - shows game over screen with final stats.
        /// </summary>
        private void HandleRunFailed(RunController run)
        {
            Debug.Log($"[GameOverController] HandleRunFailed called. Run: {(run != null ? "valid" : "null")}");
            
            if (run == null)
            {
                Debug.LogWarning("[GameOverController] Run failed but RunController is null!");
                return;
            }

            _lastRunData = run;
            // Store run configuration for Play Again (before run is destroyed)
            _lastDifficultyProfile = run.ActiveProfile;
            _lastGameMode = run.Mode;
            _lastLevelConfig = run.CurrentLevel;
            ShowGameOverScreen(run);
        }

        /// <summary>
        /// Handles run completion event - shows game over screen with final stats.
        /// </summary>
        private void HandleRunCompleted(RunController run)
        {
            Debug.Log($"[GameOverController] HandleRunCompleted called. Run: {(run != null ? "valid" : "null")}");
            
            if (run == null)
            {
                Debug.LogWarning("[GameOverController] Run completed but RunController is null!");
                return;
            }

            _lastRunData = run;
            // Store run configuration for Play Again (before run is destroyed)
            _lastDifficultyProfile = run.ActiveProfile;
            _lastGameMode = run.Mode;
            _lastLevelConfig = run.CurrentLevel;
            ShowGameOverScreen(run);
        }

        /// <summary>
        /// Shows the game over screen with final statistics.
        /// </summary>
        public void ShowGameOverScreen(RunController run = null)
        {
            Debug.Log($"[GameOverController] ShowGameOverScreen called. Canvas: {(_gameOverCanvas != null ? _gameOverCanvas.name : "null")}, Run: {(run != null ? "valid" : "null")}");
            
            if (_gameOverCanvas == null)
            {
                Debug.LogError("[GameOverController] Cannot show game over screen - Canvas is null! Please assign GameOverCanvas in the Inspector.");
                return;
            }

            // Use provided run data or last known run data
            RunController runData = run ?? _lastRunData;

            if (runData != null)
            {
                // Update text fields with final stats
                UpdateStatsDisplay(runData);
            }
            else
            {
                Debug.LogWarning("[GameOverController] No run data available - showing default values.");
                // Set default/placeholder values with labels
                if (_scoreText != null)
                {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                    _scoreText.text = "Score: 0";
#else
                    _scoreText.text = "Score: 0";
#endif
                }
                if (_depthText != null)
                {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                    _depthText.text = "Depth: 0";
#else
                    _depthText.text = "Depth: 0";
#endif
                }
                if (_streakText != null)
                {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                    _streakText.text = "Streak: 0";
#else
                    _streakText.text = "Streak: 0";
#endif
                }
            }

            // Enable canvas GameObject (it can be disabled initially)
            _gameOverCanvas.SetActive(true);
            
            // Verify canvas is actually enabled
            if (!_gameOverCanvas.activeInHierarchy)
            {
                Debug.LogError("[GameOverController] Canvas is not active in hierarchy after SetActive(true)! Parent might be disabled.");
            }

            // Ensure buttons are enabled and visible
            if (_playAgainButton != null)
            {
                _playAgainButton.gameObject.SetActive(true);
                Debug.Log($"[GameOverController] Play Again button enabled. Active: {_playAgainButton.gameObject.activeInHierarchy}, Interactable: {_playAgainButton.interactable}");
            }
            else
            {
                Debug.LogWarning("[GameOverController] Play Again button is null!");
            }

            if (_menuButton != null)
            {
                _menuButton.gameObject.SetActive(true);
                Debug.Log($"[GameOverController] Menu button enabled. Active: {_menuButton.gameObject.activeInHierarchy}, Interactable: {_menuButton.interactable}");
            }
            else
            {
                Debug.LogWarning("[GameOverController] Menu button is null!");
            }

            // Start fade-in animation if duration > 0
            if (_fadeInDuration > 0f && _canvasGroup != null)
            {
                StartCoroutine(FadeInCoroutine());
            }
            else
            {
                // Instant show
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 1f;
                    _canvasGroup.interactable = true;
                    _canvasGroup.blocksRaycasts = true;
                }
                else
                {
                    Debug.LogWarning("[GameOverController] CanvasGroup is null - cannot set alpha/interactable!");
                }
            }

            Debug.Log($"[GameOverController] Game Over screen shown. Canvas active: {_gameOverCanvas.activeInHierarchy}, CanvasGroup alpha: {(_canvasGroup != null ? _canvasGroup.alpha.ToString() : "null")}");
        }

        /// <summary>
        /// Hides the game over screen.
        /// </summary>
        public void HideGameOverScreen()
        {
            if (_gameOverCanvas != null)
            {
                _gameOverCanvas.SetActive(false);
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
            }

            Debug.Log("[GameOverController] Game Over screen hidden.");
        }

        /// <summary>
        /// Updates the stats display with data from the run.
        /// </summary>
        private void UpdateStatsDisplay(RunController run)
        {
            if (run == null)
            {
                Debug.LogWarning("[GameOverController] Cannot update stats - RunController is null!");
                return;
            }

            // Update score text with label
            if (_scoreText != null)
            {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                _scoreText.text = $"Score: {FormatScore(run.TotalScore)}";
#else
                _scoreText.text = $"Score: {FormatScore(run.TotalScore)}";
#endif
            }

            // Update depth text with label. Arcade runs show the level reached and,
            // once the campaign has been beaten, the campaign-complete status.
            if (_depthText != null)
            {
                string depthLine;
                if (run.IsEndlessArcadeMode)
                {
                    var endlessMode = FindObjectOfType<EndlessArcadeMode>();
                    int level = endlessMode != null
                        ? Mathf.Max(endlessMode.CurrentLevel, run.CurrentRound)
                        : run.CurrentRound;

                    var progression = FindObjectOfType<NeonRecall.Progression.ProgressionManager>();
                    bool campaignBeaten = progression != null && progression.CampaignBeaten;

                    depthLine = campaignBeaten
                        ? $"Level: {level}  -  CAMPAIGN COMPLETE"
                        : $"Level: {level}";
                }
                else
                {
                    depthLine = $"Depth: {run.CurrentDepth}";
                }

                _depthText.text = depthLine;
            }

            // Update streak text with label
            if (_streakText != null)
            {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                _streakText.text = $"Streak: {run.CurrentStreak}";
#else
                _streakText.text = $"Streak: {run.CurrentStreak}";
#endif
            }

            Debug.Log($"[GameOverController] Updated stats - Score: {run.TotalScore}, Depth: {run.CurrentDepth}, Streak: {run.CurrentStreak}");
        }

        /// <summary>
        /// Formats score with comma separators for readability.
        /// </summary>
        private string FormatScore(long score)
        {
            return score.ToString("N0"); // N0 format adds comma separators (e.g., 1,234,567)
        }

        /// <summary>
        /// Coroutine for fade-in animation.
        /// </summary>
        private IEnumerator FadeInCoroutine()
        {
            if (_canvasGroup == null)
                yield break;

            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = true;
            _canvasGroup.blocksRaycasts = true;

            float elapsed = 0f;
            while (elapsed < _fadeInDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / _fadeInDuration);
                _canvasGroup.alpha = t;
                yield return null;
            }

            _canvasGroup.alpha = 1f;
        }

        /// <summary>
        /// Called when Play Again button is clicked.
        /// Restarts the game with the same difficulty/mode.
        /// </summary>
        private void OnPlayAgainClicked()
        {
            Debug.Log("[GameOverController] Play Again button clicked.");

            // Hide game over screen first
            HideGameOverScreen();

            // Wait a frame to ensure UI is hidden
            StartCoroutine(PlayAgainCoroutine());
        }

        /// <summary>
        /// Coroutine to handle Play Again action after UI is hidden.
        /// </summary>
        private IEnumerator PlayAgainCoroutine()
        {
            yield return null; // Wait one frame

            // Try to find GameModeController if not already found
            if (_gameModeController == null)
            {
                _gameModeController = FindObjectOfType<GameModeController>();
            }

            // Use stored run configuration (since _lastRunData may be destroyed)
            if (_gameModeController != null)
            {
                Debug.Log($"[GameOverController] Restarting game - Mode: {_lastGameMode}, Profile: {(_lastDifficultyProfile != null ? _lastDifficultyProfile.name : "null")}");

                // Start a new run with the same difficulty profile
                if (_lastGameMode == GameMode.EndlessArcade && _lastDifficultyProfile != null)
                {
                    _gameModeController.StartEndlessArcadeRun(_lastDifficultyProfile);
                    Debug.Log($"[GameOverController] Started new Endless Arcade run with difficulty: {_lastDifficultyProfile.name}");
                }
                else if (_lastGameMode == GameMode.GuidedLevelProgression && _lastLevelConfig != null)
                {
                    _gameModeController.StartGuidedLevelRun(_lastLevelConfig);
                    Debug.Log($"[GameOverController] Started new Guided Level run: {_lastLevelConfig.levelName}");
                }
                else
                {
                    Debug.LogError($"[GameOverController] Cannot restart game - invalid mode ({_lastGameMode}) or missing config (Profile: {(_lastDifficultyProfile != null ? "ok" : "null")}, Level: {(_lastLevelConfig != null ? "ok" : "null")})!");
                }
            }
            else
            {
                Debug.LogError("[GameOverController] Cannot restart game - _gameModeController is null!");
            }
        }

        /// <summary>
        /// Called when Menu button is clicked.
        /// Returns to the main menu (shows difficulty selection buttons).
        /// </summary>
        private void OnMenuClicked()
        {
            Debug.Log("[GameOverController] Menu button clicked.");

            // Hide game over screen
            HideGameOverScreen();

            // Try to find GameModeController if not already found
            if (_gameModeController == null)
            {
                _gameModeController = FindObjectOfType<GameModeController>();
                if (_gameModeController != null)
                {
                    Debug.Log("[GameOverController] Found GameModeController on button click.");
                }
            }

            // Return to main menu by ending the run (if not already ended) and showing difficulty buttons
            if (_gameModeController != null)
            {
                // The HUD (and pause button) only hide on a NotStarted status. The run
                // usually already ended (status Failed) by the time the Game Over
                // screen shows, so publish the transition explicitly.
                RunController currentRun = _gameModeController.CurrentRun;
                if (currentRun != null)
                {
                    currentRun.SetStatus(RunStatus.NotStarted);
                }
                else
                {
                    EventBus.PublishRunStatusChanged(RunStatus.NotStarted);
                }

                // End the current run (cleans up board, resets systems, etc.)
                // This is safe to call even if the run already ended - it checks for null
                _gameModeController.EndRun();
                
                // Show the difficulty selection buttons (main menu UI)
                // This will also start menu music
                _gameModeController.ShowDifficultyButtons();
                
                Debug.Log("[GameOverController] Returned to main menu - run ended, difficulty buttons shown, menu music started.");
            }
            else
            {
                Debug.LogError("[GameOverController] Cannot return to menu - GameModeController is null!");
                Debug.LogError("[GameOverController] The main menu is UI in the same scene, not a separate scene.");
            }
        }

        /// <summary>
        /// TEST METHOD: Call this from Inspector to test if the game over screen can be shown.
        /// This helps verify the setup is correct.
        /// </summary>
        [ContextMenu("Test Show Game Over Screen")]
        public void TestShowGameOverScreen()
        {
            Debug.Log("[GameOverController] TEST: Manually showing game over screen...");
            
            // Create a dummy RunController for testing
            GameObject testRunObj = new GameObject("TestRunController");
            RunController testRun = testRunObj.AddComponent<RunController>();
            
            // Initialize with dummy data
            DifficultyProfile testProfile = ScriptableObject.CreateInstance<DifficultyProfile>();
            testRun.Initialize(GameMode.EndlessArcade, testProfile, null);
            testRun.AddScore(12345);
            testRun.IncrementDepth();
            testRun.IncrementDepth();
            testRun.IncrementStreak();
            testRun.IncrementStreak();
            testRun.IncrementStreak();
            
            ShowGameOverScreen(testRun);
            
            Debug.Log("[GameOverController] TEST: If you can see the game over screen now, the setup is correct!");
        }
    }
}

