namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Interface for power-up behavior.
    /// </summary>
    public interface IPowerUp
    {
        void Activate(UnityEngine.GameObject target);
        void Deactivate();
        void UpdateEffect(float deltaTime);
        bool IsActive { get; }
        float RemainingDuration { get; }
    }
}

