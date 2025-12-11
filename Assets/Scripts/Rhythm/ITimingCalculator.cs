namespace NeonRecall.Rhythm
{
    /// <summary>
    /// Interface for timing calculation systems.
    /// </summary>
    public interface ITimingCalculator
    {
        TimingResult CalculateTiming(float expectedTime, float actualTime);
        float GetTimingScore(TimingResult result);
    }
}

