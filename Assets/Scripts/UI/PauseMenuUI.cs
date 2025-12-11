using NeonRecall.Core;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Pause menu UI controller.
    /// Handles resume, restart, and return to menu functionality.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _mainMenuButton;
        [SerializeField] private GameObject _pausePanel;

        private GameStateManager _gameStateManager;
        private GameManager _gameManager;
        private SceneLoader _sceneLoader;

        private void Awake()
        {
            if (_gameStateManager == null)
                _gameStateManager = GameStateManager.Instance;

            if (_gameManager == null)
                _gameManager = GameManager.Instance;

            if (_sceneLoader == null)
                _sceneLoader = FindObjectOfType<SceneLoader>();

            if (_resumeButton != null)
                _resumeButton.onClick.AddListener(OnResumeClicked);

            if (_restartButton != null)
                _restartButton.onClick.AddListener(OnRestartClicked);

            if (_mainMenuButton != null)
                _mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        }

        private void OnEnable()
        {
            EventBus.OnGamePaused += ShowPauseMenu;
            EventBus.OnGameResumed += HidePauseMenu;
        }

        private void OnDisable()
        {
            EventBus.OnGamePaused -= ShowPauseMenu;
            EventBus.OnGameResumed -= HidePauseMenu;
        }

        private void ShowPauseMenu()
        {
            if (_pausePanel != null)
            {
                _pausePanel.SetActive(true);
            }
        }

        private void HidePauseMenu()
        {
            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }
        }

        private void OnResumeClicked()
        {
            if (_gameStateManager != null)
            {
                _gameStateManager.ResumeGame();
            }
        }

        private void OnRestartClicked()
        {
            if (_gameManager != null)
            {
                _gameManager.RestartGame();
            }

            HidePauseMenu();
        }

        private void OnMainMenuClicked()
        {
            if (_sceneLoader != null)
            {
                _sceneLoader.LoadMainMenu();
            }
        }
    }
}

