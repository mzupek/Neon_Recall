using System.Collections;
using System.Collections.Generic;
using NeonRecall.Game.Audio;
using NeonRecall.Game.Tiles;
using UnityEngine;

namespace NeonRecall.Game.Visuals
{
    /// <summary>
    /// Centralized controller for board-wide visual effects.
    /// Handles dimming, flashing, and visual feedback for all tiles.
    /// </summary>
    public class BoardVisualsController : MonoBehaviour
    {
        [Header("Transition Settings")]
        [SerializeField] private float fadeDuration = 0.12f; // Smooth fade duration for dim/restore

        [Header("Path Visualization")]
        [SerializeField] private PathTimingConfig _pathTimingConfig = new PathTimingConfig();

        private List<TileController> _allTiles = new List<TileController>();
        private Dictionary<TileController, Color> _originalColors = new Dictionary<TileController, Color>();
        private Dictionary<TileController, Color> _originalLightColors = new Dictionary<TileController, Color>();
        private Dictionary<TileController, float> _originalBrightness = new Dictionary<TileController, float>();
        private Dictionary<TileController, Color> _currentSpriteColors = new Dictionary<TileController, Color>();
        private Dictionary<TileController, float> _currentIntensities = new Dictionary<TileController, float>();
        private Dictionary<TileController, Vector3> _originalScales = new Dictionary<TileController, Vector3>();

        // Path visualization fields
        // NOTE: Path visualizer uses single LineRenderer instance for v1.
        // Designed to expand to multiple concurrent connections later (e.g., path memory,
        // stacked glow effects) without requiring refactor. Current implementation keeps
        // max active connections = 1 for simplicity and performance.
        private bool _pathVisualizerEnabled = true; // Runtime-controlled, NOT serialized
        private LineRenderer _activeConnectionLine; // v1: single instance (designed to expand later)
        private GameObject _connectionLineContainer;
        private Material _neonLineMaterial;
        private Coroutine _activeConnectionCoroutine;

        /// <summary>
        /// Initializes the controller with the tile list.
        /// Must be called before using any visual effects.
        /// </summary>
        public void Initialize(List<TileController> tiles)
        {
            _allTiles = new List<TileController>(tiles);
            _originalColors.Clear();
            _originalLightColors.Clear();
            _originalBrightness.Clear();
            _originalScales.Clear();

            // Store original colors, brightness, and scale for each tile
            foreach (var tile in _allTiles)
            {
                if (tile != null && tile.SpriteRenderer != null)
                {
                    _originalColors[tile] = tile.SpriteRenderer.color;
                    // Store the scale at initialization (after board spawn scaling)
                    _originalScales[tile] = tile.SpriteRenderer.transform.localScale;
                }
                if (tile != null && tile.Light2D != null)
                {
                    _originalLightColors[tile] = tile.Light2D.color;
                    _originalBrightness[tile] = tile.Light2D.intensity;
                }
            }

            // Initialize path visualization system
            InitializePathVisualization();

            Debug.Log($"[BoardVisualsController] Initialized with {_allTiles.Count} tiles.");
        }

        /// <summary>
        /// Initializes the path visualization system (LineRenderer, material, container).
        /// </summary>
        private void InitializePathVisualization()
        {
            // Create container for connection lines
            _connectionLineContainer = new GameObject("PathConnectionLines");
            _connectionLineContainer.transform.SetParent(transform);
            _connectionLineContainer.transform.localPosition = Vector3.zero;

            // Create neon line material
            CreateNeonLineMaterial();

            // Create LineRenderer GameObject (disabled initially)
            GameObject lineRendererObj = new GameObject("ActiveConnectionLine");
            lineRendererObj.transform.SetParent(_connectionLineContainer.transform);
            lineRendererObj.transform.localPosition = Vector3.zero;

            _activeConnectionLine = lineRendererObj.AddComponent<LineRenderer>();
            _activeConnectionLine.enabled = false;
            _activeConnectionLine.useWorldSpace = true;
            _activeConnectionLine.positionCount = 2;
            _activeConnectionLine.startWidth = _pathTimingConfig.connectionLineWidth;
            _activeConnectionLine.endWidth = _pathTimingConfig.connectionLineWidth;
            _activeConnectionLine.material = _neonLineMaterial;
            _activeConnectionLine.sortingOrder = 10; // Above tiles, below UI
            
            // Ensure LineRenderer is visible - set sorting layer if available
            if (_activeConnectionLine.sortingLayerID == 0)
            {
                // Try to set to a visible sorting layer
                _activeConnectionLine.sortingLayerName = "Default";
            }
            
            // Set z-position to ensure it's visible (tiles are at z=0, so line should be slightly in front)
            lineRendererObj.transform.position = new Vector3(0, 0, -0.1f);
            
            Debug.Log($"[BoardVisualsController] LineRenderer initialized: width={_pathTimingConfig.connectionLineWidth}, sortingOrder={_activeConnectionLine.sortingOrder}, material={(_neonLineMaterial != null ? _neonLineMaterial.name : "NULL")}");

            Debug.Log("[BoardVisualsController] Path visualization system initialized.");
        }

