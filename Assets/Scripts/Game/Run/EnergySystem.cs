using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Game.Run
{
    /// <summary>
    /// The Endless Arcade life resource: correct play fills it, mistakes drain it,
    /// and the run ends when it hits zero. Kept separate from score so score stays
    /// a pure skill measure while energy is the survival resource.
    /// </summary>
    public class EnergySystem : MonoBehaviour
    {
        [Header("Tuning")]
        [Tooltip("Energy cap.")]
        [SerializeField] private int _maxEnergy = 100;
        [Tooltip("Energy at the start of a run.")]
        [SerializeField] private int _startEnergy = 100;
        [Tooltip("Energy gained for each completed sequence.")]
        [SerializeField] private int _gainPerSequence = 10;
        [Tooltip("Energy lost for each mistake.")]
        [SerializeField] private int _drainPerMistake = 30;

        private int _currentEnergy;
        private bool _enabledForRun = false;

        public int CurrentEnergy => _currentEnergy;
        public int MaxEnergy => _maxEnergy;
        /// <summary>True only during runs that use energy as the life resource (Endless Arcade).</summary>
        public bool EnabledForRun => _enabledForRun;

        /// <summary>
        /// Called at the start of an Endless Arcade run. Fills the bar and enables
        /// mistake absorption for this run.
        /// </summary>
        public void BeginRun()
        {
            _enabledForRun = true;
            _currentEnergy = Mathf.Clamp(_startEnergy, 1, _maxEnergy);
            Publish();
            Debug.Log($"[EnergySystem] Run started with {_currentEnergy}/{_maxEnergy} energy.");
        }

        /// <summary>
        /// Disables energy for runs that don't use it (e.g. Guided levels).
        /// </summary>
        public void DisableForRun()
        {
            _enabledForRun = false;
        }

        /// <summary>
        /// Reward for completing a sequence.
        /// </summary>
        public void OnSequenceCompleted()
        {
            Add(_gainPerSequence);
        }

        /// <summary>
        /// External refill (e.g. Extra Life power-up).
        /// </summary>
        public void Refill(int amount)
        {
            Add(Mathf.Max(0, amount));
        }

        /// <summary>
        /// Drains the mistake cost. Returns true if the player survives (energy left),
        /// false if the bar is empty and the run should end.
        /// </summary>
        public bool TryAbsorbMistake()
        {
            _currentEnergy = Mathf.Max(0, _currentEnergy - _drainPerMistake);
            Publish();
            bool survived = _currentEnergy > 0;
            Debug.Log($"[EnergySystem] Mistake drained {_drainPerMistake} energy -> {_currentEnergy}/{_maxEnergy}. Survived: {survived}");
            return survived;
        }

        private void Add(int amount)
        {
            int oldEnergy = _currentEnergy;
            _currentEnergy = Mathf.Clamp(_currentEnergy + amount, 0, _maxEnergy);
            if (_currentEnergy != oldEnergy)
            {
                Publish();
            }
        }

        private void Publish()
        {
            EventBus.PublishEnergyChanged(_currentEnergy, _maxEnergy);
        }
    }
}
