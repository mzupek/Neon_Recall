using UnityEngine;

namespace NeonRecall.Game.Pattern
{
    /// <summary>
    /// Defines a named recurring shape pattern (like Tetris pieces).
    /// Stores relative grid offsets that work on any grid size.
    /// </summary>
    [CreateAssetMenu(fileName = "PatternShape", menuName = "Neon Recall/Pattern/Pattern Shape")]
    public class PatternShape : ScriptableObject
    {
        [Header("Shape Definition")]
        [Tooltip("Display name shown to player when recognized (e.g., 'L-Shape', 'Zigzag').")]
        public string shapeName = "New Shape";

        [Tooltip("Relative grid offsets from anchor point. Format: x,y pairs. Example: 0,0 | 1,0 | 0,1 for L-shape.")]
        [TextArea(3, 10)]
        public string offsetsData = "0,0\n1,0\n0,1";

        [Header("Visual")]
        [Tooltip("Icon shown in HUD when shape is recognized (optional).")]
        public Sprite icon;

        [Tooltip("Color tint for shape visualization (optional).")]
        public Color shapeColor = Color.white;

        // Cached parsed offsets
        private Vector2Int[] _cachedOffsets;
        private bool _offsetsParsed = false;

        /// <summary>
        /// Gets the relative grid offsets for this shape.
        /// Parses from offsetsData on first access.
        /// </summary>
        public Vector2Int[] GetOffsets()
        {
            if (!_offsetsParsed)
            {
                ParseOffsets();
            }
            return _cachedOffsets;
        }

        /// <summary>
        /// Parses the offsetsData string into Vector2Int array.
        /// Format: "x,y" per line (e.g., "0,0\n1,0\n0,1").
        /// </summary>
        private void ParseOffsets()
        {
            _offsetsParsed = true;

            if (string.IsNullOrWhiteSpace(offsetsData))
            {
                Debug.LogWarning($"[PatternShape] {shapeName} has empty offsetsData!");
                _cachedOffsets = new Vector2Int[0];
                return;
            }

            string[] lines = offsetsData.Split(new[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
            _cachedOffsets = new Vector2Int[lines.Length];

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                string[] parts = line.Split(',');

                if (parts.Length >= 2 && int.TryParse(parts[0].Trim(), out int x) && int.TryParse(parts[1].Trim(), out int y))
                {
                    _cachedOffsets[i] = new Vector2Int(x, y);
                }
                else
                {
                    Debug.LogWarning($"[PatternShape] {shapeName} has invalid offset line: '{line}'");
                    _cachedOffsets[i] = Vector2Int.zero;
                }
            }
        }

        /// <summary>
        /// Converts relative offsets to absolute tile indices on a given grid.
        /// </summary>
        /// <param name="anchorX">Anchor column (0-based)</param>
        /// <param name="anchorY">Anchor row (0-based)</param>
        /// <param name="gridSize">Grid size (assumes square grid)</param>
        /// <returns>Array of tile indices, or empty if out of bounds</returns>
        public int[] ToTileIndices(int anchorX, int anchorY, int gridSize)
        {
            Vector2Int[] offsets = GetOffsets();
            int[] indices = new int[offsets.Length];

            for (int i = 0; i < offsets.Length; i++)
            {
                int x = anchorX + offsets[i].x;
                int y = anchorY + offsets[i].y;

                // Check bounds
                if (x < 0 || x >= gridSize || y < 0 || y >= gridSize)
                {
                    // Out of bounds - return empty array
                    return new int[0];
                }

                // Convert 2D to 1D index (row-major)
                indices[i] = y * gridSize + x;
            }

            return indices;
        }

        /// <summary>
        /// Checks if this shape fits at the given anchor on the grid.
        /// </summary>
        public bool FitsOnGrid(int anchorX, int anchorY, int gridSize)
        {
            Vector2Int[] offsets = GetOffsets();

            foreach (var offset in offsets)
            {
                int x = anchorX + offset.x;
                int y = anchorY + offset.y;

                if (x < 0 || x >= gridSize || y < 0 || y >= gridSize)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Gets the bounding box size of this shape.
        /// </summary>
        public Vector2Int GetBounds()
        {
            Vector2Int[] offsets = GetOffsets();
            if (offsets.Length == 0)
                return Vector2Int.zero;

            int minX = int.MaxValue, minY = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue;

            foreach (var offset in offsets)
            {
                minX = Mathf.Min(minX, offset.x);
                minY = Mathf.Min(minY, offset.y);
                maxX = Mathf.Max(maxX, offset.x);
                maxY = Mathf.Max(maxY, offset.y);
            }

            return new Vector2Int(maxX - minX + 1, maxY - minY + 1);
        }

        private void OnValidate()
        {
            // Force re-parse when data changes in editor
            _offsetsParsed = false;

            // Validate on change
            Vector2Int[] offsets = GetOffsets();
            if (offsets.Length == 0)
            {
                Debug.LogWarning($"[PatternShape] {shapeName} has no valid offsets!");
            }
        }
    }
}
