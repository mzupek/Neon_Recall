using NeonRecall.Game.Input;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Undo power-up reverts the last incorrect input.
    /// Allows player to correct a mistake by undoing the last tap.
    /// </summary>
    [CreateAssetMenu(fileName = "UndoPowerUp", menuName = "Neon Recall/PowerUps/Undo Power Up")]
    public class UndoPowerUp : PowerUpBase
    {
        private InputManager _inputManager;

        protected override void OnActivate()
        {
            if (_inputManager == null)
                _inputManager = FindObjectOfType<InputManager>();

            if (_inputManager != null)
            {
                // Trigger undo of last input
                bool undone = _inputManager.UndoLastInput();
                if (undone)
                {
                    Debug.Log("[UndoPowerUp] Last input undone successfully.");
                }
                else
                {
                    Debug.LogWarning("[UndoPowerUp] No input to undo or undo failed.");
                }
            }
            else
            {
                Debug.LogWarning("[UndoPowerUp] InputManager not found!");
            }

            // Deactivate immediately after use (one-time use)
            Deactivate();

            EventBus.PublishPowerUpActivated(this);
        }

        protected override void OnDeactivate()
        {
            EventBus.PublishPowerUpExpired(this);
        }
    }
}


