using System;
using AdventureLens.Core.Content;
using AdventureLens.Core.Life;

namespace NeonRecall.Title
{
    /// <summary>Builds the hero's one PlayerLife and reads damage, all from the baked Forge content.</summary>
    public static class NeonRecallLife
    {
        /// <summary>Used only when the baked content is missing (matches the old definition.json value).</summary>
        public const int FallbackMissDamage = 10;

        public static PlayerLifeConfig ConfigOrDefault(ContentDatabase db)
        {
            var src = db != null && db.playerLife != null ? db.playerLife : PlayerLifeConfig.CreateDefault();
            return Copy(src);
        }

        /// <summary>Forge difficultyProfiles[key].heroHpMultiplier, or 1 when there is none.</summary>
        public static double HeroHpMultiplier(ContentDatabase db, string difficultyKey)
        {
            var d = db != null ? db.FindDifficulty(difficultyKey) : null;
            return d != null && d.heroHpMultiplier > 0 ? d.heroHpMultiplier : 1.0;
        }

        /// <summary>
        /// Starting life points: startHearts x pointsPerHeart x multiplier, rounded to the damage step
        /// (half a heart), at least one step and at most maxHearts full hearts. Story 1.5 gives 150 = 7.5 hearts.
        /// </summary>
        public static int StartPoints(PlayerLifeConfig config, double multiplier)
        {
            var step = Math.Max(1, config.DamageStep);
            var raw = config.startHearts * config.pointsPerHeart * multiplier;
            var points = (int)Math.Round(raw / step, MidpointRounding.AwayFromZero) * step;
            return Math.Max(step, Math.Min(points, config.maxHearts * config.pointsPerHeart));
        }

        /// <summary>
        /// A fresh life for one encounter. Containers are rounded up, so 7.5 hearts shows 8 containers
        /// with the last one half full. Encounter-start refill is applied first, then the half is taken off.
        /// </summary>
        public static PlayerLife CreateForEncounter(ContentDatabase db, string difficultyKey)
        {
            var baseConfig = ConfigOrDefault(db);
            var points = StartPoints(baseConfig, HeroHpMultiplier(db, difficultyKey));
            var containers = (points + baseConfig.pointsPerHeart - 1) / baseConfig.pointsPerHeart;
            var config = Copy(baseConfig);
            config.startHearts = Math.Max(1, Math.Min(containers, config.maxHearts));

            var life = new PlayerLife(config);
            life.OnEncounterStart();
            var extra = life.MaxPoints - points;
            if (extra > 0)
            {
                life.Damage(extra);
            }

            return life;
        }

        /// <summary>
        /// The encounter's miss damage to the shared player life (SW5). Precedence (MissDamageRule):
        /// difficultyProfiles[].missDamage, then encounters[].missDamage (3.1), then the tuning profile's
        /// missDamage, then the fallback. Today's export has only the tuning value (10).
        /// </summary>
        public static int MissDamage(ContentDatabase db, string encounterKey, int fallback = FallbackMissDamage, string difficultyKey = null)
        {
            var encounter = db != null ? db.FindEncounter(encounterKey) : null;
            var tuning = encounter != null ? db.FindTuningProfile(encounter.tuningProfileId) : null;
            int moduleParam = fallback;
            if (tuning != null && tuning.TryGetNumber("missDamage", out var value))
            {
                moduleParam = (int)value;
            }

            var difficulty = db != null ? db.FindDifficulty(difficultyKey ?? NeonRecallContent.DifficultyKey) : null;
            return AdventureLens.Core.Puzzles.MissDamageRule.Resolve(moduleParam, encounter, null, difficulty);
        }

        /// <summary>Damage of one attack-table row (e.g. "taser_arc"), or the fallback when it has none.</summary>
        public static int AttackDamage(ContentDatabase db, string attackRowId, int fallback = 0)
        {
            if (db == null || db.attackTables == null)
            {
                return fallback;
            }

            foreach (var table in db.attackTables)
            {
                foreach (var row in table.rows)
                {
                    if (row.id == attackRowId && row.hasDamage)
                    {
                        return row.damage;
                    }
                }
            }

            return fallback;
        }

        private static PlayerLifeConfig Copy(PlayerLifeConfig c) => new PlayerLifeConfig
        {
            pointsPerHeart = c.pointsPerHeart,
            startHearts = c.startHearts,
            maxHearts = c.maxHearts,
            halfHearts = c.halfHearts,
            refillOnEncounterStart = c.refillOnEncounterStart
        };
    }
}
