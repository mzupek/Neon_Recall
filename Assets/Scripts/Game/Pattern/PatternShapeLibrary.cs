using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.Game.Pattern
{
    /// <summary>
    /// Library of recurring pattern shapes (like Tetris pieces).
    /// Used by PatternManager to generate learnable, recognizable patterns.
    /// </summary>
    [CreateAssetMenu(fileName = "PatternShapeLibrary", menuName = "Neon Recall/Pattern/Pattern Shape Library")]
    public class PatternShapeLibrary : ScriptableObject
    {
        [Header("Shape Collection")]
        [Tooltip("All available pattern shapes in this library.")]
        public List<PatternShape> shapes = new List<PatternShape>();

        [Header("Generation Settings")]
        [Tooltip("Chance per round of using a shape vs random tile (0-1). 1.0 = always use shapes.")]
        [Range(0f, 1f)]
        public float shapeChance = 0.7f;

        /// <summary>
        /// Gets a random shape from the library that fits on the given grid.
        /// </summary>
        /// <param name="gridSize">Grid size (assumes square grid)</param>
        /// <param name="maxAttempts">Max attempts to find a fitting shape</param>
        /// <returns>A random shape that fits, or null if none found</returns>
        public PatternShape GetRandomShape(int gridSize, int maxAttempts = 20)
        {
            if (shapes == null || shapes.Count == 0)
            {
                Debug.LogWarning("[PatternShapeLibrary] No shapes in library!");
                return null;
            }

            // Try to find a shape that fits
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                PatternShape shape = shapes[Random.Range(0, shapes.Count)];
                
                if (shape == null)
                    continue;

                // Check if shape can fit anywhere on grid
                Vector2Int bounds = shape.GetBounds();
                if (bounds.x <= gridSize && bounds.y <= gridSize)
                {
                    return shape;
                }
            }

            Debug.LogWarning($"[PatternShapeLibrary] Could not find shape that fits on {gridSize}x{gridSize} grid after {maxAttempts} attempts");
            return null;
        }

        /// <summary>
        /// Finds a random valid anchor position for a shape on the grid.
        /// </summary>
        /// <param name="shape">Shape to place</param>
        /// <param name="gridSize">Grid size (assumes square grid)</param>
        /// <param name="maxAttempts">Max attempts to find a valid position</param>
        /// <returns>Anchor position (x, y) or (-1, -1) if none found</returns>
        public Vector2Int FindRandomAnchor(PatternShape shape, int gridSize, int maxAttempts = 20)
        {
            if (shape == null)
                return new Vector2Int(-1, -1);

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                int anchorX = Random.Range(0, gridSize);
                int anchorY = Random.Range(0, gridSize);

                if (shape.FitsOnGrid(anchorX, anchorY, gridSize))
                {
                    return new Vector2Int(anchorX, anchorY);
                }
            }

            Debug.LogWarning($"[PatternShapeLibrary] Could not find valid anchor for shape {shape.shapeName} on {gridSize}x{gridSize} grid after {maxAttempts} attempts");
            return new Vector2Int(-1, -1);
        }

        /// <summary>
        /// Generates tile indices for a shape at a random valid position.
        /// </summary>
        /// <param name="shape">Shape to generate</param>
        /// <param name="gridSize">Grid size (assumes square grid)</param>
        /// <returns>Array of tile indices, or empty if failed</returns>
        public int[] GenerateShapeTiles(PatternShape shape, int gridSize)
        {
            Vector2Int anchor = FindRandomAnchor(shape, gridSize);
            
            if (anchor.x == -1 || anchor.y == -1)
            {
                return new int[0];
            }

            return shape.ToTileIndices(anchor.x, anchor.y, gridSize);
        }

        /// <summary>
        /// Checks if we should use a shape this round (vs random tile).
        /// </summary>
        public bool ShouldUseShape()
        {
            return Random.value < shapeChance;
        }

        private void OnValidate()
        {
            // Ensure shape chance is in valid range
            shapeChance = Mathf.Clamp01(shapeChance);
        }
    }
}
