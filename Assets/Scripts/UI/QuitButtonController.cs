using NeonRecall.Game.Modes;
using NeonRecall.Game.Run;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Controller for the quit button in the HUD.
    /// Ends the current run and shows the difficulty selection menu again.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class QuitButtonController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameModeController _gameModeController;

        private Button _button;

        private void Awake()
        {
            _button = GetComponent<Button>();

            // Auto-find GameModeController if not assigned
            if (_gameModeController == null)
            {
                _gameModeController = FindObjectOfType<GameModeController>();
            }

            // Subscribe to button click
            if (_button != null)
            {
                _button.onClick.AddListener(OnQuitClicked);
            }
            else
            {
                Debug.LogError($"[QuitButtonController] Button component not found on {gameObject.name}!");
            }
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(OnQuitClicked);
            }
        }

        /// <summary>
        /// Called when the quit button is clicked.
        /// Ends the current run and returns to the difficulty selection menu.
        /// </summary>
        private void OnQuitClicked()
        {
            Debug.Log("[QuitButtonController] Quit button clicked - ending run and returning to menu.");

            if (_gameModeController == null)
            {
                Debug.LogError("[QuitButtonController] Cannot quit - GameModeController is null!");
                return;
            }

            // Get current run before ending it
            RunController currentRun = _gameModeController.CurrentRun;
            
            // Set run status to NotStarted first (triggers HUD hiding)
            if (currentRun != null)
            {
                currentRun.SetStatus(RunStatus.NotStarted);
            }

            // End the current run (cleans up board, run controller, etc.)
            _gameModeController.EndRun();

            // Show difficulty buttons again
            _gameModeController.ShowDifficultyButtons();
        }
    }
}

