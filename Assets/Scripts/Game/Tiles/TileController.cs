using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NeonRecall.Game.Tiles
{
    /// <summary>
    /// Controls individual neon tile behavior.
    /// Manages sprite color, light, audio, and pulse animations.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    [RequireComponent(typeof(Collider2D))]
    public class TileController : MonoBehaviour
    {
        [Header("Component References")]
        public SpriteRenderer spriteRenderer;
        public Light2D light2D;
        public TileAudio tileAudio;
        public TilePulse tilePulse;

        [Header("Tile Properties")]
        public int tileIndex = -1;
        public Color tileColor = Color.white;

        [Header("Visual Feedback")]
        [SerializeField] private float pulseIntensityMultiplier = 1.5f;
        [SerializeField] private float scalePunchAmount = 0.1f;

        private Color _baseColor;
        private Color _baseLightColor;

        public int TileIndex => tileIndex;
        public Color TileColor => tileColor;
        public SpriteRenderer SpriteRenderer => spriteRenderer;
        public Light2D Light2D => light2D;
        public TileAudio TileAudio => tileAudio;
        public TilePulse TilePulse => tilePulse;

        private void Awake()
        {
            // Auto-assign references if missing
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();

            if (light2D == null)
                light2D = GetComponentInChildren<Light2D>();

            if (tileAudio == null)
                tileAudio = GetComponent<TileAudio>();

            if (tilePulse == null)
                tilePulse = GetComponent<TilePulse>();

            if (spriteRenderer != null)
            {
                _baseColor = spriteRenderer.color;
            }
            if (light2D != null)
            {
                _baseLightColor = light2D.color;
            }
        }

        /// <summary>
        /// Initializes the tile with index, color, and pitch.
        /// </summary>
        public void Initialize(int index, Color color)
        {
            Debug.Log($"[TileController] Initialize() called: index={index}, position={transform.position}");

            // Ensure both the field and property are set correctly
            tileIndex = index;
            
            Debug.Log($"[TileController] TileIndex set to {TileIndex} for tile at {transform.position}");

            tileColor = color;
            _baseColor = color;

            // Apply color to sprite
            if (spriteRenderer != null)
            {
                spriteRenderer.color = color;
            }

            // Apply color to light
            if (light2D != null)
            {
                light2D.color = color;
            }

            // Assign pitch to audio
            if (tileAudio != null)
            {
                tileAudio.AssignPitch(index);
            }
        }

        /// <summary>
        /// Debug method to report the current tile index and position.
        /// </summary>
        public void DebugReportIndex()
        {
            Debug.Log($"[TileController] DebugReportIndex: TileIndex={TileIndex}, position={transform.position}");
        }

        /// <summary>
        /// Triggers both pulse animation and note playback simultaneously.
        /// Called by PatternManager, SequencePlayer, and InputManager.
        /// </summary>
        public void Pulse()
        {
            if (tilePulse != null)
            {
                tilePulse.PlayPulse();
            }

            if (tileAudio != null)
            {
                tileAudio.PlayNote();
            }
        }

        /// <summary>
        /// Triggers pulse animation with specified duration and note playback.
        /// </summary>
        /// <param name="duration">Duration of the pulse in seconds</param>
        public void Pulse(float duration)
        {
            if (tilePulse != null)
            {
                tilePulse.Pulse(duration);
            }

            if (tileAudio != null)
            {
                tileAudio.PlayNote();
            }
        }

        /// <summary>
        /// Triggers the strobe pulse animation only.
        /// </summary>
        /// <param name="speedMultiplier">Speed multiplier for the pulse</param>
        public void PlayPulse(float speedMultiplier = 1f)
        {
            if (tilePulse != null)
            {
                tilePulse.PlayPulse(speedMultiplier);
            }
        }

        /// <summary>
        /// Plays the assigned musical note only.
        /// </summary>
        public void PlayNote()
        {
            if (tileAudio != null)
            {
                tileAudio.PlayNote();
            }
        }

        /// <summary>
        /// Sets the glow intensity for the light (used by SequencePlayer).
        /// </summary>
        public void SetGlowIntensity(float intensity)
        {
            if (tilePulse != null)
            {
                tilePulse.SetGlowIntensity(intensity);
            }
        }

        /// <summary>
        /// Stops any active pulse or audio.
        /// </summary>
        public void StopEffects()
        {
            if (tilePulse != null)
            {
                tilePulse.StopPulse();
            }

            if (tileAudio != null)
            {
                tileAudio.StopNote();
            }
        }

        /// <summary>
        /// Resets the tile to its base state.
        /// </summary>
        public void ResetTile()
        {
            StopEffects();

            if (spriteRenderer != null)
            {
                spriteRenderer.color = _baseColor;
            }
            if (light2D != null)
            {
                light2D.color = _baseLightColor;
            }
        }

        /// <summary>
        /// Flashes the tile's sprite and light color temporarily with optional scale animation.
        /// </summary>
        /// <param name="color">Color to flash</param>
        /// <param name="duration">Duration of the flash in seconds</param>
        public IEnumerator FlashColor(Color color, float duration)
        {
            if (spriteRenderer == null && light2D == null) yield break;

            // Ensure minimum duration for visibility
            duration = Mathf.Max(duration, 0.20f);

            // Store original values
            Color originalSpriteColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
            Color originalLightColor = light2D != null ? light2D.color : Color.white;
            float originalIntensity = light2D != null ? light2D.intensity : 1f;
            Vector3 originalScale = spriteRenderer != null ? spriteRenderer.transform.localScale : Vector3.one;
            float scaleUpAmount = 1.15f; // Slight scale-up for visibility

            float elapsed = 0f;
            float halfDuration = duration * 0.5f;

            // Flash with scale animation
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                // Apply flash color
                if (spriteRenderer != null)
                {
                    spriteRenderer.color = color;
                    
                    // Scale animation: scale up in first half, scale down in second half
                    float scaleT = t < 0.5f 
                        ? (t * 2f) // 0 to 1 in first half
                        : (2f - t * 2f); // 1 to 0 in second half
                    float scale = Mathf.Lerp(1f, scaleUpAmount, scaleT);
                    spriteRenderer.transform.localScale = originalScale * scale;
                }
                if (light2D != null)
                {
                    light2D.color = color;
                    // Intensity peaks in the middle
                    float intensityT = t < 0.5f ? (t * 2f) : (2f - t * 2f);
                    light2D.intensity = originalIntensity * (1f + intensityT); // 1x to 2x to 1x
                }

                yield return null;
            }

            // Restore original values
            if (spriteRenderer != null)
            {
                spriteRenderer.color = originalSpriteColor;
                spriteRenderer.transform.localScale = originalScale;
            }
            if (light2D != null)
            {
                light2D.color = originalLightColor;
                light2D.intensity = originalIntensity;
            }
        }
    }
}
