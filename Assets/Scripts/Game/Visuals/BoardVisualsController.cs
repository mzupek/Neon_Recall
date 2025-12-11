using System.Collections;
using System.Collections.Generic;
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

        private List<TileController> _allTiles = new List<TileController>();
        private Dictionary<TileController, Color> _originalColors = new Dictionary<TileController, Color>();
        private Dictionary<TileController, float> _originalBrightness = new Dictionary<TileController, float>();
        private Dictionary<TileController, Color> _currentSpriteColors = new Dictionary<TileController, Color>();
        private Dictionary<TileController, float> _currentIntensities = new Dictionary<TileController, float>();

        /// <summary>
        /// Initializes the controller with the tile list.
        /// Must be called before using any visual effects.
        /// </summary>
        public void Initialize(List<TileController> tiles)
        {
            _allTiles = new List<TileController>(tiles);
            _originalColors.Clear();
            _originalBrightness.Clear();

            // Store original colors and brightness for each tile
            foreach (var tile in _allTiles)
            {
                if (tile != null && tile.SpriteRenderer != null)
                {
                    _originalColors[tile] = tile.SpriteRenderer.color;
                }
                if (tile != null && tile.Light2D != null)
                {
                    _originalBrightness[tile] = tile.Light2D.intensity;
                }
            }

            Debug.Log($"[BoardVisualsController] Initialized with {_allTiles.Count} tiles.");
        }

        /// <summary>
        /// Dims all tiles except the active one to the specified brightness with smooth fade.
        /// </summary>
        public IEnumerator DimAllExcept(TileController activeTile, float brightness)
        {
            Debug.Log($"[BoardVisualsController] Dimming all tiles except active tile to {brightness * 100f}% brightness (fade duration: {fadeDuration}s).");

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
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / fadeDuration);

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
        /// </summary>
        public IEnumerator RestoreAllTiles()
        {
            Debug.Log($"[BoardVisualsController] Restoring all tiles to original brightness (fade duration: {fadeDuration}s).");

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
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / fadeDuration);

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
                    tile.Light2D.color = _originalColors[tile];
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
                    tile.Light2D.color = _originalColors[tile];
                    tile.Light2D.intensity = _originalBrightness[tile];
                }
            }

            yield return null;
        }
    }
}

