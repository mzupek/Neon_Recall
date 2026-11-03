using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using TMPro;

namespace NeonRecall.UI
{
    /// <summary>
    /// Displays typewriter-style backstory text panels.
    /// Runtime-resilient: auto-finds or creates all UI elements.
    /// </summary>
    public class BackstoryController : MonoBehaviour
    {
        private void LogTimestamp(string message)
        {
            Debug.Log($"[{System.DateTime.Now:HH:mm:ss.fff}] {message}");
        }
        
        [SerializeField] private TextMeshProUGUI _textDisplay;
        [SerializeField] private Button _continueButton;
        [SerializeField] private Button _skipButton;
        [SerializeField] private BackstoryData _backstoryData;
        [SerializeField] private CanvasGroup _canvasGroup;
        
        private int _currentPanelIndex = 0;
        private bool _isTyping = false;
        private Coroutine _typeCoroutine;
        
        // Built-in fallback text if BackstoryData is missing
        private static readonly string[] DEFAULT_BACKSTORY = new string[]
        {
            "THE NEON APOCALYPSE\n\nThe world ended in a cascade of data.\nMemory itself became the battlefield.",
            "FRAGMENTS REMAIN\n\nYou are a data courier.\nYour mission: reconstruct the past\nfrom corrupted memory shards.",
            "THE CITY REMEMBERS\n\nEach encounter is a gateway.\nEach pattern, a key.\nThe truth awaits beyond the static."
        };
        
        private void Start()
        {
            LogTimestamp("[BackstoryController] Start() called");
            
            // Auto-find or create all UI elements
            SetupUI();
            
            // Load or use fallback backstory data
            LoadBackstoryData();
            
            // Wire up buttons
            WireButtons();
            
            // Show first panel
            ShowPanel(0);
        }
        
        private void SetupUI()
        {
            // Find or create Canvas
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                LogTimestamp("[BackstoryController] No Canvas found, creating...");
                GameObject canvasObj = new GameObject("Canvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvasObj.AddComponent<CanvasScaler>();
                canvasObj.AddComponent<GraphicRaycaster>();
                
                _canvasGroup = canvasObj.AddComponent<CanvasGroup>();
            }
            
            // Find or get CanvasGroup
            if (_canvasGroup == null)
            {
                _canvasGroup = canvas.GetComponent<CanvasGroup>();
                if (_canvasGroup == null)
                {
                    _canvasGroup = canvas.gameObject.AddComponent<CanvasGroup>();
                }
            }
            
            // Ensure EventSystem exists
            UnityEngine.EventSystems.EventSystem eventSystem = FindObjectOfType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystem == null)
            {
                LogTimestamp("[BackstoryController] No EventSystem found, creating...");
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }
            
            // Find or create TextMeshProUGUI for display
            if (_textDisplay == null)
            {
                _textDisplay = GameObject.Find("StoryText")?.GetComponent<TextMeshProUGUI>();
            }
            
            if (_textDisplay == null)
            {
                LogTimestamp("[BackstoryController] Creating text display at runtime");
                GameObject textObj = new GameObject("StoryText");
                textObj.transform.SetParent(canvas.transform, false);
                
                RectTransform rt = textObj.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.1f, 0.3f);
                rt.anchorMax = new Vector2(0.9f, 0.7f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                
                _textDisplay = textObj.AddComponent<TextMeshProUGUI>();
                _textDisplay.fontSize = 24;
                _textDisplay.color = Color.cyan;
                _textDisplay.alignment = TextAlignmentOptions.Center;
                _textDisplay.enableWordWrapping = true;
                
                // Try to load LegacyRuntime font
                TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/LegacyRuntime SDF");
                if (font != null)
                {
                    _textDisplay.font = font;
                }
            }
            
            // Find or create Continue button
            if (_continueButton == null)
            {
                _continueButton = GameObject.Find("ContinueButton")?.GetComponent<Button>();
            }
            
            if (_continueButton == null)
            {
                LogTimestamp("[BackstoryController] Creating Continue button at runtime");
                _continueButton = CreateButton("ContinueButton", canvas.transform, new Vector2(0, -250), "CONTINUE");
            }
            
