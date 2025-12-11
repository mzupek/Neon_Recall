using NeonRecall.Game.Pattern;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Rewind power-up replays the last sequence step.
    /// Gives player another chance to see the pattern.
    /// </summary>
    [CreateAssetMenu(fileName = "RewindPowerUp", menuName = "Neon Recall/PowerUps/Rewind Power Up")]
    public class RewindPowerUp : PowerUpBase
    {
        private PatternManager _patternManager;

        protected override void OnActivate()
        {
            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();

            EventBus.PublishPowerUpActivated(this);
        }

        protected override void OnDeactivate()
        {
            EventBus.PublishPowerUpExpired(this);
        }

        public void RewindLastStep()
        {
            if (!isActive || _patternManager == null) return;

            // Replay the current pattern
            var sequence = _patternManager.CurrentPattern;
            if (sequence.Count > 0)
            {
                // Trigger replay of pattern from PatternManager
                _patternManager.StartPatternPlayback();
            }
        }
    }
}

