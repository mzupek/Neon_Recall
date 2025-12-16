using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NeonRecall.Game.Tiles
{
    /// <summary>
    /// Handles hard strobe pulse animation for neon tiles.
    /// Animates light intensity and optional sprite scale punch effect.
    /// </summary>
    [RequireComponent(typeof(Light2D))]
    public class TilePulse : MonoBehaviour
    {
        [Header("Light Settings")]
        [SerializeField] private Light2D light2D;
        [SerializeField] private float pulseDuration = 0.20f; // Increased for better readability
        [SerializeField] private float maxIntensity = 3f;
        [SerializeField] private float minIntensity = 0.5f;

        [Header("Scale Punch Settings")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private bool useScalePunch = false; // DISABLED: Don't scale tiles, use highlight ring instead
        [SerializeField] private float scalePunchAmount = 0.12f; // Not used when useScalePunch is false
        [SerializeField] private float intensityMultiplier = 1.5f;

        [Header("Animation Curves")]
        [SerializeField] private AnimationCurve intensityCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField] private AnimationCurve scaleCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        private float _baseIntensity;
        private Vector3 _baseScale;
        private Coroutine _pulseCoroutine;

        private void Awake()
        {
            // Auto-assign references if missing
            if (light2D == null)
                light2D = GetComponent<Light2D>();

            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();

            // Store base values
            if (light2D != null)
            {
                _baseIntensity = light2D.intensity;
            }

            if (spriteRenderer != null)
            {
                _baseScale = spriteRenderer.transform.localScale;
            }

            // Set default curves if not assigned
            if (intensityCurve.length == 0)
            {
                intensityCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            }

            if (scaleCurve.length == 0)
            {
                scaleCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            }
        }

        /// <summary>
        /// Triggers a hard strobe pulse animation with specified duration.
        /// </summary>
        /// <param name="duration">Duration of the pulse in seconds</param>
        public void Pulse(float duration)
        {
            if (_pulseCoroutine != null)
            {
                StopCoroutine(_pulseCoroutine);
            }

            _pulseCoroutine = StartCoroutine(PulseCoroutine(duration));
        }

        /// <summary>
        /// Triggers a hard strobe pulse animation with speed multiplier.
        /// </summary>
        /// <param name="speedMultiplier">Speed multiplier for the pulse (1.0 = normal speed)</param>
        public void PlayPulse(float speedMultiplier = 1f)
        {
            float duration = pulseDuration / speedMultiplier;
            Pulse(duration);
        }

        /// <summary>
        /// Stops the current pulse animation.
        /// Only resets light intensity, NOT scale (scale should remain as spawned).
        /// </summary>
        public void StopPulse()
        {
            if (_pulseCoroutine != null)
            {
                StopCoroutine(_pulseCoroutine);
                _pulseCoroutine = null;
            }

            // Only reset light intensity, NOT scale (scale is managed by BoardSpawner)
            if (light2D != null)
            {
                light2D.intensity = _baseIntensity;
            }
            
            // DO NOT reset scale - tiles should keep their spawned scale
        }

        /// <summary>
        /// Coroutine that animates the strobe pulse with specified duration.
        /// </summary>
        private IEnumerator PulseCoroutine(float duration)
        {
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                // Animate light intensity only (do not modify color)
                // Apply intensity multiplier for stronger visual feedback during pattern playback
                if (light2D != null)
                {
                    float intensityT = intensityCurve.Evaluate(t);
                    float intensity = Mathf.Lerp(minIntensity, maxIntensity, intensityT) * intensityMultiplier;
                    light2D.intensity = intensity;
                }

                // Scale punch is DISABLED - tiles should never scale during pulses
                // Only the highlight ring sprite should appear, not tile scaling
                // This prevents conflicts with board spawn scaling
                // if (useScalePunch && spriteRenderer != null)
                // {
                //     // DISABLED: Don't scale tiles, use highlight ring instead
                // }

                yield return null;
            }

            // Reset to base values
            ResetToBase();
            _pulseCoroutine = null;
        }

        /// <summary>
        /// Resets light intensity to base value.
        /// Does NOT reset scale - scale is managed by BoardSpawner and should not be modified.
        /// </summary>
        private void ResetToBase()
        {
            if (light2D != null)
            {
                light2D.intensity = _baseIntensity;
            }

            // DO NOT reset scale - tiles should keep their spawned scale from BoardSpawner
            // Scale punch is disabled (useScalePunch = false) so this shouldn't be needed anyway
        }

        /// <summary>
        /// Sets the glow intensity for the light (used by SequencePlayer).
        /// </summary>
        public void SetGlowIntensity(float intensity)
        {
            if (light2D != null)
            {
                light2D.intensity = Mathf.Lerp(minIntensity, maxIntensity, intensity);
            }
        }

        /// <summary>
        /// Gets the current base intensity.
        /// </summary>
        public float GetBaseIntensity()
        {
            return _baseIntensity;
        }
    }
}
