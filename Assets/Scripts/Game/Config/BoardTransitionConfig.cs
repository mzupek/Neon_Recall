using UnityEngine;

namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Configuration for board tile-shuffle transitions and tile depth effects.
    /// Auto-loads from Resources/BoardTransitionConfig_Default if not assigned.
    /// </summary>
    [CreateAssetMenu(fileName = "BoardTransitionConfig", menuName = "Neon Recall/Config/Board Transition Config")]
    public class BoardTransitionConfig : ScriptableObject
    {
        [Header("Transition Enable")]
        [Tooltip("Master toggle for tile shuffle transitions (false = instant swap)")]
        public bool enableTransitions = true;

        [Header("Tile Shuffle")]
        [Tooltip("Duration for tiles to scatter out (in seconds, or beat subdivisions if BeatClock available)")]
        [Range(0.2f, 1f)]
        public float scatterDuration = 0.4f;
        
        [Tooltip("Duration for tiles to fly in (in seconds, or beat subdivisions if BeatClock available)")]
        [Range(0.2f, 1f)]
        public float flyInDuration = 0.5f;
        
        [Tooltip("Stagger delay between tiles when no BeatClock (in seconds)")]
        [Range(0.02f, 0.15f)]
        public float staggerDelay = 0.06f;
        
        [Tooltip("Random scatter distance (tiles slide this far in random directions)")]
        [Range(2f, 10f)]
        public float scatterDistance = 5f;
        
        [Tooltip("Easing curve for scatter/fly animations (0-1 time, 0-1 value)")]
        public AnimationCurve shuffleEasing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("World Transition")]
        [Tooltip("World transitions use bigger/faster shuffle")]
        public bool enableWorldShuffleBoost = true;
        
        [Tooltip("World transition shuffle distance multiplier")]
        [Range(1.5f, 3f)]
        public float worldScatterMultiplier = 2f;
        
        [Tooltip("World transition flash duration")]
        [Range(0.1f, 0.5f)]
        public float worldFlashDuration = 0.2f;
        
        [Tooltip("World title display duration")]
        [Range(0.5f, 2f)]
        public float worldTitleDuration = 1.2f;

        [Header("Level Banner")]
        [Tooltip("Use compact slide-in banner instead of full-screen intro card")]
        public bool useCompactBanner = true;
        
        [Tooltip("Banner slide-in duration")]
        [Range(0.2f, 0.8f)]
        public float bannerSlideDuration = 0.4f;
        
        [Tooltip("Banner hold duration")]
        [Range(0.5f, 3f)]
        public float bannerHoldDuration = 1.2f;
        
        [Tooltip("Banner position: Top (true) or Bottom (false)")]
        public bool bannerAtTop = true;

        [Header("Tile Depth")]
        [Tooltip("Enable tile depth effect (raised keys with shadows)")]
        public bool enableTileDepth = true;
        
        [Tooltip("Shadow offset in local space (positive = down-right)")]
        public Vector2 shadowOffset = new Vector2(0.05f, -0.05f);
        
        [Tooltip("Edge offset for darker side/bottom")]
        public Vector2 edgeOffset = new Vector2(0.03f, -0.03f);
        
        [Tooltip("Shadow color tint")]
        public Color shadowTint = new Color(0f, 0f, 0f, 0.4f);
        
        [Tooltip("Edge color tint (darker version of tile color)")]
        [Range(0f, 1f)]
        public float edgeDarkenAmount = 0.5f;
        
        [Tooltip("Press depth multiplier (0-1, 1 = full press to shadow)")]
        [Range(0f, 1f)]
        public float pressDepth = 0.6f;
        
        [Tooltip("Press spring-back duration")]
        [Range(0.05f, 0.3f)]
        public float pressDuration = 0.15f;
    }
}
