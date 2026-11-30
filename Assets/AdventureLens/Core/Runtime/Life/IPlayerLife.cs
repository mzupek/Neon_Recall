using System;

namespace AdventureLens.Core.Life
{
    public enum HeartState
    {
        Empty,
        Half,
        Full
    }

    /// <summary>
    /// The player's life in points, shown as hearts. Modules deal damage through this;
    /// they never own HP themselves.
    /// </summary>
    public interface IPlayerLife
    {
        int Points { get; }
        int MaxPoints { get; }
        int PointsPerHeart { get; }

        /// <summary>Current heart containers.</summary>
        int Hearts { get; }

        /// <summary>Cap on heart containers.</summary>
        int MaxHearts { get; }

        bool IsDepleted { get; }

        event Action<IPlayerLife> Changed;
        event Action<IPlayerLife> Depleted;

        /// <summary>Removes life points. Returns the points actually removed.</summary>
        int Damage(int points);

        /// <summary>Fills to max.</summary>
        void Refill();

        /// <summary>Adds life points up to max. Returns the points actually added.</summary>
        int RefillPoints(int points);

        /// <summary>Adds heart containers up to MaxHearts. Returns how many were added.</summary>
        int AddHeartContainer(int count = 1, bool fill = true);

        /// <summary>State of one heart, 0-based.</summary>
        HeartState GetHeart(int index);

        /// <summary>Call when an encounter starts. Refills when the config says so.</summary>
        void OnEncounterStart();
    }
}
