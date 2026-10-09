using NeonRecall.Game.Pattern;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Manages runtime difficulty scaling and provides public API for PatternManager.
    /// Wraps DifficultyProfile for runtime difficulty calculations.
    /// Supports Easy/Normal/Hard modes with AnimationCurve-based scaling.
    /// </summary>
    public class DifficultyManager : MonoBehaviour
    {
        [Header("Difficulty Profiles")]
        [SerializeField] private DifficultyProfile _easyProfile;
        [SerializeField] private DifficultyProfile _normalProfile;
        [SerializeField] private DifficultyProfile _hardProfile;

        [Header("Current Configuration")]
        [SerializeField] private DifficultyProfile _currentProfile;
        [SerializeField] private DifficultyMode _currentMode = DifficultyMode.Normal;

        public DifficultyProfile CurrentProfile => _currentProfile;
        public DifficultyMode CurrentMode => _currentMode;

        public enum DifficultyMode
        {
            Easy,
            Normal,
            Hard
        }

        private void Awake()
        {
            // Set default profile if not assigned
            if (_currentProfile == null)
            {
                if (_normalProfile != null)
                {
                    _currentProfile = _normalProfile;
                    _currentMode = DifficultyMode.Normal;
                }
                else if (_easyProfile != null)
                {
                    _currentProfile = _easyProfile;
                    _currentMode = DifficultyMode.Easy;
                }
            }
        }

        /// <summary>
        /// Sets the difficulty mode and profile.
        /// </summary>
        public void SetDifficultyMode(DifficultyMode mode)
        {
            DifficultyProfile profile = null;
            switch (mode)
            {
                case DifficultyMode.Easy:
                    profile = _easyProfile;
                    break;
                case DifficultyMode.Normal:
                    profile = _normalProfile;
                    break;
                case DifficultyMode.Hard:
                    profile = _hardProfile;
                    break;
            }

            if (profile == null)
            {
                Debug.LogWarning($"[DifficultyManager] Profile not found for mode {mode}. Keeping current profile.");
                return;
            }

            _currentProfile = profile;
            _currentMode = mode;
            Debug.Log($"[DifficultyManager] Difficulty mode set to: {mode}");
        }

        /// <summary>
        /// Gets the scaled pattern length for the current round.
        /// Uses patternLengthGrowthCurve for scaling beyond Round 30.
        /// </summary>
        public int GetScaledPatternLength(int baseLength, int currentRound)
        {
            if (_currentProfile == null)
            {
                Debug.LogWarning("[DifficultyManager] No profile set - returning base length.");
                return baseLength;
            }

            // If curve is not set, return base length
            if (_currentProfile.patternLengthGrowthCurve == null || _currentProfile.patternLengthGrowthCurve.length == 0)
            {
                return baseLength;
            }

            // Evaluate curve at current round
            float multiplier = _currentProfile.patternLengthGrowthCurve.Evaluate(currentRound);
            int scaledLength = Mathf.RoundToInt(baseLength * multiplier);

            return Mathf.Max(1, scaledLength); // Ensure at least 1
        }

        /// <summary>
        /// Gets the scaled pause duration for the current round.
        /// </summary>
        public float GetScaledPauseDuration(float basePauseDuration, int currentRound)
        {
            if (_currentProfile == null || _currentProfile.pauseDurationCurve == null || _currentProfile.pauseDurationCurve.length == 0)
            {
                return basePauseDuration;
            }

            float multiplier = _currentProfile.pauseDurationCurve.Evaluate(currentRound);
            return basePauseDuration * multiplier;
        }

        /// <summary>
        /// Gets the scaled highlight time for the current round.
        /// </summary>
        public float GetScaledHighlightTime(float baseHighlightTime, int currentRound)
        {
            if (_currentProfile == null || _currentProfile.highlightTimeCurve == null || _currentProfile.highlightTimeCurve.length == 0)
            {
                return baseHighlightTime;
            }

            float multiplier = _currentProfile.highlightTimeCurve.Evaluate(currentRound);
            return baseHighlightTime * multiplier;
        }

        /// <summary>
        /// Gets the scaled dim intensity for the current round.
        /// </summary>
        public float GetScaledDimIntensity(float baseDimIntensity, int currentRound)
        {
            if (_currentProfile == null || _currentProfile.dimIntensityCurve == null || _currentProfile.dimIntensityCurve.length == 0)
            {
                return baseDimIntensity;
            }

            float multiplier = _currentProfile.dimIntensityCurve.Evaluate(currentRound);
            return Mathf.Clamp01(baseDimIntensity * multiplier); // Clamp to 0-1 range
        }

        /// <summary>
        /// Gets the playback speed for the current depth/round.
        /// </summary>
        public float GetPlaybackSpeed(int currentDepth)
        {
            if (_currentProfile == null)
            {
                return 1.0f; // Default speed
            }

            float baseSpeed = _currentProfile.playbackSpeedBase;

            // Apply speed curve if available
            if (_currentProfile.playbackSpeedCurve != null && _currentProfile.playbackSpeedCurve.length > 0)
            {
                float curveMultiplier = _currentProfile.playbackSpeedCurve.Evaluate(currentDepth);
                return baseSpeed * curveMultiplier;
            }

            return baseSpeed;
        }
    }
}


