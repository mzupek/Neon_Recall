using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.Game.Config
{
    public enum BoardLayoutType
    {
        Square,
        Diamond,
        Cross,
        LineHorizontal,
        LineVertical,
        Corners,
        Triangle,
        Custom
    }

    [CreateAssetMenu(fileName = "BoardDefinition", menuName = "Neon Recall/Config/Board Definition")]
    public class BoardDefinition : ScriptableObject
    {
        [Header("Grid Shape")]
        [Min(1)] public int rows = 3;
        [Min(1)] public int columns = 3;
        public BoardLayoutType layoutType = BoardLayoutType.Square;

        [Header("Mask (Row-Major Cell Indices)")]
        [Tooltip("Only these cell indices are active. Inactive cells are hidden and untappable.")]
        public List<int> activeCells = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8 };

        public bool IsCellActive(int index)
        {
            return activeCells != null && activeCells.Contains(index);
        }

        private void OnValidate()
        {
            rows = Mathf.Max(1, rows);
            columns = Mathf.Max(1, columns);

            if (activeCells == null)
            {
                activeCells = new List<int>();
            }

            int maxIndex = (rows * columns) - 1;
            for (int i = activeCells.Count - 1; i >= 0; i--)
            {
                if (activeCells[i] < 0 || activeCells[i] > maxIndex)
                {
                    activeCells.RemoveAt(i);
                }
            }
        }
    }
}
