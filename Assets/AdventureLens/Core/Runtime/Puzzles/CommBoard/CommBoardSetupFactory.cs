using System.Collections.Generic;
using AdventureLens.Core.Content;

namespace AdventureLens.Core.Puzzles.CommBoard
{
    /// <summary>Builds a comm_board setup from baked content: encounter fields override module params.</summary>
    public static class CommBoardSetupFactory
    {
        /// <param name="encounter">The comm_board encounter (standalone or hover lock-in), or the Gate for its hack phase.</param>
        /// <param name="phase">The comm_board phase when the encounter has phases[], else null.</param>
        /// <param name="difficulty">Its missDamage, when present, wins (M8).</param>
        /// <param name="pads">Unlocked pads (1-based). Null = 1..padCount.</param>
        /// <param name="baseSequence">The lock-in set's sequence, or null.</param>
        public static CommBoardSetup FromEncounter(EncounterRecord encounter, EncounterPhaseRecord phase, DifficultyProfileRecord difficulty,
            IReadOnlyList<int> pads, IReadOnlyList<int> baseSequence, IValidationSink sink = null)
        {
            var settings = CommBoardSettings.FromParams(new ModuleParams(encounter?.moduleParams), sink ?? new ValidationList());
            if (encounter != null)
            {
                settings.missSpendsLife = encounter.missSpendsLife;
                if (!string.IsNullOrEmpty(encounter.missFeedback)) settings.missFeedback = encounter.missFeedback;
                if (encounter.retryAttempts > 0) settings.retryAttempts = encounter.retryAttempts;
            }

            settings.missDamage = MissDamageRule.Resolve(settings.missDamage, encounter, phase, difficulty);
            return new CommBoardSetup
            {
                Settings = settings,
                Pattern = phase != null && phase.pattern != null && phase.pattern.hasPattern ? phase.pattern : encounter?.pattern,
                Pads = pads,
                BaseSequence = baseSequence
            };
        }
    }
}
