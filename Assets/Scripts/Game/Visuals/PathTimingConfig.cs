using UnityEngine;

namespace NeonRecall.Game.Visuals
{
    /// <summary>
    /// Configuration class for path visualization timing and visual settings.
    /// Centralizes all timing values for path connection animations.
    /// </summary>
    [System.Serializable]
    public class PathTimingConfig
    {
        [Header("Path Connection Timing")]
        [Tooltip("Delay after tile highlight before drawing connection")]
        public float pathConnectionDelay = 0.05f;
        
        [Tooltip("Duration to animate line from start to end")]
        public float pathAnimationDuration = 0.2f;
        
        [Tooltip("Duration to fade out line before clearing")]
        public float pathFadeDuration = 0.15f;
        
        [Header("Path Visual Settings")]
        [Tooltip("Width of the neon connection line (increase if line is not visible)")]
        public float connectionLineWidth = 0.15f; // Increased from 0.06f for better visibility
        
        [Tooltip("Minimum pattern length to show paths")]
        public int minPatternLengthForPath = 5;
    }
}

