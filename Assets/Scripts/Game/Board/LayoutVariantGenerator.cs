using System.Collections.Generic;
using System.Linq;
using NeonRecall.Game.Config;
using UnityEngine;

namespace NeonRecall.Game.Board
{
    /// <summary>
    /// Generates procedural board layout variants per level by starting from base
    /// family shapes and randomly removing tiles with guardrails (connectivity, minimum count).
    /// </summary>
    public static class LayoutVariantGenerator
    {
        /// <summary>
        /// Generates a runtime BoardDefinition for the given level in a world.
        /// Rotates through layout families, removes tiles based on depth, ensures connectivity.
        /// HARD FLOOR: Never generates fewer than 3 tiles regardless of settings.
        /// </summary>
        public static BoardDefinition GenerateLayout(
            WorldLayoutSettings settings,
            int levelInWorld,
            int gridSize,
            BoardDefinition previousLayout = null)
        {
            if (settings == null || !settings.enabled)
            {
                Debug.LogWarning($"[LayoutVariantGenerator] Layout generation disabled or no settings");
                return null;
            }

            // Pick layout families based on grid size
            LayoutFamily[] families = GetFamiliesForGridSize(gridSize);
            
            // Select family (rotate through families so same family never appears twice in a row)
            int familyIndex = (levelInWorld - 1) % families.Length;
            LayoutFamily family = families[familyIndex];

            // Get base shape for this family
            HashSet<Vector2Int> baseTiles = GetFamilyBaseShape(family, gridSize);
            
            // HARD FLOOR: Never go below 3 tiles
            const int ABSOLUTE_MIN_TILES = 3;
            int baseTileCount = baseTiles.Count;
            int minTiles = Mathf.Max(settings.minTilesPerLayout, ABSOLUTE_MIN_TILES);
            
            // Never remove so many tiles that we go below minTiles or make the shape meaningless
            minTiles = Mathf.Min(minTiles, baseTileCount - 1);
            minTiles = Mathf.Max(minTiles, ABSOLUTE_MIN_TILES); // Enforce hard floor again after clamping
            
            int maxRemovable = baseTileCount - minTiles;
            
            // Ramp removal based on depth (starts gentle, increases with level)
            int removalCount = 0;
            if (maxRemovable > 0)
            {
                float depthRatio = Mathf.Clamp01((levelInWorld - 1) / 6f); // Ramp over levels 1-7
                int minRemove = Mathf.FloorToInt(settings.minTilesRemoved * depthRatio);
                int maxRemove = Mathf.Min(Mathf.FloorToInt(settings.maxTilesRemoved * depthRatio), maxRemovable);
                removalCount = Random.Range(minRemove, maxRemove + 1);
            }

            // Generate variant by removing tiles
            HashSet<Vector2Int> layoutTiles = new HashSet<Vector2Int>(baseTiles);
            HashSet<Vector2Int> previousTiles = previousLayout != null 
                ? GetTilesFromBoardDefinition(previousLayout)
                : null;

            // Attempt removal with connectivity and uniqueness checks
            int attempts = 0;
            const int maxAttempts = 50;
            
            while (removalCount > 0 && attempts < maxAttempts)
            {
                attempts++;
                
                // Stop if we'd go below hard floor
                if (layoutTiles.Count <= ABSOLUTE_MIN_TILES)
                    break;
                
                // Try to remove a random tile
                var candidateTiles = layoutTiles.Where(t => CanRemoveTile(t, layoutTiles, ABSOLUTE_MIN_TILES)).ToList();
                if (candidateTiles.Count == 0)
                    break;

                Vector2Int toRemove = candidateTiles[Random.Range(0, candidateTiles.Count)];
                layoutTiles.Remove(toRemove);
                
                // Check if result is still 4-connected
                if (!IsFullyConnected(layoutTiles, gridSize))
                {
                    // Restore and try again
                    layoutTiles.Add(toRemove);
                    continue;
                }
                
                removalCount--;
            }

            // Ensure we differ from previous level
            if (previousTiles != null && layoutTiles.SetEquals(previousTiles))
            {
                // Force a difference by removing one more tile (respecting hard floor)
                var removable = layoutTiles.Where(t => CanRemoveTile(t, layoutTiles, ABSOLUTE_MIN_TILES)).ToList();
                if (removable.Count > 0 && layoutTiles.Count > ABSOLUTE_MIN_TILES)
                {
                    layoutTiles.Remove(removable[Random.Range(0, removable.Count)]);
                }
            }

            // Ensure generated 3x3 layouts never match the World 1 Level 1 authored board (3-tile center line: tiles 3,4,5)
            if (gridSize == 3 && layoutTiles.Count == 3)
            {
                // Check if this is the center horizontal line (positions (0,1), (1,1), (2,1))
                var centerLine = new HashSet<Vector2Int> 
                { 
                    new Vector2Int(0, 1), 
                    new Vector2Int(1, 1), 
                    new Vector2Int(2, 1) 
                };
                
                if (layoutTiles.SetEquals(centerLine))
                {
                    Debug.LogWarning("[LayoutVariantGenerator] Generated layout matches Level 1 intro board (3-tile center line) - adding one more tile");
                    // Add one adjacent tile to differentiate
                    var candidates = new List<Vector2Int> 
                    { 
                        new Vector2Int(1, 0), // above center
                        new Vector2Int(1, 2)  // below center
                    };
                    layoutTiles.Add(candidates[Random.Range(0, candidates.Count)]);
                }
            }

            // Final safety check: never return fewer than 3 tiles
            if (layoutTiles.Count < ABSOLUTE_MIN_TILES)
            {
                Debug.LogWarning($"[LayoutVariantGenerator] Generated layout had {layoutTiles.Count} tiles, restoring to base shape with {baseTiles.Count} tiles");
                layoutTiles = new HashSet<Vector2Int>(baseTiles);
            }

            // Create runtime BoardDefinition
            return CreateBoardDefinition(layoutTiles, gridSize, family.familyName);
        }

