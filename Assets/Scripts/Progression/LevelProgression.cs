using NeonRecall.Scoring;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Progression
{
    /// <summary>
    /// Tracks level completion and progression milestones.
    /// Manages sequence completion tracking and level advancement.
    /// </summary>
    public class LevelProgression : MonoBehaviour
    {
        [SerializeField] private int _currentLevel = 1;
        [SerializeField] private int _sequencesCompleted = 0;
        [SerializeField] private int _sequencesRequiredForNextLevel = 5;

        public int CurrentLevel => _currentLevel;
        public int SequencesCompleted => _sequencesCompleted;
        public int SequencesRequiredForNextLevel => _sequencesRequiredForNextLevel;

        public event System.Action<int> OnLevelUp;
        public event System.Action OnLevelCompleted;

        public void OnSequenceCompleted()
        {
            _sequencesCompleted++;

            if (_sequencesCompleted >= _sequencesRequiredForNextLevel)
            {
                AdvanceLevel();
            }

            OnLevelCompleted?.Invoke();
            EventBus.PublishLevelCompleted();
        }

        public void AdvanceLevel()
        {
            _currentLevel++;
            _sequencesCompleted = 0;
            _sequencesRequiredForNextLevel = Mathf.RoundToInt(_sequencesRequiredForNextLevel * 1.2f);

            OnLevelUp?.Invoke(_currentLevel);
        }

        public void Reset()
        {
            _currentLevel = 1;
            _sequencesCompleted = 0;
            _sequencesRequiredForNextLevel = 5;
        }
    }
}

