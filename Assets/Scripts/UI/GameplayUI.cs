using NeonRecall.Core;
using NeonRecall.Game.Pattern;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Gameplay UI overlay showing score, sequence counter, and pause button.
    /// Manages in-game UI elements during gameplay.
    /// </summary>
    public class GameplayUI : MonoBehaviour
    {
        [SerializeField] private Button _pauseButton;
        [SerializeField] private GameObject _pauseMenuPanel;
        [SerializeField] private Text _sequenceCounterText;

        private GameStateManager _gameStateManager;
        private PatternManager _patternManager;

        private void Awake()
        {
            if (_gameStateManager == null)
                _gameStateManager = GameStateManager.Instance;

            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();

            if (_pauseButton != null)
                _pauseButton.onClick.AddListener(OnPauseClicked);
        }

        private void OnEnable()
        {
            if (_patternManager != null)
            {
                _patternManager.OnStateChanged += UpdateUI;
            }
        }

        private void OnDisable()
        {
            if (_patternManager != null)
            {
                _patternManager.OnStateChanged -= UpdateUI;
            }
        }

        private void UpdateUI(PatternManager.RoundState state)
        {
            if (_sequenceCounterText != null && _patternManager != null)
            {
                _sequenceCounterText.text = $"Round: {_patternManager.CurrentRound} | Sequence: {_patternManager.CurrentPattern.Count}";
            }
        }

        private void OnPauseClicked()
        {
            if (_gameStateManager != null)
            {
                _gameStateManager.PauseGame();
            }

            if (_pauseMenuPanel != null)
            {
                _pauseMenuPanel.SetActive(true);
            }
        }
    }
}

