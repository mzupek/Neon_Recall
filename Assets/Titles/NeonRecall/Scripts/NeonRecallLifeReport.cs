using AdventureLens.Core.Life;

namespace NeonRecall.Title
{
    /// <summary>The hero's life at the end of a battle, for the Results screen.</summary>
    public readonly struct LifeSnapshot
    {
        public LifeSnapshot(int points, int maxPoints, int pointsPerHeart, int hearts, bool halfHearts)
        {
            Points = points;
            MaxPoints = maxPoints;
            PointsPerHeart = pointsPerHeart;
            Hearts = hearts;
            HalfHearts = halfHearts;
        }

        public int Points { get; }
        public int MaxPoints { get; }
        public int PointsPerHeart { get; }
        public int Hearts { get; }
        public bool HalfHearts { get; }

        /// <summary>Same rule as PlayerLife.GetHeart.</summary>
        public HeartState GetHeart(int index)
        {
            if (index < 0 || index >= Hearts || PointsPerHeart <= 0)
            {
                return HeartState.Empty;
            }

            var inThis = Points - index * PointsPerHeart;
            if (inThis >= PointsPerHeart)
            {
                return HeartState.Full;
            }

            if (inThis <= 0)
            {
                return HeartState.Empty;
            }

            return HalfHearts && inThis * 2 >= PointsPerHeart ? HeartState.Half : HeartState.Empty;
        }

        /// <summary>Hearts left, e.g. 4.5.</summary>
        public float HeartsLeft => PointsPerHeart > 0 ? (float)Points / PointsPerHeart : 0f;
    }

    /// <summary>Handoff from the battle to Results. Results takes it once.</summary>
    public static class NeonRecallLifeReport
    {
        private static LifeSnapshot? _last;

        public static void Record(IPlayerLife life, bool halfHearts = true)
        {
            if (life == null)
            {
                return;
            }

            var half = life is PlayerLife pl ? pl.Config.halfHearts : halfHearts;
            _last = new LifeSnapshot(life.Points, life.MaxPoints, life.PointsPerHeart, life.Hearts, half);
        }

        public static bool HasValue => _last.HasValue;

        public static bool TryTake(out LifeSnapshot snapshot)
        {
            snapshot = _last.GetValueOrDefault();
            var had = _last.HasValue;
            _last = null;
            return had;
        }

        public static void Clear() => _last = null;
    }
}
