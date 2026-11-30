using System;

namespace AdventureLens.Core.Meters
{
    /// <summary>How full one segment of a <see cref="SegmentMeter"/> is.</summary>
    public enum SegmentState
    {
        Empty,
        Half,
        Full
    }

    /// <summary>
    /// A points meter split into equal segments (hearts, accuracy pips, ...).
    /// Pure C#: no UnityEngine, no timers. Points never go below 0 or above MaxPoints.
    /// </summary>
    public sealed class SegmentMeter
    {
        public int PointsPerSegment { get; }
        public int MaxSegmentsCap { get; }
        public int Segments { get; private set; }
        public int Points { get; private set; }
        public int MaxPoints => Segments * PointsPerSegment;
        public bool IsDepleted => Points <= 0;

        /// <summary>Raised after any change to Points or Segments.</summary>
        public event Action<SegmentMeter> Changed;

        /// <summary>Raised once when Points drops from above 0 to 0.</summary>
        public event Action<SegmentMeter> Depleted;

        public SegmentMeter(int pointsPerSegment, int startSegments, int maxSegmentsCap)
        {
            if (pointsPerSegment <= 0)
                throw new ArgumentOutOfRangeException(nameof(pointsPerSegment), "Must be above 0.");
            if (maxSegmentsCap < 1)
                throw new ArgumentOutOfRangeException(nameof(maxSegmentsCap), "Must be at least 1.");
            if (startSegments < 1 || startSegments > maxSegmentsCap)
                throw new ArgumentOutOfRangeException(nameof(startSegments), "Must be between 1 and maxSegmentsCap.");

            PointsPerSegment = pointsPerSegment;
            MaxSegmentsCap = maxSegmentsCap;
            Segments = startSegments;
            Points = MaxPoints;
        }

        /// <summary>Removes points. Returns the points actually removed.</summary>
        public int Damage(int points)
        {
            if (points < 0) throw new ArgumentOutOfRangeException(nameof(points), "Damage cannot be negative.");
            if (points == 0 || Points <= 0) return 0;

            int before = Points;
            Points = Math.Max(0, Points - points);
            int dealt = before - Points;
            Changed?.Invoke(this);
            if (Points == 0) Depleted?.Invoke(this);
            return dealt;
        }

        /// <summary>Adds points up to MaxPoints. Returns the points actually added.</summary>
        public int Restore(int points)
        {
            if (points < 0) throw new ArgumentOutOfRangeException(nameof(points), "Restore cannot be negative.");
            int before = Points;
            Points = Math.Min(MaxPoints, Points + points);
            int added = Points - before;
            if (added > 0) Changed?.Invoke(this);
            return added;
        }

        /// <summary>Fills to MaxPoints.</summary>
        public void Fill()
        {
            if (Points == MaxPoints) return;
            Points = MaxPoints;
            Changed?.Invoke(this);
        }

        /// <summary>
        /// Adds segments up to MaxSegmentsCap. When fill is true the new segments arrive full.
        /// Returns the number of segments actually added.
        /// </summary>
        public int AddSegments(int count, bool fill)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count), "Count cannot be negative.");
            int added = Math.Min(count, MaxSegmentsCap - Segments);
            if (added <= 0) return 0;

            Segments += added;
            if (fill) Points = Math.Min(MaxPoints, Points + added * PointsPerSegment);
            Changed?.Invoke(this);
            return added;
        }

        /// <summary>State of one segment, 0-based. Half needs at least half a segment of points.</summary>
        public SegmentState GetSegment(int index, bool allowHalf)
        {
            if (index < 0 || index >= Segments) throw new ArgumentOutOfRangeException(nameof(index));

            int inSegment = Points - index * PointsPerSegment;
            if (inSegment >= PointsPerSegment) return SegmentState.Full;
            if (allowHalf && inSegment > 0 && inSegment * 2 >= PointsPerSegment) return SegmentState.Half;
            return SegmentState.Empty;
        }
    }
}
