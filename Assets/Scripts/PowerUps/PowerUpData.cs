using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// ScriptableObject configuration for power-ups.
    /// Contains power-up type, duration, and effect parameters.
    /// </summary>
    [CreateAssetMenu(fileName = "PowerUpData", menuName = "Neon Recall/PowerUps/Power Up Data")]
    public class PowerUpData : ScriptableObject
    {
        [Header("Basic Info")]
        [SerializeField] private string _powerUpName = "Power Up";
        [SerializeField] private Sprite _icon;
        [SerializeField] private float _duration = 5f;

        [Header("Effect Parameters")]
        [SerializeField] private PowerUpType _powerUpType;
        [SerializeField] private float _effectStrength = 1f;

        public string PowerUpName => _powerUpName;
        public Sprite Icon => _icon;
        public float Duration => _duration;
        public PowerUpType PowerUpType => _powerUpType;
        public float EffectStrength => _effectStrength;
    }

    public enum PowerUpType
    {
        Shield,
        Rewind,
        TempoFreeze,
        DoubleScore,
        SlowMotion,
        Reveal,
        SlowMo,
        Skip,
        ExtraLife,
        Undo,
        Predict
    }
}

