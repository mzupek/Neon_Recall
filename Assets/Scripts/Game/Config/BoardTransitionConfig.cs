using UnityEngine;

namespace NeonRecall.Game.Config
{
    /// <summary>
    /// Configuration for board cube-flip transitions and tile depth effects.
    /// Auto-loads from Resources/BoardTransitionConfig_Default if not assigned.
    /// </summary>
    [CreateAssetMenu(fileName = "BoardTransitionConfig", menuName = "Neon Recall/Config/Board Transition Config")]
    public class BoardTransitionConfig : ScriptableObject
    {
        [Header("Transition Enable")]
        [Tooltip("Master toggle for cube-flip transitions (false = instant swap)")]
        public bool enableTransitions = true;

        [Header("Level Transition")]
        [Tooltip("Flip duration in seconds (used if BeatClock not running)")]
        [Range(0.2f, 1.5f)]
        public float flipDuration = 0.5f;
        
        [Tooltip("Easing curve for flip animation (0-1 time, 0-1 value)")]
        public AnimationCurve flipEasing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        
        [Tooltip("Flip direction order per level: 0=Right, 1=Down, 2=Left, 3=Up")]
        public int[] flipDirectionOrder = new int[] { 0, 1, 2, 3 }; // Right, Down, Left, Up
        
        [Tooltip("Maximum squash amount (scale toward 0 on flip axis)")]
        [Range(0f, 0.3f)]
        public float squashAmount = 0.1f;
        
        [Tooltip("Darken multiplier during flip")]
        [Range(0.3f, 1f)]
        public float darkenMultiplier = 0.6f;

        [Header("World Transition")]
        [Tooltip("Enable double-flip for world transitions")]
        public bool enableWorldDoubleFlip = true;
        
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

        /// <summary>
        /// Gets flip direction for a given level index (rotates through direction order).
        /// </summary>
        public FlipDirection GetFlipDirectionForLevel(int levelIndex)
        {
            if (flipDirectionOrder == null || flipDirectionOrder.Length == 0)
                return FlipDirection.Right;
            
            int dirIndex = levelIndex % flipDirectionOrder.Length;
            int dir = flipDirectionOrder[dirIndex];
            return (FlipDirection)(dir % 4);
        }
    }

    public enum FlipDirection
    {
        Right = 0,
        Down = 1,
        Left = 2,
        Up = 3
    }
}
