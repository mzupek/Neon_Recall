using AdventureLens.Core.Content;

namespace AdventureLens.Core.Puzzles
{
    /// <summary>
    /// Which missDamage applies (10 = half a heart, 20 = a whole heart), player life only:
    /// difficultyProfiles[].missDamage, then the phase's, then the encounter's, then the module param.
    /// </summary>
    public static class MissDamageRule
    {
        public static int Resolve(int moduleParam, EncounterRecord encounter, EncounterPhaseRecord phase, DifficultyProfileRecord difficulty)
        {
            if (difficulty != null && difficulty.hasMissDamage) return difficulty.missDamage;
            if (phase != null && phase.hasMissDamage) return phase.missDamage;
            if (encounter != null && encounter.hasMissDamage) return encounter.missDamage;
            return moduleParam;
        }
    }
}
