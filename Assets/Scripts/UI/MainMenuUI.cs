using NeonRecall.Core;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Main menu UI controller.
    /// Handles title screen, world selection navigation, and settings access.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [SerializeField] private Button _playButton;
        [SerializeField] private Button _worldSelectButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _quitButton;

        private SceneLoader _sceneLoader;

        private void Awake()
        {
            if (_sceneLoader == null)
                _sceneLoader = FindObjectOfType<SceneLoader>();

            if (_playButton != null)
                _playButton.onClick.AddListener(OnPlayClicked);

            if (_worldSelectButton != null)
                _worldSelectButton.onClick.AddListener(OnWorldSelectClicked);

            if (_settingsButton != null)
                _settingsButton.onClick.AddListener(OnSettingsClicked);

            if (_quitButton != null)
                _quitButton.onClick.AddListener(OnQuitClicked);
        }

        private void OnPlayClicked()
        {
            if (_sceneLoader != null)
            {
                _sceneLoader.LoadGameplay();
            }
        }

        private void OnWorldSelectClicked()
        {
            if (_sceneLoader != null)
            {
                _sceneLoader.LoadWorldSelect();
            }
        }

        private void OnSettingsClicked()
        {
            if (_sceneLoader != null)
            {
                _sceneLoader.LoadSettings();
            }
        }

        private void OnQuitClicked()
        {
            Application.Quit();
        }
    }
}