            // Find or create Skip button
            if (_skipButton == null)
            {
                _skipButton = GameObject.Find("SkipButton")?.GetComponent<Button>();
            }
            
            if (_skipButton == null)
            {
                LogTimestamp("[BackstoryController] Creating Skip button at runtime");
                _skipButton = CreateButton("SkipButton", canvas.transform, new Vector2(0, -320), "SKIP");
            }
            
            LogTimestamp("[BackstoryController] UI setup complete");
        }
        
        private Button CreateButton(string name, Transform parent, Vector2 position, string labelText)
        {
            GameObject buttonObj = new GameObject(name);
            buttonObj.transform.SetParent(parent, false);
            
            RectTransform rt = buttonObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(200, 50);
            
            Image img = buttonObj.AddComponent<Image>();
            img.color = new Color(0.1f, 0.3f, 0.5f, 0.8f);
            img.raycastTarget = true;
            
            Button btn = buttonObj.AddComponent<Button>();
            btn.targetGraphic = img;
            
            // Add label
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(buttonObj.transform, false);
            
            RectTransform labelRt = labelObj.AddComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            
            TextMeshProUGUI label = labelObj.AddComponent<TextMeshProUGUI>();
            label.text = labelText;
            label.fontSize = 18;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            
            return btn;
        }
        
        private void LoadBackstoryData()
        {
            LogTimestamp("[BackstoryController] Loading backstory data...");
            
            if (_backstoryData == null)
            {
                _backstoryData = Resources.Load<BackstoryData>("BackstoryData");
            }
            
            if (_backstoryData == null)
            {
                LogTimestamp("[BackstoryController] BackstoryData not found, using built-in default");
            }
            else
            {
                LogTimestamp("[BackstoryController] BackstoryData loaded successfully");
            }
        }
        
        private void WireButtons()
        {
            if (_continueButton != null)
            {
                _continueButton.onClick.RemoveAllListeners();
                _continueButton.onClick.AddListener(OnContinue);
                LogTimestamp("[BackstoryController] Continue button wired");
            }
            else
            {
                Debug.LogError("[BackstoryController] _continueButton still null after setup!");
            }
            
            if (_skipButton != null)
            {
                _skipButton.onClick.RemoveAllListeners();
                _skipButton.onClick.AddListener(OnSkip);
                LogTimestamp("[BackstoryController] Skip button wired");
            }
            else
            {
                Debug.LogError("[BackstoryController] _skipButton still null after setup!");
            }
        }
        
        private void ShowPanel(int index)
        {
            string[] panels = (_backstoryData != null) ? _backstoryData.panels : DEFAULT_BACKSTORY;
            
            if (panels == null || panels.Length == 0 || index >= panels.Length)
            {
                // Done with backstory
                LogTimestamp("[BackstoryController] Backstory complete, resuming adventure");
                Game.Modes.GameFlowManager.Instance.ResumeAdventure();
                return;
            }
            
            _currentPanelIndex = index;
            
            if (_typeCoroutine != null)
            {
                StopCoroutine(_typeCoroutine);
            }
            
            _typeCoroutine = StartCoroutine(TypeText(panels[index]));
        }
        
        private IEnumerator TypeText(string text)
        {
            _isTyping = true;
            _textDisplay.text = "";
            
            foreach (char c in text)
            {
                _textDisplay.text += c;
                yield return new WaitForSeconds(0.03f);
            }
            
            _isTyping = false;
        }
        
        private void OnContinue()
        {
            string[] panels = (_backstoryData != null) ? _backstoryData.panels : DEFAULT_BACKSTORY;
            
            if (_isTyping)
            {
                // Skip typing animation
                if (_typeCoroutine != null)
                {
                    StopCoroutine(_typeCoroutine);
                }
                _textDisplay.text = panels[_currentPanelIndex];
                _isTyping = false;
            }
            else
            {
                // Next panel
                ShowPanel(_currentPanelIndex + 1);
            }
        }
        
        private void OnSkip()
        {
            LogTimestamp("[BackstoryController] User skipped backstory");
            Game.Modes.GameFlowManager.Instance.ResumeAdventure();
        }
    }
}
