using NeonRecall.Game.Board;
using NeonRecall.Game.Config;
using NeonRecall.Game.Modes;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Controller for difficulty selection buttons (Easy, Normal, Hard).
    /// Calls GameModeController to start an Endless Arcade run with the assigned difficulty profile.
    /// Automatically hides when board spawns.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class DifficultyButtonController : MonoBehaviour
    {
        [Header("Difficulty Configuration")]
        [SerializeField] private DifficultyProfile _difficultyProfile;

        [Header("References")]
        [SerializeField] private GameModeController _gameModeController;

        private Button _button;
        private bool _isHidden = false;

        private void Awake()
        {
            _button = GetComponent<Button>();

            // Auto-find GameModeController if not assigned
            if (_gameModeController == null)
            {
                _gameModeController = FindObjectOfType<GameModeController>();
            }

            // Subscribe to button click
            if (_button != null && _gameModeController != null)
            {
                _button.onClick.AddListener(OnButtonClicked);
            }
            else
            {
                Debug.LogError($"[DifficultyButtonController] Missing required components on {gameObject.name}. " +
                              $"Button: {_button != null}, GameModeController: {_gameModeController != null}");
            }

            // Subscribe to board spawn event to hide button
            BoardSpawner boardSpawner = FindObjectOfType<BoardSpawner>();
            if (boardSpawner != null)
            {
                boardSpawner.OnBoardSpawned += OnBoardSpawned;
            }
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(OnButtonClicked);
            }

            // Unsubscribe from board spawn event
            BoardSpawner boardSpawner = FindObjectOfType<BoardSpawner>();
            if (boardSpawner != null)
            {
                boardSpawner.OnBoardSpawned -= OnBoardSpawned;
            }
        }

        /// <summary>
        /// Called when board spawns - hides this button.
        /// </summary>
        private void OnBoardSpawned()
        {
            HideButton();
        }

        /// <summary>
        /// Hides this button.
        /// </summary>
        private void HideButton()
        {
            if (!_isHidden && gameObject != null)
            {
                // Hide the entire Canvas (since each button is in its own Canvas)
                Transform canvasParent = transform.parent;
                while (canvasParent != null && canvasParent.GetComponent<Canvas>() == null)
                {
                    canvasParent = canvasParent.parent;
                }

                if (canvasParent != null)
                {
                    canvasParent.gameObject.SetActive(false);
                    Debug.Log($"[DifficultyButtonController] Hidden button canvas: {canvasParent.name}");
                }
                else
                {
                    // Fallback: hide just this button
                    gameObject.SetActive(false);
                    Debug.Log($"[DifficultyButtonController] Hidden button: {gameObject.name}");
                }

                _isHidden = true;
            }
        }

        /// <summary>
        /// Called when the button is clicked. Starts the game with the assigned difficulty profile.
        /// </summary>
        private void OnButtonClicked()
        {
            if (_difficultyProfile == null)
            {
                Debug.LogError($"[DifficultyButtonController] Cannot start game - difficulty profile is null on {gameObject.name}!");
                return;
            }

            if (_gameModeController == null)
            {
                Debug.LogError($"[DifficultyButtonController] Cannot start game - GameModeController is null!");
                return;
            }

            Debug.Log($"[DifficultyButtonController] Starting {_difficultyProfile.name} mode from button: {gameObject.name}");
            _gameModeController.StartEndlessArcadeRun(_difficultyProfile);
        }

        /// <summary>
        /// Sets the difficulty profile for this button (useful for runtime setup).
        /// </summary>
        public void SetDifficultyProfile(DifficultyProfile profile)
        {
            _difficultyProfile = profile;
        }
    }
}

