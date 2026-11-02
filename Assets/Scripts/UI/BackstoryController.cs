using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using TMPro;

namespace NeonRecall.UI
{
    /// <summary>
    /// Displays typewriter-style backstory text panels.
    /// Text data comes from a ScriptableObject (BackstoryData).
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
        
        private int _currentPanelIndex = 0;
        private bool _isTyping = false;
        private Coroutine _typeCoroutine;
        
        private void Start()
        {
            LogTimestamp("[BackstoryController] Start() called");
            
            // Validate UI references
            if (_textDisplay == null)
            {
                Debug.LogError("[BackstoryController] _textDisplay not assigned! Cannot show text.");
                enabled = false;
                return;
            }
            
            LogTimestamp("[BackstoryController] UI validated, loading data...");
            
            // Try to load backstory data
            if (_backstoryData == null)
            {
                _backstoryData = Resources.Load<BackstoryData>("BackstoryData");
            }
            
            if (_backstoryData == null)
            {
                LogTimestamp("[BackstoryController] BackstoryData not found, skipping to walk scene");
                Game.Modes.GameFlowManager.Instance.ResumeAdventure();
                return;
            }
            
            LogTimestamp("[BackstoryController] BackstoryData loaded successfully");
            
            // Wire up buttons
            if (_continueButton != null)
            {
                _continueButton.onClick.AddListener(OnContinue);
            }
            else
            {
                Debug.LogWarning("[BackstoryController] _continueButton not assigned.");
            }
            
            if (_skipButton != null)
            {
                _skipButton.onClick.AddListener(OnSkip);
            }
            else
            {
                Debug.LogWarning("[BackstoryController] _skipButton not assigned.");
            }
            
            ShowPanel(0);
        }
        
        private void ShowPanel(int index)
        {
            if (_backstoryData == null || index >= _backstoryData.panels.Length)
            {
                // Done with backstory
                Game.Modes.GameFlowManager.Instance.ResumeAdventure();
                return;
            }
            
            _currentPanelIndex = index;
            
            if (_typeCoroutine != null)
            {
                StopCoroutine(_typeCoroutine);
            }
            
            _typeCoroutine = StartCoroutine(TypeText(_backstoryData.panels[index]));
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
            if (_isTyping)
            {
                // Skip typing animation
                if (_typeCoroutine != null)
                {
                    StopCoroutine(_typeCoroutine);
                }
                _textDisplay.text = _backstoryData.panels[_currentPanelIndex];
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
            Game.Modes.GameFlowManager.Instance.ResumeAdventure();
        }
    }
}
