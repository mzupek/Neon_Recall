using NeonRecall.Game.Run;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Extra Life power-up: instantly refills a chunk of the energy bar
    /// (the Endless Arcade life resource). In modes without an energy bar it
    /// falls back to one-time mistake forgiveness.
    /// </summary>
    [CreateAssetMenu(fileName = "ExtraLifePowerUp", menuName = "Neon Recall/PowerUps/Extra Life Power Up")]
    public class ExtraLifePowerUp : PowerUpBase
    {
        [Header("Energy Refill")]
        [Tooltip("Energy restored when activated (Endless Arcade energy bar).")]
        [SerializeField] private int _energyRefillAmount = 50;

        private bool _hasBeenUsed = false;

        protected override void OnActivate()
        {
            _hasBeenUsed = false;
            EventBus.PublishPowerUpActivated(this);

            // Endless Arcade: instant energy refill, then the power-up is consumed
            var energySystem = Object.FindObjectOfType<EnergySystem>();
            if (energySystem != null && energySystem.EnabledForRun)
            {
                energySystem.Refill(_energyRefillAmount);
                Debug.Log($"[ExtraLifePowerUp] Refilled {_energyRefillAmount} energy ({energySystem.CurrentEnergy}/{energySystem.MaxEnergy}).");
                Deactivate();
                return;
            }

            // Fallback (no energy bar this run): behave like a one-time mistake shield
            Debug.Log("[ExtraLifePowerUp] Extra Life activated. Next mistake will be forgiven.");
        }

        protected override void OnDeactivate()
        {
            EventBus.PublishPowerUpExpired(this);
            Debug.Log("[ExtraLifePowerUp] Extra Life expired.");
        }

        /// <summary>
        /// Uses the extra life to forgive a mistake (fallback path for modes
        /// without the energy bar). Returns true if the mistake was forgiven.
        /// </summary>
        public bool ForgiveMistake()
        {
            if (!isActive || _hasBeenUsed) return false;

            _hasBeenUsed = true;
            Debug.Log("[ExtraLifePowerUp] ✓ EXTRA LIFE USED! Mistake forgiven - run continues!");

            // Deactivate after use (one-time use per activation)
            Deactivate();

            return true;
        }

        public bool HasBeenUsed => _hasBeenUsed;
    }
}
