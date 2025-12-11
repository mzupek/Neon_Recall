using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Abstract base class for all power-ups.
    /// Provides common functionality for activation, duration tracking, and deactivation.
    /// </summary>
    public abstract class PowerUpBase : ScriptableObject, IPowerUp
    {
        [SerializeField] protected string powerUpName;
        [SerializeField] protected float duration;
        [SerializeField] protected Sprite icon;

        protected GameObject target;
        protected float remainingDuration;
        protected bool isActive = false;

        public bool IsActive => isActive;
        public float RemainingDuration => remainingDuration;
        public float Duration => duration;
        public string PowerUpName => powerUpName;
        public Sprite Icon => icon;

        public virtual void Activate(GameObject target)
        {
            this.target = target;
            remainingDuration = duration;
            isActive = true;
            OnActivate();
        }

        public virtual void Deactivate()
        {
            isActive = false;
            OnDeactivate();
            target = null;
        }

        public virtual void UpdateEffect(float deltaTime)
        {
            if (!isActive) return;

            remainingDuration -= deltaTime;
            if (remainingDuration <= 0f)
            {
                Deactivate();
            }
            else
            {
                OnUpdateEffect(deltaTime);
            }
        }

        protected abstract void OnActivate();
        protected abstract void OnDeactivate();
        protected virtual void OnUpdateEffect(float deltaTime) { }
    }
}

