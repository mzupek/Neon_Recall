using UnityEngine;

namespace NeonRecall.UI
{
    /// <summary>
    /// Controls showing/hiding the theme selection panel.
    /// Can be used for simple show/hide or extended with animations/sound effects.
    /// </summary>
    public class ThemeSelectionPanelController : MonoBehaviour
    {
        [Header("Panel Reference")]
        [Tooltip("The theme selection panel GameObject to show/hide.")]
        [SerializeField] private GameObject _themeSelectionPanel;

        private void Awake()
        {
            // Auto-find panel if not assigned
            if (_themeSelectionPanel == null)
            {
                _themeSelectionPanel = GameObject.Find("ThemeSelectionPanel");
                if (_themeSelectionPanel == null)
                {
                    Debug.LogWarning("[ThemeSelectionPanelController] ThemeSelectionPanel not found! Make sure it exists in the scene.");
                }
            }
        }

        /// <summary>
        /// Shows the theme selection panel.
        /// </summary>
        public void ShowThemeSelection()
        {
            if (_themeSelectionPanel != null)
            {
                _themeSelectionPanel.SetActive(true);
                Debug.Log("[ThemeSelectionPanelController] Theme selection panel shown.");
            }
            else
            {
                Debug.LogWarning("[ThemeSelectionPanelController] Cannot show panel - ThemeSelectionPanel is null!");
            }
        }

        /// <summary>
        /// Hides the theme selection panel.
        /// </summary>
        public void HideThemeSelection()
        {
            if (_themeSelectionPanel != null)
            {
                _themeSelectionPanel.SetActive(false);
                Debug.Log("[ThemeSelectionPanelController] Theme selection panel hidden.");
            }
            else
            {
                Debug.LogWarning("[ThemeSelectionPanelController] Cannot hide panel - ThemeSelectionPanel is null!");
            }
        }

        /// <summary>
        /// Toggles the theme selection panel visibility.
        /// </summary>
        public void ToggleThemeSelection()
        {
            if (_themeSelectionPanel != null)
            {
                _themeSelectionPanel.SetActive(!_themeSelectionPanel.activeSelf);
                Debug.Log($"[ThemeSelectionPanelController] Theme selection panel toggled to: {_themeSelectionPanel.activeSelf}");
            }
        }
    }
}

