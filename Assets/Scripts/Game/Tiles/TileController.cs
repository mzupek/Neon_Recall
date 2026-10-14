using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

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
        private TileDepthEffect _depthEffect;

        [Header("Tile Properties")]
        public int tileIndex = -1;
        public Color tileColor = Color.white;

        [Header("Visual Feedback")]
        [SerializeField] private float pulseIntensityMultiplier = 1.5f;
        [SerializeField] private float scalePunchAmount = 0.1f;

        [Header("Order Number Display")]
        [SerializeField] private GameObject _orderNumberCanvasPrefab; // Optional prefab for order number UI
        private GameObject _orderNumberCanvasInstance;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        private TextMeshProUGUI _orderNumberText;
#endif

        private Color _baseColor;
        private Color _baseLightColor;
        private bool _inputEnabled = true;

        public int TileIndex => tileIndex;
        public Color TileColor => tileColor;
        public SpriteRenderer SpriteRenderer => spriteRenderer;
        public Light2D Light2D => light2D;
        public TileAudio TileAudio => tileAudio;
        public TilePulse TilePulse => tilePulse;
        
        /// <summary>
        /// Enables or disables input on this tile (used during transitions).
        /// </summary>
        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
        }
        
        /// <summary>
        /// Returns true if input is currently enabled on this tile.
        /// </summary>
        public bool IsInputEnabled()
        {
            return _inputEnabled;
        }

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
            
            // Get or add depth effect
            _depthEffect = GetComponent<TileDepthEffect>();
            if (_depthEffect == null)
            {
                _depthEffect = gameObject.AddComponent<TileDepthEffect>();
            }

            if (spriteRenderer != null)
            {
                _baseColor = spriteRenderer.color;
            }
            if (light2D != null)
            {
                _baseLightColor = light2D.color;
            }
            
            // Initialize order number display system
            InitializeOrderNumberDisplay();
        }
        
        /// <summary>
        /// Initializes the order number display system for showing sequence order.
        /// </summary>
        private void InitializeOrderNumberDisplay()
        {
            // Create a Canvas child for UI elements (world space)
            GameObject canvasObj = new GameObject("OrderNumberCanvas");
            canvasObj.transform.SetParent(transform);
            canvasObj.transform.localPosition = Vector3.zero;
            canvasObj.transform.localRotation = Quaternion.identity;
            canvasObj.transform.localScale = Vector3.one;
            
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100; // High sorting order to render above tiles
            
            // CanvasScaler is optional for world space canvas - skip it
            // CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            // scaler.dynamicPixelsPerUnit = 10f;
            
            // Create text object
            GameObject textObj = new GameObject("OrderNumberText");
            textObj.transform.SetParent(canvasObj.transform);
            textObj.transform.localPosition = Vector3.zero;
            textObj.transform.localRotation = Quaternion.identity;
            textObj.transform.localScale = Vector3.one * 0.01f; // Scale down for world space
            
            RectTransform rectTransform = textObj.AddComponent<RectTransform>();
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.sizeDelta = Vector2.zero;
            rectTransform.anchoredPosition = Vector2.zero;
            
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            _orderNumberText = textObj.AddComponent<TextMeshProUGUI>();
            _orderNumberText.text = "";
            _orderNumberText.fontSize = 72f;
            _orderNumberText.alignment = TextAlignmentOptions.Center;
            _orderNumberText.color = Color.white;
            _orderNumberText.fontStyle = FontStyles.Bold;
            // Note: enableRaycastTarget doesn't exist on TextMeshProUGUI - it's a UI.Text property
            
            // Add outline for visibility
            _orderNumberText.outlineWidth = 0.2f;
            _orderNumberText.outlineColor = Color.black;
#endif
            
            _orderNumberCanvasInstance = canvasObj;
            _orderNumberCanvasInstance.SetActive(false); // Hidden by default
        }

        /// <summary>
        /// Initializes the tile with index and theme color.
        /// The sprite uses a darkened idle color for contrast; the light keeps the full
        /// theme color so pulses read as "brightening" toward the theme color.
        /// </summary>
        /// <param name="index">Tile index on the board.</param>
        /// <param name="color">Full-brightness theme color.</param>
        /// <param name="idleBrightness">Sprite brightness multiplier while idle (0-1).</param>
        public void Initialize(int index, Color color, float idleBrightness = 1f)
        {
            Debug.Log($"[TileController] Initialize() called: index={index}, position={transform.position}");

            // Ensure both the field and property are set correctly
            tileIndex = index;
            if (tileAudio == null) tileAudio = GetComponent<TileAudio>();
            if (tileAudio != null) tileAudio.AssignPitch(index);
            
            Debug.Log($"[TileController] TileIndex set to {TileIndex} for tile at {transform.position}");

            tileColor = color;

            Color idleColor = color * Mathf.Clamp01(idleBrightness);
            idleColor.a = color.a;
            _baseColor = idleColor;

            // Apply darkened idle color to sprite
            if (spriteRenderer != null)
            {
                spriteRenderer.color = idleColor;
            }

            // Apply full theme color to light (intensity controls perceived brightness)
            if (light2D != null)
            {
                light2D.color = color;
                _baseLightColor = color; // Keep reset state in sync with the theme color
            }

            // Initialize tile depth effect
            if (_depthEffect != null)
            {
                _depthEffect.Initialize(idleColor);
            }

            // Tile audio pitch assignment intentionally disabled in Phase 1.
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
            
            // Trigger depth press effect
            if (_depthEffect != null)
            {
                _depthEffect.PressDown();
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

            // INSTRUMENT FIX: Don't stop audio when stopping visual effects
            // Let notes ring out naturally like an instrument
            // Audio will finish on its own when the clip completes
            // Only stop audio if explicitly requested via StopAudio() method
        }
        
        /// <summary>
        /// Stops audio playback (use this if you need to explicitly stop audio).
        /// StopEffects() no longer stops audio to allow instrument-like ring-out.
        /// </summary>
        public void StopAudio()
        {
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
        
        /// <summary>
        /// Shows an order number on this tile (for Reveal power-up).
        /// </summary>
        /// <param name="orderNumber">The order number to display (1-based)</param>
        public void ShowOrderNumber(int orderNumber)
        {
            if (_orderNumberCanvasInstance == null)
            {
                InitializeOrderNumberDisplay();
            }
            
            if (_orderNumberCanvasInstance != null)
            {
                _orderNumberCanvasInstance.SetActive(true);
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                if (_orderNumberText != null)
                {
                    _orderNumberText.text = orderNumber.ToString();
                }
#endif
            }
        }
        
        /// <summary>
        /// Hides the order number display.
        /// </summary>
        public void HideOrderNumber()
        {
            if (_orderNumberCanvasInstance != null)
            {
                _orderNumberCanvasInstance.SetActive(false);
            }
        }
    }
}
