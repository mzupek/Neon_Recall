using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Rhythm
{
    /// <summary>
    /// Manages rhythm timing calculations and beat detection.
    /// Calculates timing precision for scoring bonuses.
    /// </summary>
    public class RhythmTimingManager : MonoBehaviour, ITimingCalculator
    {
        [SerializeField] private TimingWindow _timingWindow = new TimingWindow();
        [SerializeField] private float _perfectScore = 100f;
        [SerializeField] private float _goodScore = 50f;
        [SerializeField] private float _missScore = 10f;

        private float _expectedTime = 0f;
        private float _lastInputTime = 0f;

        public event System.Action<TimingResult, float> OnTimingScored;

        public TimingResult CalculateTiming(float expectedTime, float actualTime)
        {
            float timingOffset = actualTime - expectedTime;
            TimingResult result = _timingWindow.EvaluateTiming(timingOffset);

            float score = GetTimingScore(result);
            OnTimingScored?.Invoke(result, score);
            EventBus.PublishTimingScored(score);

            return result;
        }

        public float GetTimingScore(TimingResult result)
        {
            switch (result)
            {
                case TimingResult.Perfect:
                    return _perfectScore;
                case TimingResult.Good:
                    return _goodScore;
                case TimingResult.Miss:
                    return _missScore;
                default:
                    return 0f;
            }
        }

        public void SetExpectedTime(float time)
        {
            _expectedTime = time;
        }

        public TimingResult EvaluateInput(float inputTime)
        {
            return CalculateTiming(_expectedTime, inputTime);
        }
    }
}

