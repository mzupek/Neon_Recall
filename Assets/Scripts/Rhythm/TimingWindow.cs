namespace NeonRecall.Rhythm
{
    /// <summary>
    /// Data structure defining timing windows for scoring.
    /// </summary>
    [System.Serializable]
    public class TimingWindow
    {
        public float perfectWindow = 0.1f;
        public float goodWindow = 0.25f;
        public float missWindow = 0.5f;

        public TimingResult EvaluateTiming(float timingOffset)
        {
            float absOffset = UnityEngine.Mathf.Abs(timingOffset);

            if (absOffset <= perfectWindow)
                return TimingResult.Perfect;
            else if (absOffset <= goodWindow)
                return TimingResult.Good;
            else if (absOffset <= missWindow)
                return TimingResult.Miss;
            else
                return TimingResult.TooLate;
        }
    }

    public enum TimingResult
    {
        Perfect,
        Good,
        Miss,
        TooLate
    }
}