        /// <summary>
        /// Returns appropriate layout families for the given grid size.
        /// </summary>
        private static LayoutFamily[] GetFamiliesForGridSize(int gridSize)
        {
            if (gridSize <= 3)
            {
                // 3x3: Line, Plus, Corners
                return new LayoutFamily[]
                {
                    new LayoutFamily { familyName = "Line", shapeType = LayoutShapeType.Line },
                    new LayoutFamily { familyName = "Plus", shapeType = LayoutShapeType.Plus },
                    new LayoutFamily { familyName = "Corners", shapeType = LayoutShapeType.Corners }
                };
            }
            else
            {
                // 4x4+: Ring, Diamond, Zigzag
                return new LayoutFamily[]
                {
                    new LayoutFamily { familyName = "Ring", shapeType = LayoutShapeType.Ring },
                    new LayoutFamily { familyName = "Diamond", shapeType = LayoutShapeType.Diamond },
                    new LayoutFamily { familyName = "Zigzag", shapeType = LayoutShapeType.Zigzag }
                };
            }
        }

        /// <summary>
        /// Returns the base shape for a layout family on the given grid size.
        /// </summary>
        private static HashSet<Vector2Int> GetFamilyBaseShape(LayoutFamily family, int gridSize)
        {
            var tiles = new HashSet<Vector2Int>();
            int center = gridSize / 2;

            switch (family.shapeType)
            {
                case LayoutShapeType.Line:
                    // For 3x3: create L-shape or 2 adjacent rows/columns (4+ tiles) to avoid duplicating level 1's 3-tile line
                    // For 4x4+: horizontal line through center (unchanged)
                    if (gridSize <= 3)
                    {
                        // L-shape: horizontal line + one tile below center
                        for (int x = 0; x < gridSize; x++)
                            tiles.Add(new Vector2Int(x, center));
                        // Add perpendicular tile to make it 4 tiles minimum
                        if (center > 0)
                            tiles.Add(new Vector2Int(center, center - 1));
                    }
                    else
                    {
                        // Horizontal line through center (4x4+)
                        for (int x = 0; x < gridSize; x++)
                            tiles.Add(new Vector2Int(x, center));
                    }
                    break;

                case LayoutShapeType.Plus:
                    // Plus/cross through center
                    for (int x = 0; x < gridSize; x++)
                        tiles.Add(new Vector2Int(x, center));
                    for (int y = 0; y < gridSize; y++)
                        tiles.Add(new Vector2Int(center, y));
                    break;

                case LayoutShapeType.Corners:
                    // Four corners + some center tiles
                    tiles.Add(new Vector2Int(0, 0));
                    tiles.Add(new Vector2Int(gridSize - 1, 0));
                    tiles.Add(new Vector2Int(0, gridSize - 1));
                    tiles.Add(new Vector2Int(gridSize - 1, gridSize - 1));
                    if (gridSize > 2)
                    {
                        tiles.Add(new Vector2Int(center, center));
                        if (gridSize > 3)
                        {
                            tiles.Add(new Vector2Int(center - 1, center));
                            tiles.Add(new Vector2Int(center + 1, center));
                            tiles.Add(new Vector2Int(center, center - 1));
                            tiles.Add(new Vector2Int(center, center + 1));
                        }
                    }
                    break;

                case LayoutShapeType.Ring:
                    // Outer ring (perimeter)
                    for (int x = 0; x < gridSize; x++)
                    {
                        tiles.Add(new Vector2Int(x, 0));
                        tiles.Add(new Vector2Int(x, gridSize - 1));
                    }
                    for (int y = 1; y < gridSize - 1; y++)
                    {
                        tiles.Add(new Vector2Int(0, y));
                        tiles.Add(new Vector2Int(gridSize - 1, y));
                    }
                    break;

                case LayoutShapeType.Diamond:
                    // Diamond shape centered
                    for (int y = 0; y < gridSize; y++)
                    {
                        for (int x = 0; x < gridSize; x++)
                        {
                            int manhattanDist = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                            if (manhattanDist <= center)
                                tiles.Add(new Vector2Int(x, y));
                        }
                    }
                    break;

                case LayoutShapeType.Zigzag:
                    // Staircase/zigzag pattern
                    for (int i = 0; i < gridSize; i++)
                    {
                        tiles.Add(new Vector2Int(i, i));
                        if (i < gridSize - 1)
                            tiles.Add(new Vector2Int(i + 1, i));
                    }
                    break;

                case LayoutShapeType.Full:
                default:
                    // Full grid
                    for (int y = 0; y < gridSize; y++)
                        for (int x = 0; x < gridSize; x++)
                            tiles.Add(new Vector2Int(x, y));
                    break;
            }

            return tiles;
        }