        /// <summary>
        /// Creates or loads neon material for LineRenderer.
        /// </summary>
        private void CreateNeonLineMaterial()
        {
            // Try to find a suitable shader for neon/emissive lines
            // Priority: URP 2D shaders, then standard Unity shaders
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }
            if (shader == null)
            {
                shader = Shader.Find("Legacy Shaders/Particles/Additive");
            }

            if (shader != null)
            {
                _neonLineMaterial = new Material(shader);
                // Set bright neon cyan color matching tile highlight
                Color neonColor = new Color(0f, 1f, 1f, 1f); // Cyan/neon blue - fully opaque
                _neonLineMaterial.color = neonColor;
                
                // Try to enable emission if the shader supports it
                if (_neonLineMaterial.HasProperty("_EmissionColor"))
                {
                    _neonLineMaterial.SetColor("_EmissionColor", neonColor * 3f); // Brighter emission
                    _neonLineMaterial.EnableKeyword("_EMISSION");
                }
                
                // Set main color/texture properties if available
                if (_neonLineMaterial.HasProperty("_MainTex"))
                {
                    // Ensure main texture is white (if using texture-based shader)
                    _neonLineMaterial.SetColor("_Color", neonColor);
                }
                
                Debug.Log($"[BoardVisualsController] Neon line material created with shader: {shader.name}, color: {neonColor}");
            }
            else
            {
                Debug.LogError("[BoardVisualsController] Could not find suitable shader for neon line material! Line will not be visible.");
            }
        }

        /// <summary>
        /// Dims all tiles except the active one to the specified brightness with smooth
        /// fade. durationScale compresses the fade for fast playback speeds.
        /// </summary>
        public IEnumerator DimAllExcept(TileController activeTile, float brightness, float durationScale = 1f)
        {
            float duration = fadeDuration * Mathf.Max(0.1f, durationScale);
            Debug.Log($"[BoardVisualsController] Dimming all tiles except active tile to {brightness * 100f}% brightness (fade duration: {duration}s).");

            // Store current values for smooth transition
            foreach (var tile in _allTiles)
            {
                if (tile == null || tile == activeTile) continue;

                if (tile.SpriteRenderer != null)
                {
                    _currentSpriteColors[tile] = tile.SpriteRenderer.color;
                }
                if (tile.Light2D != null)
                {
                    _currentIntensities[tile] = tile.Light2D.intensity;
                }
            }

            // Smooth fade to dimmed state
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                foreach (var tile in _allTiles)
                {
                    if (tile == null || tile == activeTile) continue;

                    // Smooth dim sprite color
                    if (tile.SpriteRenderer != null && _originalColors.ContainsKey(tile) && _currentSpriteColors.ContainsKey(tile))
                    {
                        Color originalColor = _originalColors[tile];
                        Color currentColor = _currentSpriteColors[tile];
                        Color targetColor = originalColor * brightness;
                        targetColor.a = originalColor.a; // Preserve alpha
                        
                        tile.SpriteRenderer.color = Color.Lerp(currentColor, targetColor, t);
                    }

                    // Smooth dim light intensity
                    if (tile.Light2D != null && _originalBrightness.ContainsKey(tile) && _currentIntensities.ContainsKey(tile))
                    {
                        float originalIntensity = _originalBrightness[tile];
                        float currentIntensity = _currentIntensities[tile];
                        float targetIntensity = originalIntensity * brightness;
                        
                        tile.Light2D.intensity = Mathf.Lerp(currentIntensity, targetIntensity, t);
                    }
                }

                yield return null;
            }

