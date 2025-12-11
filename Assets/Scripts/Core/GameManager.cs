using NeonRecall.Game.Board;
using NeonRecall.Game.Input;
using NeonRecall.Game.Pattern;
using NeonRecall.Scoring;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Core
{
    /// <summary>
    /// Central game manager coordinating all major systems.
    /// Acts as the main orchestrator for gameplay flow.
    /// </summary>
    public class GameManager : Singleton<GameManager>
    {
        [SerializeField] private GameStateManager _gameStateManager;
        [SerializeField] private BoardSpawner _boardSpawner;
        [SerializeField] private PatternManager _patternManager;
        [SerializeField] private InputManager _inputManager;
        [SerializeField] private ScoringSystem _scoringSystem;

        protected override void Awake()
        {
            base.Awake();
            InitializeSystems();
        }

        private void Start()
        {
            StartNewGame();
        }

        private void InitializeSystems()
        {
            // Ensure all systems are initialized in correct order
            if (_gameStateManager == null)
                _gameStateManager = GameStateManager.Instance;

            if (_boardSpawner == null)
                _boardSpawner = FindObjectOfType<BoardSpawner>();

            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();

            if (_inputManager == null)
                _inputManager = FindObjectOfType<InputManager>();

            if (_scoringSystem == null)
                _scoringSystem = FindObjectOfType<ScoringSystem>();
        }

        public void StartNewGame()
        {
            _gameStateManager.ChangeState(GameState.Menu);
            // Additional initialization logic
        }

        public void StartGameplay()
        {
            _gameStateManager.ChangeState(GameState.Playing);
            
            // BoardSpawner will spawn tiles automatically in Start()
            // Once board is spawned, start the pattern game
            if (_boardSpawner != null && _patternManager != null)
            {
                // Wait for board to spawn, then start pattern
                _patternManager.StartNewRound();
            }
        }

        public void RestartGame()
        {
            if (_scoringSystem != null)
            {
                _scoringSystem.ResetScore();
            }

            if (_patternManager != null)
            {
                _patternManager.ResetPattern();
            }

            StartGameplay();
        }
    }
}

