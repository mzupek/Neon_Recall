using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Scoring
{
    /// <summary>
    /// Manages combo tracking and combo-based scoring bonuses.
    /// </summary>
    public class ComboSystem : MonoBehaviour
    {
        [SerializeField] private int _currentCombo = 0;
        [SerializeField] private int _maxCombo = 0;
        [SerializeField] private float _comboMultiplier = 1.1f;
        [SerializeField] private int _comboThreshold = 5;

        public int CurrentCombo => _currentCombo;
        public int MaxCombo => _maxCombo;
        public float ComboMultiplier => 1f + (_currentCombo / _comboThreshold) * (_comboMultiplier - 1f);

        public event System.Action<int> OnComboIncreased;
        public event System.Action OnComboBroken;

        public void IncrementCombo()
        {
            _currentCombo++;
            if (_currentCombo > _maxCombo)
            {
                _maxCombo = _currentCombo;
            }

            OnComboIncreased?.Invoke(_currentCombo);
            EventBus.PublishComboIncreased(_currentCombo);
        }

        public void BreakCombo()
        {
            if (_currentCombo > 0)
            {
                _currentCombo = 0;
                OnComboBroken?.Invoke();
            }
        }

        public void Reset()
        {
            _currentCombo = 0;
        }
    }
}

