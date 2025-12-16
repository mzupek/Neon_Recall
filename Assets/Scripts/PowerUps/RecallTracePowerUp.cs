using NeonRecall.Game.Visuals;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Recall Trace power-up toggles the path visualizer on/off.
    /// Hard mode only - allows enabling Recall Trace when disabled by default.
    /// </summary>
    [CreateAssetMenu(fileName = "RecallTracePowerUp", menuName = "Neon Recall/PowerUps/Recall Trace Power Up")]
    public class RecallTracePowerUp : PowerUpBase
    {
        private BoardVisualsController _visualsController;
        private bool _wasEnabledBeforeActivation = false;

        protected override void OnActivate()
        {
            _visualsController = FindObjectOfType<BoardVisualsController>();

            if (_visualsController != null)
            {
                // Store current state
                _wasEnabledBeforeActivation = _visualsController.ShouldShowPathVisualizer(0); // Check enabled state

                // Enable Recall Trace
                _visualsController.SetPathVisualizerEnabled(true);
                Debug.Log("[RecallTracePowerUp] Recall Trace enabled via power-up.");
            }

            EventBus.PublishPowerUpActivated(this);
        }

        protected override void OnDeactivate()
        {
            if (_visualsController != null)
            {
                // Restore previous state (or disable if it was disabled before)
                // For Hard mode, we typically want to disable it again after power-up expires
                _visualsController.SetPathVisualizerEnabled(false);
                Debug.Log("[RecallTracePowerUp] Recall Trace disabled after power-up expiration.");
            }

            EventBus.PublishPowerUpExpired(this);
        }

        /// <summary>
        /// Toggles Recall Trace on/off (for instant power-up).
        /// </summary>
        public void ToggleRecallTrace()
        {
            if (!isActive || _visualsController == null) return;

            bool currentState = _visualsController.ShouldShowPathVisualizer(0);
            _visualsController.SetPathVisualizerEnabled(!currentState);
            Debug.Log($"[RecallTracePowerUp] Recall Trace toggled: {!currentState}");
        }
    }
}

