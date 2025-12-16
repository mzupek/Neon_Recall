using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Arranges difficulty buttons in a horizontal row with equal spacing.
    /// Works with buttons that are children of this GameObject or assigned manually.
    /// </summary>
    public class DifficultyButtonLayout : MonoBehaviour
    {
        [Header("Layout Settings")]
        [SerializeField] private float _spacing = 200f; // Space between buttons
        [SerializeField] private bool _centerHorizontally = true; // Center the row
        [SerializeField] private bool _centerVertically = true; // Center vertically
        [SerializeField] private float _verticalOffset = 0f; // Vertical position offset

        [Header("Button References (Auto-detected if empty)")]
        [SerializeField] private Button[] _buttons;

        private void Start()
        {
            ArrangeButtons();
        }

        /// <summary>
        /// Arranges buttons in a horizontal row with equal spacing.
        /// </summary>
        [ContextMenu("Arrange Buttons")]
        public void ArrangeButtons()
        {
            // Auto-detect buttons if not assigned
            if (_buttons == null || _buttons.Length == 0)
            {
                _buttons = GetComponentsInChildren<Button>(true); // Include inactive buttons
            }

            if (_buttons == null || _buttons.Length == 0)
            {
                Debug.LogWarning("[DifficultyButtonLayout] No buttons found to arrange!");
                return;
            }

            // Filter out null buttons
            System.Collections.Generic.List<Button> validButtons = new System.Collections.Generic.List<Button>();
            foreach (Button btn in _buttons)
            {
                if (btn != null && btn.gameObject != null)
                {
                    validButtons.Add(btn);
                }
            }

            if (validButtons.Count == 0)
            {
                Debug.LogWarning("[DifficultyButtonLayout] No valid buttons found!");
                return;
            }

            // Calculate total width
            float totalWidth = 0f;
            float[] buttonWidths = new float[validButtons.Count];

            for (int i = 0; i < validButtons.Count; i++)
            {
                RectTransform rt = validButtons[i].GetComponent<RectTransform>();
                if (rt != null)
                {
                    buttonWidths[i] = rt.rect.width;
                    totalWidth += buttonWidths[i];
                }
            }

            // Add spacing between buttons
            totalWidth += _spacing * (validButtons.Count - 1);

            // Calculate starting X position (centered)
            float startX = _centerHorizontally ? -totalWidth / 2f : 0f;

            // Position each button
            float currentX = startX;
            for (int i = 0; i < validButtons.Count; i++)
            {
                RectTransform rt = validButtons[i].GetComponent<RectTransform>();
                if (rt != null)
                {
                    // Set anchor to center for easier positioning
                    rt.anchorMin = new Vector2(0.5f, _centerVertically ? 0.5f : 0f);
                    rt.anchorMax = new Vector2(0.5f, _centerVertically ? 0.5f : 0f);
                    rt.pivot = new Vector2(0.5f, 0.5f);

                    // Position button
                    float buttonCenterX = currentX + (buttonWidths[i] / 2f);
                    rt.anchoredPosition = new Vector2(buttonCenterX, _verticalOffset);

                    // Move to next button position
                    currentX += buttonWidths[i] + _spacing;

                    Debug.Log($"[DifficultyButtonLayout] Positioned {validButtons[i].name} at X={buttonCenterX:F1}, Y={_verticalOffset:F1}");
                }
            }

            Debug.Log($"[DifficultyButtonLayout] Arranged {validButtons.Count} buttons in a row. Total width: {totalWidth:F1}");
        }

        /// <summary>
        /// Hides all buttons in this layout.
        /// </summary>
        public void HideAllButtons()
        {
            if (_buttons == null || _buttons.Length == 0)
            {
                _buttons = GetComponentsInChildren<Button>(true);
            }

            foreach (Button btn in _buttons)
            {
                if (btn != null && btn.gameObject != null)
                {
                    btn.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Shows all buttons in this layout.
        /// </summary>
        public void ShowAllButtons()
        {
            if (_buttons == null || _buttons.Length == 0)
            {
                _buttons = GetComponentsInChildren<Button>(true);
            }

            foreach (Button btn in _buttons)
            {
                if (btn != null && btn.gameObject != null)
                {
                    btn.gameObject.SetActive(true);
                }
            }
        }
    }
}