            // Ensure final dimmed state
            foreach (var tile in _allTiles)
            {
                if (tile == null || tile == activeTile) continue;

                if (tile.SpriteRenderer != null && _originalColors.ContainsKey(tile))
                {
                    Color originalColor = _originalColors[tile];
                    Color dimmedColor = originalColor * brightness;
                    dimmedColor.a = originalColor.a;
                    tile.SpriteRenderer.color = dimmedColor;
                }

                if (tile.Light2D != null && _originalBrightness.ContainsKey(tile))
                {
                    float originalIntensity = _originalBrightness[tile];
                    tile.Light2D.intensity = originalIntensity * brightness;
                }
            }
        }

        /// <summary>
        /// Restores all tiles to their original brightness and color with smooth fade.
        /// durationScale compresses the fade for fast playback speeds.
        /// </summary>
        public IEnumerator RestoreAllTiles(float durationScale = 1f)
        {
            float duration = fadeDuration * Mathf.Max(0.1f, durationScale);
            Debug.Log($"[BoardVisualsController] Restoring all tiles to original brightness (fade duration: {duration}s).");

            // Store current values for smooth transition
            foreach (var tile in _allTiles)
            {
                if (tile == null) continue;

                if (tile.SpriteRenderer != null)
                {
                    _currentSpriteColors[tile] = tile.SpriteRenderer.color;
                }
                if (tile.Light2D != null)
                {
                    _currentIntensities[tile] = tile.Light2D.intensity;
                }
            }

            // Smooth fade to restored state
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                foreach (var tile in _allTiles)
                {
                    if (tile == null) continue;

                    // Smooth restore sprite color
                    if (tile.SpriteRenderer != null && _originalColors.ContainsKey(tile) && _currentSpriteColors.ContainsKey(tile))
                    {
                        Color currentColor = _currentSpriteColors[tile];
                        Color targetColor = _originalColors[tile];
                        
                        tile.SpriteRenderer.color = Color.Lerp(currentColor, targetColor, t);
                    }

                    // Smooth restore light intensity
                    if (tile.Light2D != null && _originalBrightness.ContainsKey(tile) && _currentIntensities.ContainsKey(tile))
                    {
                        float currentIntensity = _currentIntensities[tile];
                        float targetIntensity = _originalBrightness[tile];
                        
                        tile.Light2D.intensity = Mathf.Lerp(currentIntensity, targetIntensity, t);
                    }
                }

                yield return null;
            }

            // Ensure final restored state
            foreach (var tile in _allTiles)
            {
                if (tile == null) continue;

                if (tile.SpriteRenderer != null && _originalColors.ContainsKey(tile))
                {
                    tile.SpriteRenderer.color = _originalColors[tile];
                }

                if (tile.Light2D != null && _originalBrightness.ContainsKey(tile))
                {
                    tile.Light2D.intensity = _originalBrightness[tile];
                }
            }
        }

        /// <summary>
        /// Instantly dims ALL tiles to the given brightness (no fade, no exceptions).
        /// Used by the Blackout modifier to darken the board during the recall phase.
        /// Restore with RestoreAllTilesInstant().
        /// </summary>
        public void DimAllInstant(float brightness)
        {
            foreach (var tile in _allTiles)
            {
                if (tile == null) continue;

                if (tile.SpriteRenderer != null && _originalColors.ContainsKey(tile))
                {
                    Color originalColor = _originalColors[tile];
                    Color dimmedColor = originalColor * brightness;
                    dimmedColor.a = originalColor.a;
                    tile.SpriteRenderer.color = dimmedColor;
                }

                if (tile.Light2D != null && _originalBrightness.ContainsKey(tile))
                {
                    tile.Light2D.intensity = _originalBrightness[tile] * brightness;
                }
            }
        }

        /// <summary>
        /// Instantly restores all tiles to their original brightness and color (no fade).
        /// Used to ensure no visual artifacts remain after pattern playback.
        /// Also stops all pulse animations - but does NOT modify tile scales (they stay as spawned).
        /// </summary>
        public void RestoreAllTilesInstant()
        {
            Debug.Log("[BoardVisualsController] Instantly restoring all tiles to original state and stopping all effects.");

            foreach (var tile in _allTiles)
            {
                if (tile == null) continue;

                // Stop all pulse animations and effects (this will reset light intensity, but NOT scale)
                tile.StopEffects();

                // Restore sprite color
                if (tile.SpriteRenderer != null && _originalColors.ContainsKey(tile))
                {
                    tile.SpriteRenderer.color = _originalColors[tile];
                }

                // Restore light color and intensity
                if (tile.Light2D != null && _originalBrightness.ContainsKey(tile))
                {
                    if (_originalLightColors.ContainsKey(tile))
                    {
                        tile.Light2D.color = _originalLightColors[tile];
                    }
                    tile.Light2D.intensity = _originalBrightness[tile];
                }

                // DO NOT modify tile scales - they should remain as spawned
                // TilePulse.StopPulse() will handle resetting its own scale if needed
            }
        }

        /// <summary>
        /// Flashes all tiles green briefly to indicate success.
        /// </summary>
        public IEnumerator FlashSuccess()
        {
            Debug.Log("[BoardVisualsController] Flashing success (green) on all tiles.");

            Color successColor = Color.green;
            float flashDuration = 0.15f;
            float elapsed = 0f;

            // Flash all tiles green
            foreach (var tile in _allTiles)
            {
                if (tile == null) continue;

                if (tile.SpriteRenderer != null)
                {
                    tile.SpriteRenderer.color = successColor;
                }
                if (tile.Light2D != null)
                {
                    tile.Light2D.color = successColor;
                    tile.Light2D.intensity = _originalBrightness.ContainsKey(tile) 
                        ? _originalBrightness[tile] * 2f 
                        : 2f;
                }
            }

            // Wait for flash duration
            while (elapsed < flashDuration)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            // Restore original colors
            foreach (var tile in _allTiles)
            {
                if (tile == null) continue;

                if (tile.SpriteRenderer != null && _originalColors.ContainsKey(tile))
                {
                    tile.SpriteRenderer.color = _originalColors[tile];
                }
                if (tile.Light2D != null && _originalBrightness.ContainsKey(tile))
                {
                    tile.Light2D.color = _originalLightColors.ContainsKey(tile) ? _originalLightColors[tile] : _originalColors[tile];
                    tile.Light2D.intensity = _originalBrightness[tile];
                }
            }

            yield return null;
        }

        /// <summary>
        /// Flashes the wrong tile red first, then flashes the entire board red.
        /// </summary>
        public IEnumerator FlashFailure(TileController wrongTile)
        {
            Debug.Log($"[BoardVisualsController] Flashing failure (red) - wrong tile first, then whole board.");

            Color failureColor = Color.red;
            float wrongTileFlashDuration = 0.25f;
            float boardFlashDuration = 0.2f;

            // First: Flash wrong tile red
            if (wrongTile != null)
            {
                Debug.Log($"[BoardVisualsController] Flashing wrong tile {wrongTile.TileIndex} red.");
                
                yield return wrongTile.FlashColor(failureColor, wrongTileFlashDuration);
            }

            // Then: Flash entire board red
            Debug.Log("[BoardVisualsController] Flashing entire board red.");
            float elapsed = 0f;

            foreach (var tile in _allTiles)
            {
                if (tile == null) continue;

                if (tile.SpriteRenderer != null)
                {
                    tile.SpriteRenderer.color = failureColor;
                }
                if (tile.Light2D != null)
                {
                    tile.Light2D.color = failureColor;
                    tile.Light2D.intensity = _originalBrightness.ContainsKey(tile) 
                        ? _originalBrightness[tile] * 2f 
                        : 2f;
                }
            }

            // Wait for board flash duration
            while (elapsed < boardFlashDuration)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            // Restore original colors
            foreach (var tile in _allTiles)
            {
                if (tile == null) continue;

                if (tile.SpriteRenderer != null && _originalColors.ContainsKey(tile))
                {
                    tile.SpriteRenderer.color = _originalColors[tile];
                }
                if (tile.Light2D != null && _originalBrightness.ContainsKey(tile))
                {
                    tile.Light2D.color = _originalLightColors.ContainsKey(tile) ? _originalLightColors[tile] : _originalColors[tile];
                    tile.Light2D.intensity = _originalBrightness[tile];
                }
            }

            yield return null;
        }

        #region Path Visualization

        /// <summary>
        /// Sets whether the path visualizer is enabled at runtime.
        /// Can be controlled by difficulty profiles, power-ups, or tutorial systems.
        /// </summary>
        public void SetPathVisualizerEnabled(bool enabled)
        {
            _pathVisualizerEnabled = enabled;
            Debug.Log($"[BoardVisualsController] Path visualizer {(enabled ? "enabled" : "disabled")}.");
        }

        /// <summary>
        /// Returns true if path visualizer should be shown for the given pattern length.
        /// Checks both enable flag and minimum pattern length threshold.
        /// </summary>
        public bool ShouldShowPathVisualizer(int patternLength)
        {
            // Path visualizer disabled - always return false
            return false;
            // Original: return _pathVisualizerEnabled && patternLength >= _pathTimingConfig.minPatternLengthForPath;
        }

        /// <summary>
        /// Gets the path timing configuration for external systems (e.g., SequencePlayer).
        /// </summary>
        public PathTimingConfig GetPathTimingConfig()
        {
            return _pathTimingConfig;
        }

        /// <summary>
        /// Draws a neon connection line from one tile to another.
        /// Animates the line drawing and handles cleanup automatically.
        /// </summary>
        public void DrawNeonConnection(TileController from, TileController to)
        {
            // Path visualizer disabled - exit early to prevent sound effects
            return;
            
            if (from == null || to == null)
            {
                Debug.LogWarning("[BoardVisualsController] Cannot draw connection - null tile reference.");
                return;
            }

            if (_activeConnectionLine == null)
            {
                Debug.LogWarning("[BoardVisualsController] Cannot draw connection - LineRenderer not initialized.");
                return;
            }

            // Stop any active connection animation (edge case protection)
            if (_activeConnectionCoroutine != null)
            {
                StopCoroutine(_activeConnectionCoroutine);
                _activeConnectionCoroutine = null;
            }

            Debug.Log($"[PathVisualizer] Drawing connection from tile {from.TileIndex} → {to.TileIndex}");

            // Path visualizer sound effect disabled
            // Original code:
            // if (AudioManager.Instance != null)
            // {
            //     AudioManager.Instance.PlayFX(); // Plays FX clip (path visualizer sound) for connection lines
            //     Debug.Log("[PathVisualizer] Playing path visualizer sound effect");
            // }

            // Start animation coroutine
            _activeConnectionCoroutine = StartCoroutine(AnimateConnectionLine(_activeConnectionLine, from, to));
        }

        /// <summary>
        /// Clears all active path connection lines with fade-out animation.
        /// </summary>
        public void ClearNeonConnections()
        {
            if (_activeConnectionLine == null || !_activeConnectionLine.enabled)
            {
                return;
            }

            Debug.Log("[PathVisualizer] Clearing path visuals");

            // Stop any active animation
            if (_activeConnectionCoroutine != null)
            {
                StopCoroutine(_activeConnectionCoroutine);
                _activeConnectionCoroutine = null;
            }

            // Only start fade-out coroutine if GameObject is active
            // If inactive (e.g., during OnDisable), just disable the line directly
            if (gameObject.activeInHierarchy)
            {
                _activeConnectionCoroutine = StartCoroutine(FadeOutConnectionLine(_activeConnectionLine));
            }
            else
            {
                // GameObject is inactive - just disable the line directly
                if (_activeConnectionLine != null)
                {
                    _activeConnectionLine.enabled = false;
                }
            }
        }

        /// <summary>
        /// Animates the connection line from start tile to end tile.
        /// </summary>
        private IEnumerator AnimateConnectionLine(LineRenderer line, TileController from, TileController to)
        {
            if (line == null || from == null || to == null)
            {
                Debug.LogWarning("[PathVisualizer] Cannot animate connection - null reference");
                yield break;
            }

            // Enable the line renderer
            line.enabled = true;

            // Set start position (ensure z-depth is slightly in front of tiles)
            Vector3 startPos = from.transform.position;
            Vector3 endPos = to.transform.position;
            startPos.z = -0.1f; // Ensure line is in front of tiles
            endPos.z = -0.1f;

            // Set initial positions
            line.SetPosition(0, startPos);
            line.SetPosition(1, startPos);
            
            Debug.Log($"[PathVisualizer] Drawing line from {startPos} to {endPos}, line enabled={line.enabled}, width={line.startWidth}, material={line.material?.name ?? "NULL"}");

            // Animate line from start to end
            float elapsed = 0f;
            float duration = _pathTimingConfig.pathAnimationDuration;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // Interpolate end position from start to target
                Vector3 currentEndPos = Vector3.Lerp(startPos, endPos, t);
                line.SetPosition(1, currentEndPos);

                yield return null;
            }

            // Ensure final position
            line.SetPosition(1, endPos);

            // Line is now fully drawn, will fade out when ClearNeonConnections() is called
            _activeConnectionCoroutine = null;
        }

        /// <summary>
        /// Fades out the connection line before disabling it.
        /// </summary>
        private IEnumerator FadeOutConnectionLine(LineRenderer line)
        {
            if (line == null || !line.enabled)
                yield break;

            float elapsed = 0f;
            float duration = _pathTimingConfig.pathFadeDuration;
            Color startColor = line.material.color;
            Color endColor = new Color(startColor.r, startColor.g, startColor.b, 0f);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // Fade alpha
                Color currentColor = Color.Lerp(startColor, endColor, t);
                line.material.color = currentColor;

                yield return null;
            }

            // Disable and reset
            line.enabled = false;
            line.material.color = startColor; // Reset color for next use
            _activeConnectionCoroutine = null;
        }

        /// <summary>
        /// Defensive cleanup on disable/interruption.
        /// Prevents orphaned path visuals if playback coroutine is interrupted.
        /// </summary>
        private void OnDisable()
        {
            ClearNeonConnections();
        }

        #endregion
    }
}

