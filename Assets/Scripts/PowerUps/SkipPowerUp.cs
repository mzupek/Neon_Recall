using NeonRecall.Game.Pattern;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Skip power-up completes the current round instantly.
    /// Advances progression normally and fires completion events.
    /// </summary>
    [CreateAssetMenu(fileName = "SkipPowerUp", menuName = "Neon Recall/PowerUps/Skip Power Up")]
    public class SkipPowerUp : PowerUpBase
    {
        private PatternManager _patternManager;

        protected override void OnActivate()
        {
            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();

            if (_patternManager != null)
            {
                // Skip the current round - this will trigger normal completion logic
                // This will increment depth, update score, and trigger all normal round completion events
                _patternManager.SkipRound();
                Debug.Log("[SkipPowerUp] ✓ Round skipped via power-up. Depth will increment automatically.");
            }
            else
            {
                Debug.LogWarning("[SkipPowerUp] PatternManager not found!");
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


