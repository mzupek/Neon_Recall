using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using TMPro;

namespace NeonRecall.UI
{
    /// <summary>
    /// Displays glitchy neon encounter transition card before puzzle.
    /// </summary>
    public class TransitionController : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _encounterNameText;
        [SerializeField] private TextMeshProUGUI _encounterSubtitleText;
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private float _displayDuration = 2f;
        
        private void Start()
        {
            // Auto-find text refs if not assigned
            if (_encounterNameText == null)
            {
                var nameGo = GameObject.Find("EncounterName");
                if (nameGo != null)
                {
                    _encounterNameText = nameGo.GetComponent<TextMeshProUGUI>();
                }
            }
            
            if (_encounterSubtitleText == null)
            {
                var subtitleGo = GameObject.Find("Subtitle");
                if (subtitleGo != null)
                {
                    _encounterSubtitleText = subtitleGo.GetComponent<TextMeshProUGUI>();
                }
            }
            
            // Validate canvas group for fading
            if (_canvasGroup == null)
            {
                _canvasGroup = GetComponentInParent<CanvasGroup>();
                if (_canvasGroup == null)
                {
                    Debug.LogWarning("[TransitionController] _canvasGroup not found, will not fade.");
                }
            }
            
            var flowManager = Game.Modes.GameFlowManager.Instance;
            if (flowManager == null)
            {
                Debug.LogError("[TransitionController] GameFlowManager instance is null! Cannot get encounter data.");
                // Still try to transition after a delay
                StartCoroutine(ShowAndTransition());
                return;
            }
            
            var encounter = flowManager.GetCurrentEncounter();
            if (encounter != null && encounter.encounterConfig != null)
            {
                if (_encounterNameText != null)
                {
                    _encounterNameText.text = encounter.encounterConfig.enemyId.ToUpper();
                }
                else
                {
                    Debug.LogWarning("[TransitionController] _encounterNameText not assigned.");
                }
                
                if (_encounterSubtitleText != null)
                {
                    string subtitle = "PREPARE FOR ENCOUNTER";
                    if (encounter.encounterConfig.enemyId.Contains("gate", System.StringComparison.OrdinalIgnoreCase))
                    {
                        subtitle = "BREACH THE LOCK";
                    }
                    else if (encounter.encounterConfig.enemyId.Contains("bridge", System.StringComparison.OrdinalIgnoreCase))
                    {
                        subtitle = "CROSS THE GAP";
                    }
                    else if (encounter.encounterConfig.enemyId.Contains("drone", System.StringComparison.OrdinalIgnoreCase))
                    {
                        subtitle = "DRONE ENGAGED";
                    }
                    else if (encounter.encounterConfig.enemyId.Contains("boss", System.StringComparison.OrdinalIgnoreCase))
                    {
                        subtitle = "BOSS FIGHT";
                    }
                    
                    _encounterSubtitleText.text = subtitle;
                }
                else
                {
                    Debug.LogWarning("[TransitionController] _encounterSubtitleText not assigned.");
                }
            }
            else
            {
                Debug.LogWarning("[TransitionController] No current encounter found.");
            }
            
            StartCoroutine(ShowAndTransition());
        }
        
        private IEnumerator ShowAndTransition()
        {
            // Fade in
            if (_canvasGroup != null)
            {
                float elapsed = 0f;
                float fadeDuration = 0.5f;
                while (elapsed < fadeDuration)
                {
                    elapsed += Time.deltaTime;
                    _canvasGroup.alpha = elapsed / fadeDuration;
                    yield return null;
                }
                _canvasGroup.alpha = 1f;
            }
            
            // Hold
            yield return new WaitForSeconds(_displayDuration);
            
            // Fade out
            if (_canvasGroup != null)
            {
                float elapsed = 0f;
                float fadeDuration = 0.5f;
                while (elapsed < fadeDuration)
                {
                    elapsed += Time.deltaTime;
                    _canvasGroup.alpha = 1f - (elapsed / fadeDuration);
                    yield return null;
                }
            }
            
            // Load puzzle scene
            Game.Modes.GameFlowManager.Instance.LoadPuzzleScene();
        }
    }
}
