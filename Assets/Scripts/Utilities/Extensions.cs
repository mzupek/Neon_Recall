using UnityEngine;

namespace NeonRecall.Utilities
{
    /// <summary>
    /// Extension methods for common Unity operations.
    /// </summary>
    public static class Extensions
    {
        /// <summary>
        /// Converts a linear index (0-80) to row/column coordinates (0-8).
        /// </summary>
        public static (int row, int col) ToGridCoordinates(this int linearIndex, int gridSize = 9)
        {
            int row = linearIndex / gridSize;
            int col = linearIndex % gridSize;
            return (row, col);
        }

        /// <summary>
        /// Converts row/column coordinates (0-8) to a linear index (0-80).
        /// </summary>
        public static int ToLinearIndex(this (int row, int col) coordinates, int gridSize = 9)
        {
            return coordinates.row * gridSize + coordinates.col;
        }

        /// <summary>
        /// Gets a component, adding it if it doesn't exist.
        /// </summary>
        public static T GetOrAddComponent<T>(this GameObject gameObject) where T : Component
        {
            T component = gameObject.GetComponent<T>();
            if (component == null)
            {
                component = gameObject.AddComponent<T>();
            }
            return component;
        }

        /// <summary>
        /// Sets the alpha value of a color.
        /// </summary>
        public static Color WithAlpha(this Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }
    }
}

