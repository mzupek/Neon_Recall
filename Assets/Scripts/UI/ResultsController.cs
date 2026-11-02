using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace NeonRecall.UI
{
    /// <summary>
    /// Displays adventure results screen with Retry and Title buttons.
    /// </summary>
    public class ResultsController : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _titleText;
        [SerializeField] private TextMeshProUGUI _scoreText;
        [SerializeField] private TextMeshProUGUI _hpText;
        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _titleButton;
        
        private void Start()
        {
            var flow = Game.Modes.GameFlowManager.Instance;
            
            if (flow == null)
            {
                Debug.LogError("[ResultsController] GameFlowManager instance is null!");
                // Show generic results
                if (_titleText != null)
                {
                    _titleText.text = "GAME OVER";
                }
                return;
            }
            
            // Display results
            bool victory = flow.CurrentEncounterIndex >= flow.Encounters.Length && flow.PlayerHP > 0;
            
            if (_titleText != null)
            {
                _titleText.text = victory ? "VICTORY" : "GAME OVER";
                _titleText.color = victory ? Color.cyan : Color.red;
            }
            else
            {
                Debug.LogWarning("[ResultsController] _titleText not assigned.");
            }
            
            if (_scoreText != null)
            {
                _scoreText.text = $"SCORE: {flow.Score}";
            }
            else
            {
                Debug.LogWarning("[ResultsController] _scoreText not assigned.");
            }
            
            if (_hpText != null)
            {
                _hpText.text = $"HP: {flow.PlayerHP} / {flow.PlayerMaxHP}";
            }
            else
            {
                Debug.LogWarning("[ResultsController] _hpText not assigned.");
            }
            
            // Wire buttons
            if (_retryButton != null)
            {
                _retryButton.onClick.AddListener(() => flow.RetryAdventure());
            }
            else
            {
                Debug.LogWarning("[ResultsController] _retryButton not assigned.");
            }
            
            if (_titleButton != null)
            {
                _titleButton.onClick.AddListener(() => flow.ReturnToTitle());
            }
            else
            {
                Debug.LogWarning("[ResultsController] _titleButton not assigned.");
            }
        }
    }
}
