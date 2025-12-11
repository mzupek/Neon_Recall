using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Core
{
    /// <summary>
    /// Manages game state transitions and state-based behavior.
    /// Implements a state machine pattern for game flow control.
    /// </summary>
    public class GameStateManager : Singleton<GameStateManager>
    {
        [SerializeField] private GameState _currentState = GameState.Menu;

        public GameState CurrentState => _currentState;

        public event System.Action<GameState> OnStateChanged;
        public event System.Action OnGamePaused;
        public event System.Action OnGameResumed;

        protected override void Awake()
        {
            base.Awake();
        }

        public void ChangeState(GameState newState)
        {
            if (_currentState == newState) return;

            GameState previousState = _currentState;
            _currentState = newState;

            HandleStateExit(previousState);
            HandleStateEnter(newState);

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
        }

        public void TriggerFailure()
        {
            ChangeState(GameState.GameOver);
        }

        public void TriggerVictory()
        {
            ChangeState(GameState.Victory);
        }

        private void HandleStateEnter(GameState state)
        {
            switch (state)
            {
                case GameState.Menu:
                    // Initialize menu systems
                    break;
                case GameState.Playing:
                    // Initialize gameplay systems
                    break;
                case GameState.Paused:
                    // Pause systems
                    break;
                case GameState.GameOver:
                    // Handle game over
                    break;
                case GameState.Victory:
                    // Handle victory
                    break;
            }
        }

        private void HandleStateExit(GameState state)
        {
            switch (state)
            {
                case GameState.Menu:
                    // Cleanup menu systems
                    break;
                case GameState.Playing:
                    // Cleanup gameplay systems
                    break;
                case GameState.Paused:
                    // Resume systems
                    break;
                case GameState.GameOver:
                    // Cleanup game over state
                    break;
                case GameState.Victory:
                    // Cleanup victory state
                    break;
            }
        }
    }
}

