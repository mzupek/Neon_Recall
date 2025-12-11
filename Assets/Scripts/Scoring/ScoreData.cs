using System;

namespace NeonRecall.Scoring
{
    /// <summary>
    /// Persistent score data structure for save/load functionality.
    /// </summary>
    [Serializable]
    public class ScoreData
    {
        public int currentScore = 0;
        public int highScore = 0;
        public int currentCombo = 0;
        public int maxCombo = 0;
        public int perfectCount = 0;
        public int goodCount = 0;
        public int missCount = 0;
        public int sequencesCompleted = 0;

        public void Reset()
        {
            currentScore = 0;
            currentCombo = 0;
            perfectCount = 0;
            goodCount = 0;
            missCount = 0;
            sequencesCompleted = 0;
        }

        public void UpdateHighScore()
        {
            if (currentScore > highScore)
            {
                highScore = currentScore;
            }
        }

        public void UpdateMaxCombo()
        {
            if (currentCombo > maxCombo)
            {
                maxCombo = currentCombo;
            }
        }
    }
}

