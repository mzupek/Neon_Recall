namespace NeonRecall.Scoring
{
    /// <summary>
    /// Interface for score calculation systems.
    /// </summary>
    public interface IScoreCalculator
    {
        void AddPoints(int points);
        void AddComboPoints(int basePoints, int combo);
        void ResetScore();
        int CurrentScore { get; }
    }
}

