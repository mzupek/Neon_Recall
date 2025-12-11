using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Shield power-up prevents failure on wrong input.
    /// Absorbs one mistake before deactivating.
    /// </summary>
    [CreateAssetMenu(fileName = "ShieldPowerUp", menuName = "Neon Recall/PowerUps/Shield Power Up")]
    public class ShieldPowerUp : PowerUpBase
    {
        private bool _hasAbsorbedHit = false;

        protected override void OnActivate()
        {
            _hasAbsorbedHit = false;
            EventBus.PublishPowerUpActivated(this);
        }

        protected override void OnDeactivate()
        {
            EventBus.PublishPowerUpExpired(this);
        }

        public bool AbsorbFailure()
        {
            if (!isActive) return false;

            if (!_hasAbsorbedHit)
            {
                _hasAbsorbedHit = true;
                return true;
            }

            Deactivate();
            return false;
        }
    }
}

