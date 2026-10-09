using NeonRecall.Game.Pattern;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Predict power-up highlights the next tile early.
    /// Provides a preview of what tile comes next in the pattern.
    /// Read-only preview - does not mutate playback state.
    /// </summary>
    [CreateAssetMenu(fileName = "PredictPowerUp", menuName = "Neon Recall/PowerUps/Predict Power Up")]
    public class PredictPowerUp : PowerUpBase
    {
        [SerializeField] private float _previewDuration = 2f; // How long to show the preview

        private PatternManager _patternManager;
        private SequencePlayer _sequencePlayer;

        protected override void OnActivate()
        {
            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();

            if (_sequencePlayer == null)
                _sequencePlayer = FindObjectOfType<SequencePlayer>();

            if (_patternManager != null && _sequencePlayer != null)
            {
                // Get current pattern and input index (using public property)
                var pattern = _patternManager.CurrentPattern;
                int currentInputIndex = _patternManager.CurrentInputIndex;

                if (currentInputIndex >= 0 && currentInputIndex < pattern.Count)
                {
                    int nextTileIndex = pattern[currentInputIndex];
                    // Preview the next tile (read-only, no state mutation)
                    _sequencePlayer.PreviewNextTile(nextTileIndex, _patternManager.Tiles, _previewDuration);
                    Debug.Log($"[PredictPowerUp] Previewing next tile: {nextTileIndex}");
                }
                else
                {
                    Debug.LogWarning("[PredictPowerUp] Cannot preview - invalid input index or pattern complete.");
                }
            }
            else
            {
                Debug.LogWarning("[PredictPowerUp] PatternManager or SequencePlayer not found!");
            }

            // Deactivate immediately after use (one-time use)
            Deactivate();

            EventBus.PublishPowerUpActivated(this);
        }

        protected override void OnDeactivate()
        {
            EventBus.PublishPowerUpExpired(this);
        }
    }
}

