using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Second Chance power-up provides mistake forgiveness.
    /// Increases mistake tolerance by 1 for the current run.
    /// </summary>
    [CreateAssetMenu(fileName = "SecondChancePowerUp", menuName = "Neon Recall/PowerUps/Second Chance Power Up")]
    public class SecondChancePowerUp : PowerUpBase
    {
        private bool _hasBeenUsed = false;

        protected override void OnActivate()
        {
            _hasBeenUsed = false;
            EventBus.PublishPowerUpActivated(this);
            Debug.Log("[SecondChancePowerUp] Second Chance activated. Next mistake will be forgiven.");
        }

        protected override void OnDeactivate()
        {
            EventBus.PublishPowerUpExpired(this);
            Debug.Log("[SecondChancePowerUp] Second Chance expired.");
        }

        /// <summary>
        /// Uses the second chance to forgive a mistake.
        /// Returns true if the mistake was forgiven, false if already used.
        /// </summary>
        public bool ForgiveMistake()
        {
            if (!isActive || _hasBeenUsed) return false;

            _hasBeenUsed = true;
            Debug.Log("[SecondChancePowerUp] Mistake forgiven via Second Chance power-up.");
            
            // Deactivate after use
            Deactivate();
            
            return true;
        }

        public bool HasBeenUsed => _hasBeenUsed;
    }
}