        /// <summary>
        /// Checks if a tile can be safely removed (won't break connectivity or go below minimum).
        /// </summary>
        private static bool CanRemoveTile(Vector2Int tile, HashSet<Vector2Int> tiles, int minTiles)
        {
            if (tiles.Count <= minTiles)
                return false;

            var testSet = new HashSet<Vector2Int>(tiles);
            testSet.Remove(tile);
            
            // Check if remaining tiles are still connected
            return testSet.Count > 0 && IsFullyConnected(testSet, 10); // Use max grid size for bounds
        }

        /// <summary>
        /// Checks if all tiles in the set are 4-connected (no orphaned tiles).
        /// Uses flood-fill to verify connectivity.
        /// </summary>
        private static bool IsFullyConnected(HashSet<Vector2Int> tiles, int gridSize)
        {
            if (tiles.Count == 0)
                return false;
            if (tiles.Count == 1)
                return true;

            // Start flood-fill from first tile
            var visited = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            
            queue.Enqueue(tiles.First());
            visited.Add(tiles.First());

            Vector2Int[] neighbors = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();

                foreach (var offset in neighbors)
                {
                    Vector2Int neighbor = current + offset;
                    if (tiles.Contains(neighbor) && !visited.Contains(neighbor))
                    {
                        visited.Add(neighbor);
                        queue.Enqueue(neighbor);
                    }
                }
            }

