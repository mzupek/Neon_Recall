using NeonRecall.Game.Run;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Controls the start button visibility based on run state.
    /// Hides button when run starts, shows it when run ends.
    /// </summary>
    public class StartButtonController : MonoBehaviour
    {
        [SerializeField] private GameObject _startButton;
        [SerializeField] private Button _startButtonComponent;

        private void Awake()
        {
            // Find button if not assigned
            if (_startButton == null)
            {
                // Try to find button on this GameObject first
                _startButtonComponent = GetComponent<Button>();
                if (_startButtonComponent != null)
                {
                    _startButton = gameObject;
                }
                else
                {
                    // Try to find button in children
                    _startButtonComponent = GetComponentInChildren<Button>();
                    if (_startButtonComponent != null)
                    {
                        _startButton = _startButtonComponent.gameObject;
                    }
                    else
                    {
                        // Last resort: search scene for button with "Start" or "Easy" in name
                        Button[] allButtons = FindObjectsOfType<Button>();
                        foreach (Button btn in allButtons)
                        {
                            if (btn.name.ToLower().Contains("start") || 
                                btn.name.ToLower().Contains("easy") ||
                                btn.name.ToLower().Contains("button"))
                            {
                                _startButton = btn.gameObject;
                                _startButtonComponent = btn;
                                Debug.Log($"[StartButtonController] Auto-found button: {btn.name}");
                                break;
                            }
                        }
                    }
                }
            }
            else
            {
                // Button assigned, get component
                if (_startButtonComponent == null)
                {
                    _startButtonComponent = _startButton.GetComponent<Button>();
                }
            }

            // Subscribe to button click to hide immediately
            if (_startButtonComponent != null)
            {
                _startButtonComponent.onClick.AddListener(OnButtonClicked);
                Debug.Log($"[StartButtonController] Subscribed to button: {_startButtonComponent.name}");
            }
            else
            {
                Debug.LogWarning("[StartButtonController] No Button component found! Button will not hide automatically.");
            }
        }

        private void Start()
        {
            // Check if run is already active and hide button
            RunController runController = FindObjectOfType<RunController>();
            if (runController != null && runController.Status != RunStatus.NotStarted)
            {
                HideButton();
            }
        }

        private void OnEnable()
        {
            // Subscribe to run events
            EventBus.OnRunStarted += OnRunStarted;
            EventBus.OnRunCompleted += OnRunCompleted;
            EventBus.OnRunFailed += OnRunFailed;
        }

        private void OnDisable()
        {
            // Unsubscribe from run events
            EventBus.OnRunStarted -= OnRunStarted;
            EventBus.OnRunCompleted -= OnRunCompleted;
            EventBus.OnRunFailed -= OnRunFailed;

            // Unsubscribe from button click
            if (_startButtonComponent != null)
            {
                _startButtonComponent.onClick.RemoveListener(OnButtonClicked);
            }
        }

        /// <summary>
        /// Called immediately when button is clicked (before run starts).
        /// </summary>
        private void OnButtonClicked()
        {
            Debug.Log("[StartButtonController] Button clicked - hiding immediately.");
            HideButton();
        }

        private void OnRunStarted(RunController run)
        {
            HideButton(); // Defensive - hide again if event fires
        }

        private void OnRunCompleted(RunController run)
        {
            ShowButton();
        }

        private void OnRunFailed(RunController run)
        {
            ShowButton();
        }

        /// <summary>
        /// Hides the start button using multiple methods for reliability.
        /// </summary>
        public void HideButton()
        {
            if (_startButton != null)
            {
                _startButton.SetActive(false);
                Debug.Log($"[StartButtonController] Button hidden: {_startButton.name}");
            }
            else
            {
                Debug.LogWarning("[StartButtonController] Cannot hide button - _startButton is null!");
            }

            // Also disable the button component itself as backup
            if (_startButtonComponent != null)
            {
                _startButtonComponent.interactable = false;
            }

            // Hide this component's GameObject as well (if it's on the button itself)
            if (gameObject != _startButton)
            {
                // If StartButtonController is on a parent, hide the button GameObject
                if (_startButton != null && _startButton != gameObject)
                {
                    _startButton.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Shows the start button.
        /// </summary>
        public void ShowButton()
        {
            if (_startButton != null)
            {
                _startButton.SetActive(true);
            }
        }
    }
}

