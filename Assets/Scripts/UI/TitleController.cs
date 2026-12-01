using UnityEngine;
using UnityEngine.UI;
using NeonRecall.Game.Modes;
using NeonRecall.Shell;

namespace NeonRecall.UI
{
    /// <summary>
    /// Legacy Title wiring. Shell TitleMenuController owns Start/Continue/Settings/Quit.
    /// Kept in place; defers when the shell menu is present.
    /// </summary>
    public class TitleController : MonoBehaviour
    {
        public Button _adventureButton;
        
        void Awake()
        {
            // Ensure canvas has proper scaler for mobile safe areas
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                SafeAreaCanvasSetup.EnsureOnCanvas(canvas);
            }
            
            // Auto-find buttons if not assigned
            if (_adventureButton == null)
            {
                _adventureButton = FindButtonByName("Adventure", "Start", "AdventureButton");
            }
        }
        
        void Start()
        {
            if (FindFirstObjectByType<TitleMenuController>() != null)
            {
                Debug.Log("[TitleController] Deferred to TitleMenuController");
                enabled = false;
                return;
            }

            // Wire button events at runtime
            if (_adventureButton != null)
            {
                _adventureButton.onClick.RemoveAllListeners();
                _adventureButton.onClick.AddListener(OnAdventureClicked);
                Debug.Log("[TitleController] Adventure button wired");
            }
            else
            {
                Debug.LogError("[TitleController] Adventure button not found!");
            }
        }
        
        private void OnAdventureClicked()
        {
            Debug.Log("[TitleController] ADVENTURE clicked - starting new game");
            GameFlowManager.Instance.StartNewGame();
        }
        
        private Button FindButtonByName(params string[] searchTerms)
        {
            Button[] allButtons = FindObjectsOfType<Button>(true);
            foreach (Button btn in allButtons)
            {
                string btnName = btn.gameObject.name.ToLower();
                foreach (string term in searchTerms)
                {
                    if (btnName.Contains(term.ToLower()))
                    {
                        Debug.Log($"[TitleController] Found button: {btn.gameObject.name} (searched for {term})");
                        return btn;
                    }
                }
            }
            return null;
        }
    }
}
