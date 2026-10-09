using NeonRecall.Game.Pattern;
using NeonRecall.Scoring;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Core
{
    /// <summary>
    /// Manages game state transitions and state-based behavior.
    /// Implements a state machine pattern for game flow control.
    /// Handles Menu → Game → Game Over flow with system resets.
    /// </summary>
    public class GameStateManager : Singleton<GameStateManager>
    {
        [SerializeField] private GameState _currentState = GameState.Menu;

        [Header("System References")]
        [SerializeField] private PatternManager _patternManager;
        [SerializeField] private ScoringSystem _scoringSystem;

        public GameState CurrentState => _currentState;

        public event System.Action<GameState> OnStateChanged;
        public event System.Action OnGamePaused;
        public event System.Action OnGameResumed;
        public event System.Action OnMenuEntered;
        public event System.Action OnGameplayStarted;
        public event System.Action OnGameOverTriggered;

        protected override void Awake()
        {
            base.Awake();
            
            // Auto-find system references if not assigned
            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();

            if (_scoringSystem == null)
                _scoringSystem = FindObjectOfType<ScoringSystem>();
        }

        public void ChangeState(GameState newState)
        {
            if (_currentState == newState) return;

            GameState previousState = _currentState;
            _currentState = newState;

            HandleStateExit(previousState);
            HandleStateEnter(newState, previousState);

            OnStateChanged?.Invoke(newState);
            EventBus.PublishStateChanged(newState);
        }

        public void PauseGame()
        {
            if (_currentState == GameState.Playing)
            {
                ChangeState(GameState.Paused);
                Time.timeScale = 0f;
                OnGamePaused?.Invoke();
                EventBus.PublishGamePaused();
            }
        }

        public void ResumeGame()
        {
            
            if (_currentState == GameState.Paused)
            {
                ChangeState(GameState.Playing);
                Time.timeScale = 1f;
                
                OnGameResumed?.Invoke();
                EventBus.PublishGameResumed();
            }
            else
            {
            }
        }

        public void TriggerFailure()
        {
            ChangeState(GameState.GameOver);
        }

        public void TriggerVictory()
        {
            ChangeState(GameState.Victory);
        }

        private void HandleStateEnter(GameState state, GameState previousState)
        {
            switch (state)
            {
                case GameState.Menu:
                    // Initialize menu systems
                    ResetGameSystems();
                    OnMenuEntered?.Invoke();
                    Debug.Log("[GameStateManager] Entered Menu state.");
                    break;
                case GameState.Playing:
                    // Initialize gameplay systems - but NOT when resuming from pause:
                    // unpausing must continue the run in place (mid-sequence playback,
                    // current pattern, score) instead of wiping it.
                    if (previousState != GameState.Paused)
                    {
                        ResetGameSystems();
                        Debug.Log("[GameStateManager] Entered Playing state - systems reset.");
                    }
                    else
                    {
                        Debug.Log("[GameStateManager] Resumed Playing state from pause - systems preserved.");
                    }
                    OnGameplayStarted?.Invoke();
                    break;
                case GameState.Paused:
                    // Pause systems
                    Debug.Log("[GameStateManager] Entered Paused state.");
                    break;
                case GameState.GameOver:
                    // Handle game over
                    OnGameOverTriggered?.Invoke();
                    Debug.Log("[GameStateManager] Entered GameOver state.");
                    break;
                case GameState.Victory:
                    // Handle victory
                    Debug.Log("[GameStateManager] Entered Victory state.");
                    break;
            }
        }

        private void HandleStateExit(GameState state)
        {
            switch (state)
            {
                case GameState.Menu:
                    // Cleanup menu systems
                    Debug.Log("[GameStateManager] Exited Menu state.");
                    break;
                case GameState.Playing:
                    // Cleanup gameplay systems
                    Debug.Log("[GameStateManager] Exited Playing state.");
                    break;
                case GameState.Paused:
                    // Resume systems
                    Debug.Log("[GameStateManager] Exited Paused state.");
                    break;
                case GameState.GameOver:
                    // Cleanup game over state
                    Debug.Log("[GameStateManager] Exited GameOver state.");
                    break;
                case GameState.Victory:
                    // Cleanup victory state
                    Debug.Log("[GameStateManager] Exited Victory state.");
                    break;
            }
        }

        /// <summary>
        /// Resets all game systems (PatternManager, ScoringSystem, etc.).
        /// Called when transitioning to Menu or Playing states.
        /// </summary>
        private void ResetGameSystems()
        {
            // Reset PatternManager
            if (_patternManager != null)
            {
                _patternManager.ResetPattern();
                Debug.Log("[GameStateManager] PatternManager reset.");
            }

            // Reset ScoringSystem
            if (_scoringSystem != null)
            {
                _scoringSystem.ResetScore();
                Debug.Log("[GameStateManager] ScoringSystem reset.");
            }

            // TODO: Reset other systems as needed (PowerUpManager, etc.)
        }
    }
}

