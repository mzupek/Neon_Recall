using NeonRecall.Game.Board;
using NeonRecall.Game.Input;
using NeonRecall.Game.Pattern;
using UnityEngine;

namespace NeonRecall.Game.Core
{
    /// <summary>
    /// Bridge between UI Start button and game systems.
    /// Handles the initial game start flow: spawns board, then starts first round.
    /// </summary>
    public class GameStarter : MonoBehaviour
    {
        [SerializeField] private BoardSpawner boardSpawner;
        [SerializeField] private PatternManager patternManager;
        [SerializeField] private InputManager inputManager;
        [SerializeField] private GameObject startButton;

        private void Awake()
        {
            if (boardSpawner == null)
                boardSpawner = FindObjectOfType<BoardSpawner>();

            if (patternManager == null)
                patternManager = FindObjectOfType<PatternManager>();

            if (inputManager == null)
                inputManager = FindObjectOfType<InputManager>();
        }

        /// <summary>
        /// Called by UI Start button to begin the game.
        /// Spawns the board, then starts the first round.
        /// </summary>
        public void StartGame()
        {
            Debug.Log("[GameStarter] Start button pressed. Spawning board and starting first round.");

            // Hide the Start button
            if (startButton != null)
                startButton.SetActive(false);

            // Disable input during board spawn and pattern playback
            if (inputManager != null)
                inputManager.SetInputEnabled(false);

            // Spawn the board first
            if (boardSpawner != null)
            {
                // Subscribe to board spawn event to start round after board is ready
                boardSpawner.OnBoardSpawned += OnBoardSpawned;
                boardSpawner.SpawnBoard();
            }
            else
            {
                Debug.LogError("[GameStarter] BoardSpawner reference is missing.");
            }
        }

        /// <summary>
        /// Called when board spawning is complete.
        /// Starts the first round.
        /// </summary>
        private void OnBoardSpawned()
        {
            // Unsubscribe from event
            if (boardSpawner != null)
            {
                boardSpawner.OnBoardSpawned -= OnBoardSpawned;
            }

            // Start the first round after board is spawned
            if (patternManager != null)
            {
                patternManager.StartNewRound();
            }
            else
            {
                Debug.LogError("[GameStarter] PatternManager reference is missing.");
            }
        }
    }
}

