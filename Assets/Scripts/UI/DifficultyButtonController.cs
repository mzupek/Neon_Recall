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
        [Tooltip("Optional: EndlessArcadeMenuController to notify when difficulty is selected (for new menu flow).")]
        [SerializeField] private EndlessArcadeMenuController _endlessArcadeMenuController;

        private Button _button;
        private bool _isHidden = false;

        private void OnEnable()
        {
            // Self-heal: Awake only runs once, so if any menu-restore logic
            // reactivates this retired button later, hide it again immediately.
            gameObject.SetActive(false);
        }

        private void Awake()
        {
            // Difficulty buttons are retired: ramping is baked into the arcade
            // campaign progression, so this button hides itself (no scene surgery).
            gameObject.SetActive(false);

            _button = GetComponent<Button>();

            // Auto-find GameModeController if not assigned
            if (_gameModeController == null)
            {
                _gameModeController = FindObjectOfType<GameModeController>();
            }

            // Auto-find EndlessArcadeMenuController if not assigned (optional)
            if (_endlessArcadeMenuController == null)
            {
                _endlessArcadeMenuController = FindObjectOfType<EndlessArcadeMenuController>();
            }

            // Subscribe to button click
            if (_button != null)
            {
                // If EndlessArcadeMenuController exists, use new flow (notify menu controller)
                // Otherwise, use old flow (directly start game)
                if (_endlessArcadeMenuController != null)
                {
                    _button.onClick.AddListener(OnDifficultySelected);
                }
                else if (_gameModeController != null)
            {
                _button.onClick.AddListener(OnButtonClicked);
            }
            else
            {
                Debug.LogError($"[DifficultyButtonController] Missing required components on {gameObject.name}. " +
                              $"Button: {_button != null}, GameModeController: {_gameModeController != null}");
                }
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
                _button.onClick.RemoveAllListeners();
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
        /// Called when difficulty is selected (new flow - notifies EndlessArcadeMenuController).
        /// </summary>
        private void OnDifficultySelected()
        {
            if (_difficultyProfile == null)
            {
                Debug.LogError($"[DifficultyButtonController] Cannot select difficulty - difficulty profile is null on {gameObject.name}!");
                return;
            }

            if (_endlessArcadeMenuController != null)
            {
                _endlessArcadeMenuController.OnDifficultySelected(_difficultyProfile);
                Debug.Log($"[DifficultyButtonController] Difficulty selected: {_difficultyProfile.name}");
            }
            else
            {
                // Fallback to old flow
                OnButtonClicked();
            }
        }

        /// <summary>
        /// Called when the button is clicked. Starts the game with the assigned difficulty profile.
        /// Used for backward compatibility (old flow).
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

