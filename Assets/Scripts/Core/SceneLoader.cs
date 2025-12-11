using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeonRecall.Core
{
    /// <summary>
    /// Handles scene loading and transitions.
    /// Provides async loading support for smooth transitions.
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        [SerializeField] private string _mainMenuSceneName = "MainMenu";
        [SerializeField] private string _gameplaySceneName = "Gameplay";
        [SerializeField] private string _worldSelectSceneName = "WorldSelect";
        [SerializeField] private string _settingsSceneName = "Settings";

        public void LoadMainMenu()
        {
            LoadScene(_mainMenuSceneName);
        }

        public void LoadGameplay()
        {
            LoadScene(_gameplaySceneName);
        }

        public void LoadWorldSelect()
        {
            LoadScene(_worldSelectSceneName);
        }

        public void LoadSettings()
        {
            LoadScene(_settingsSceneName);
        }

        public void LoadScene(string sceneName)
        {
            SceneManager.LoadScene(sceneName);
        }

        public void LoadSceneAsync(string sceneName)
        {
            SceneManager.LoadSceneAsync(sceneName);
        }

        public void ReloadCurrentScene()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}

