using System.Collections.Generic;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Manages power-up lifecycle, activation queue, and effect application.
    /// Coordinates power-up collection, activation, and expiration.
    /// </summary>
    public class PowerUpManager : MonoBehaviour
    {
        [SerializeField] private List<PowerUpBase> _activePowerUps = new List<PowerUpBase>();

        public List<PowerUpBase> ActivePowerUps => _activePowerUps;

        public event System.Action<PowerUpBase> OnPowerUpActivated;
        public event System.Action<PowerUpBase> OnPowerUpExpired;
        public event System.Action<PowerUpBase> OnPowerUpCollected;

        private void Update()
        {
            UpdateActivePowerUps(Time.deltaTime);
        }

        public void CollectPowerUp(PowerUpBase powerUp)
        {
            if (powerUp == null) return;

            OnPowerUpCollected?.Invoke(powerUp);
            EventBus.PublishPowerUpCollected(powerUp);
            ActivatePowerUp(powerUp);
        }

        public void ActivatePowerUp(PowerUpBase powerUp)
        {
            if (powerUp == null) return;

            powerUp.Activate(gameObject);
            _activePowerUps.Add(powerUp);

            OnPowerUpActivated?.Invoke(powerUp);
            EventBus.PublishPowerUpActivated(powerUp);
        }

        public void DeactivatePowerUp(PowerUpBase powerUp)
        {
            if (powerUp == null || !_activePowerUps.Contains(powerUp)) return;

            powerUp.Deactivate();
            _activePowerUps.Remove(powerUp);

            OnPowerUpExpired?.Invoke(powerUp);
            EventBus.PublishPowerUpExpired(powerUp);
        }

        public bool HasActivePowerUp(System.Type powerUpType)
        {
            return _activePowerUps.Exists(p => p.GetType() == powerUpType);
        }

        public T GetActivePowerUp<T>() where T : PowerUpBase
        {
            return _activePowerUps.Find(p => p is T) as T;
        }

        public bool CheckShield()
        {
            ShieldPowerUp shield = GetActivePowerUp<ShieldPowerUp>();
            if (shield != null && shield.IsActive)
            {
                return shield.AbsorbFailure();
            }
            return false;
        }

        private void UpdateActivePowerUps(float deltaTime)
        {
            for (int i = _activePowerUps.Count - 1; i >= 0; i--)
            {
                if (_activePowerUps[i] != null)
                {
                    _activePowerUps[i].UpdateEffect(deltaTime);
                    if (!_activePowerUps[i].IsActive)
                    {
                        _activePowerUps.RemoveAt(i);
                    }
                }
            }
        }
    }
}

