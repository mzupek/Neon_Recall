using NeonRecall.Game.Config;
using NeonRecall.Game.Run;
using UnityEngine;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Manages Endless Arcade mode.
    /// Handles difficulty selection and run-until-failure gameplay.
    /// </summary>
    public class EndlessArcadeMode : MonoBehaviour
    {
        [Header("Difficulty Profiles")]
        [SerializeField] private DifficultyProfile _easyProfile;
        [SerializeField] private DifficultyProfile _normalProfile;
        [SerializeField] private DifficultyProfile _hardProfile;

        private RunController _runController;
        private DifficultyProfile _selectedProfile;

        public DifficultyProfile SelectedProfile => _selectedProfile;

        /// <summary>
        /// Initializes the mode with difficulty profiles.
        /// </summary>
        public void Initialize(DifficultyProfile easy, DifficultyProfile normal, DifficultyProfile hard)
        {
            _easyProfile = easy;
            _normalProfile = normal;
            _hardProfile = hard;
        }

        /// <summary>
        /// Starts a run with the specified difficulty.
        /// </summary>
        public void StartRun(RunController runController, DifficultyProfile profile)
        {
            _runController = runController;
            _selectedProfile = profile;

            // Subscribe to PatternManager events
            var patternManager = FindObjectOfType<Pattern.PatternManager>();
            if (patternManager != null)
            {
                patternManager.OnRoundComplete += OnPatternCompletedFromPatternManager;
                patternManager.OnPatternFailed += OnPatternFailed;
            }

            Debug.Log($"[EndlessArcadeMode] Started run with difficulty: {profile.name}. Missing always causes game over (power-ups can forgive mistakes).");
        }

        private void OnDestroy()
        {
            // Unsubscribe from events
            var patternManager = FindObjectOfType<Pattern.PatternManager>();
            if (patternManager != null)
            {
                patternManager.OnRoundComplete -= OnPatternCompletedFromPatternManager;
                patternManager.OnPatternFailed -= OnPatternFailed;
            }
        }

        /// <summary>
        /// Called when a pattern is completed successfully (from PatternManager event).
        /// </summary>
        private void OnPatternCompletedFromPatternManager(int roundNumber)
        {
            OnPatternCompleted();
        }

        /// <summary>
        /// Called when a pattern is completed successfully.
        /// </summary>
        public void OnPatternCompleted()
        {
            // Endless mode: just continue to next round
            // No goal checking - run continues until failure
            Debug.Log("[EndlessArcadeMode] Pattern completed. Continuing...");
        }

        /// <summary>
        /// Called when a pattern fails.
        /// Missing always causes game over (no mistake tolerance).
        /// Power-ups can forgive mistakes before this is called.
        /// </summary>
        public void OnPatternFailed()
        {
            // Missing always causes game over - PatternManager already set status to Failed
            // Streak is preserved so it can be shown in Game Over panel
            Debug.Log("[EndlessArcadeMode] Pattern failed - run ended. Streak preserved for Game Over display.");
        }

        /// <summary>
        /// Gets the difficulty profile for the specified difficulty level.
        /// </summary>
        public DifficultyProfile GetProfileForDifficulty(string difficultyName)
        {
            switch (difficultyName.ToLower())
            {
                case "easy":
                    return _easyProfile;
                case "normal":
                    return _normalProfile;
                case "hard":
                    return _hardProfile;
                default:
                    Debug.LogWarning($"[EndlessArcadeMode] Unknown difficulty: {difficultyName}. Returning Normal.");
                    return _normalProfile;
            }
        }
    }
}