            // All tiles must be reachable
            return visited.Count == tiles.Count;
        }

        /// <summary>
        /// Creates a runtime BoardDefinition from a set of tile positions.
        /// </summary>
        private static BoardDefinition CreateBoardDefinition(HashSet<Vector2Int> tiles, int gridSize, string familyName)
        {
            var definition = ScriptableObject.CreateInstance<BoardDefinition>();
            
            // Set rows and columns
            var rowsField = typeof(BoardDefinition).GetField("rows", 
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            var colsField = typeof(BoardDefinition).GetField("columns",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            
            if (rowsField != null) rowsField.SetValue(definition, gridSize);
            if (colsField != null) colsField.SetValue(definition, gridSize);

            // Convert tile positions to cell indices (row-major order)
            var activeCells = new List<int>();
            foreach (var tile in tiles.OrderBy(t => t.y).ThenBy(t => t.x))
            {
                int index = tile.y * gridSize + tile.x;
                activeCells.Add(index);
            }

            var activeCellsField = typeof(BoardDefinition).GetField("activeCells",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            if (activeCellsField != null)
            {
                activeCellsField.SetValue(definition, activeCells);
            }

            definition.name = $"Generated_{familyName}_{tiles.Count}tiles";

            return definition;
        }

        /// <summary>
        /// Creates a fallback full-grid layout.
        /// </summary>
        private static BoardDefinition CreateFullGrid(int gridSize)
        {
            var tiles = new HashSet<Vector2Int>();
            for (int y = 0; y < gridSize; y++)
                for (int x = 0; x < gridSize; x++)
                    tiles.Add(new Vector2Int(x, y));

            return CreateBoardDefinition(tiles, gridSize, "FullGrid");
        }

        /// <summary>
        /// Converts a BoardDefinition's activeCells back to grid positions.
        /// </summary>
        private static HashSet<Vector2Int> GetTilesFromBoardDefinition(BoardDefinition definition)
        {
            var tiles = new HashSet<Vector2Int>();
            int gridSize = Mathf.Max(definition.rows, definition.columns);
            
            foreach (int cellIndex in definition.activeCells)
            {
                int x = cellIndex % gridSize;
                int y = cellIndex / gridSize;
                tiles.Add(new Vector2Int(x, y));
            }
            
            return tiles;
        }
    }

    /// <summary>
    /// Layout family definition with base shape type.
    /// </summary>
    [System.Serializable]
    public class LayoutFamily
    {
        public string familyName = "Line";
        public LayoutShapeType shapeType = LayoutShapeType.Line;
    }

    /// <summary>
    /// Base shape types for layout families.
    /// </summary>
    public enum LayoutShapeType
    {
        Line,       // Horizontal or vertical line
        Plus,       // Cross/plus shape
        Corners,    // Corner tiles with center connections
        Ring,       // Outer perimeter ring
        Diamond,    // Diamond/rhombus shape
        Zigzag,     // Staircase/diagonal zigzag
        Full        // Full grid (fallback)
    }

    /// <summary>
    /// Per-world layout generation settings.
    /// </summary>
    [System.Serializable]
    public class WorldLayoutSettings
    {
        [Tooltip("Enable procedural layout generation for this world")]
        public bool enabled = false;

        [Tooltip("Grid size for this world (derived from authored boards if 0, or set explicitly)")]
        [Range(0, 5)]
        public int gridSizeOverride = 0;

        [Tooltip("Minimum tiles that must remain after removal (hard floor is 3, never go below)")]
        [Range(3, 20)]
        public int minTilesPerLayout = 5;

        [Tooltip("Minimum tiles to remove (scales with depth)")]
        [Range(0, 10)]
        public int minTilesRemoved = 0;

        [Tooltip("Maximum tiles to remove (scales with depth)")]
        [Range(0, 15)]
        public int maxTilesRemoved = 4;

        [Tooltip("Skip layout generation for first N levels (preserves gentle hand-authored ramp)")]
        [Range(0, 10)]
        public int skipFirstLevels = 0;
    }
}
