using NeonRecall.Rhythm;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Scoring
{
    /// <summary>
    /// Manages score calculation, multiplier management, and score tracking.
    /// Coordinates with ComboSystem and RhythmTimingManager for scoring.
    /// </summary>
    public class ScoringSystem : MonoBehaviour, IScoreCalculator
    {
        [SerializeField] private ComboSystem _comboSystem;
        [SerializeField] private RhythmTimingManager _rhythmTimingManager;
        [SerializeField] private ScoreData _scoreData = new ScoreData();

        private int _currentScore = 0;

        public int CurrentScore => _currentScore;
        public ScoreData ScoreData => _scoreData;

        public event System.Action<int> OnScoreUpdated;
        public event System.Action OnHighScoreBeaten;

        private void Awake()
        {
            if (_comboSystem == null)
                _comboSystem = GetComponent<ComboSystem>();

            if (_rhythmTimingManager == null)
                _rhythmTimingManager = FindObjectOfType<RhythmTimingManager>();

            _scoreData = new ScoreData();
        }

        public void AddPoints(int points)
        {
            if (_comboSystem != null)
            {
                int comboMultipliedPoints = Mathf.RoundToInt(points * _comboSystem.ComboMultiplier);
                _currentScore += comboMultipliedPoints;
            }
            else
            {
                _currentScore += points;
            }

            _scoreData.currentScore = _currentScore;
            _scoreData.UpdateHighScore();

            if (_currentScore > _scoreData.highScore)
            {
                OnHighScoreBeaten?.Invoke();
                EventBus.PublishHighScoreBeaten();
            }

            OnScoreUpdated?.Invoke(_currentScore);
            EventBus.PublishScoreUpdated(_currentScore);
        }

        public void AddComboPoints(int basePoints, int combo)
        {
            float multiplier = 1f + (combo * 0.1f);
            int points = Mathf.RoundToInt(basePoints * multiplier);
            AddPoints(points);
        }

        public void AddTimingScore(TimingResult timingResult)
        {
            if (_rhythmTimingManager != null)
            {
                float score = _rhythmTimingManager.GetTimingScore(timingResult);
                AddPoints(Mathf.RoundToInt(score));

                if (timingResult == TimingResult.Perfect)
                {
                    _scoreData.perfectCount++;
                    _comboSystem?.IncrementCombo();
                }
                else if (timingResult == TimingResult.Good)
                {
                    _scoreData.goodCount++;
                    _comboSystem?.IncrementCombo();
                }
                else
                {
                    _scoreData.missCount++;
                    _comboSystem?.BreakCombo();
                }
            }
        }

        public void OnSequenceCompleted()
        {
            _scoreData.sequencesCompleted++;
            AddPoints(100); // Base completion bonus
        }

        public void ResetScore()
        {
            _currentScore = 0;
            _scoreData.Reset();
            _comboSystem?.Reset();
            OnScoreUpdated?.Invoke(_currentScore);
        }
    }
}

