using NeonRecall.Scoring;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Displays current score, high score, and combo information.
    /// Updates in real-time based on scoring events.
    /// </summary>
    public class ScoreDisplay : MonoBehaviour
    {
        [SerializeField] private Text _scoreText;
        [SerializeField] private Text _highScoreText;
        [SerializeField] private Text _comboText;

        private ScoringSystem _scoringSystem;

        private void Awake()
        {
            if (_scoringSystem == null)
                _scoringSystem = FindObjectOfType<ScoringSystem>();
        }

        private void OnEnable()
        {
            EventBus.OnScoreUpdated += UpdateScore;
            EventBus.OnComboIncreased += UpdateCombo;
        }

        private void OnDisable()
        {
            EventBus.OnScoreUpdated -= UpdateScore;
            EventBus.OnComboIncreased -= UpdateCombo;
        }

        private void Start()
        {
            UpdateScore(_scoringSystem != null ? _scoringSystem.CurrentScoreInt : 0);
            UpdateCombo(0);
        }

        private void UpdateScore(int score)
        {
            if (_scoreText != null)
            {
                _scoreText.text = $"Score: {score:N0}";
            }

            if (_scoringSystem != null && _highScoreText != null)
            {
                _highScoreText.text = $"High: {_scoringSystem.ScoreData.highScore:N0}";
            }
        }

        private void UpdateCombo(int combo)
        {
            if (_comboText != null)
            {
                if (combo > 0)
                {
                    _comboText.text = $"Combo: {combo}x";
                    _comboText.gameObject.SetActive(true);
                }
                else
                {
                    _comboText.gameObject.SetActive(false);
                }
            }
        }
    }
}

