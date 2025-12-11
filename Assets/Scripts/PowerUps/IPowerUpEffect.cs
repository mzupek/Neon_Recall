namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Interface for power-up effects that modify gameplay behavior.
    /// </summary>
    public interface IPowerUpEffect
    {
        void ApplyEffect();
        void RemoveEffect();
    }
}

