using System;
using System.Collections.Generic;

namespace AdventureLens.Core.Life
{
    /// <summary>
    /// The manifest "playerLife" block. Defaults match the agreed rules:
    /// 20 points per heart, start 5 hearts, max 10, half hearts, refill on encounter start.
    /// </summary>
    [Serializable]
    public sealed class PlayerLifeConfig
    {
        public int pointsPerHeart = 20;
        public int startHearts = 5;
        public int maxHearts = 10;
        public bool halfHearts = true;
        public bool refillOnEncounterStart = true;

        public static PlayerLifeConfig CreateDefault() => new PlayerLifeConfig();

        /// <summary>Returns every problem found. An empty list means the config is valid.</summary>
        public IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();
            if (pointsPerHeart <= 0)
                errors.Add($"playerLife.pointsPerHeart must be above 0 (got {pointsPerHeart}).");
            if (maxHearts < 1)
                errors.Add($"playerLife.maxHearts must be at least 1 (got {maxHearts}).");
            if (startHearts < 1 || startHearts > maxHearts)
                errors.Add($"playerLife.startHearts must be between 1 and maxHearts ({maxHearts}) (got {startHearts}).");
            if (halfHearts && pointsPerHeart > 0 && pointsPerHeart % 2 != 0)
                errors.Add($"playerLife.pointsPerHeart must be even when halfHearts is on (got {pointsPerHeart}).");
            return errors;
        }

        public bool IsValid => Validate().Count == 0;

        /// <summary>Smallest damage step the hearts can show: half a heart, or a full heart when halves are off.</summary>
        public int DamageStep => halfHearts ? pointsPerHeart / 2 : pointsPerHeart;

        /// <summary>True when a damage value is not negative and lines up with what the hearts can show.</summary>
        public bool IsDamageAligned(int points)
        {
            int step = DamageStep;
            return points >= 0 && step > 0 && points % step == 0;
        }
    }
}
