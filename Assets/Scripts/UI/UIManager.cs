using UnityEngine;

namespace NeonRecall.UI
{
    /// <summary>
    /// Central UI manager coordinating all UI systems.
    /// Manages UI state transitions and screen overlays.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [SerializeField] private MainMenuUI _mainMenuUI;
        [SerializeField] private GameplayUI _gameplayUI;
        [SerializeField] private PauseMenuUI _pauseMenuUI;
        [SerializeField] private ScoreDisplay _scoreDisplay;
        [SerializeField] private PowerUpUI _powerUpUI;

        public MainMenuUI MainMenuUI => _mainMenuUI;
        public GameplayUI GameplayUI => _gameplayUI;
        public PauseMenuUI PauseMenuUI => _pauseMenuUI;
        public ScoreDisplay ScoreDisplay => _scoreDisplay;
        public PowerUpUI PowerUpUI => _powerUpUI;

        private void Awake()
        {
            // Ensure all UI components are initialized
            if (_mainMenuUI == null)
                _mainMenuUI = FindObjectOfType<MainMenuUI>();

            if (_gameplayUI == null)
                _gameplayUI = FindObjectOfType<GameplayUI>();

            if (_pauseMenuUI == null)
                _pauseMenuUI = FindObjectOfType<PauseMenuUI>();

            if (_scoreDisplay == null)
                _scoreDisplay = FindObjectOfType<ScoreDisplay>();

            if (_powerUpUI == null)
                _powerUpUI = FindObjectOfType<PowerUpUI>();
        }

        public void ShowMainMenu()
        {
            if (_mainMenuUI != null)
                _mainMenuUI.gameObject.SetActive(true);
            if (_gameplayUI != null)
                _gameplayUI.gameObject.SetActive(false);
        }

        public void ShowGameplayUI()
        {
            if (_mainMenuUI != null)
                _mainMenuUI.gameObject.SetActive(false);
            if (_gameplayUI != null)
                _gameplayUI.gameObject.SetActive(true);
        }
    }
}

