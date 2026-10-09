using NeonRecall.Game.Pattern;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Slow-Mo power-up slows down playback speed by 40% (0.6x multiplier).
    /// Makes sequences easier to follow and memorize.
    /// Effect lasts for the current round only - auto-resets at round end.
    /// </summary>
    [CreateAssetMenu(fileName = "SlowMoPowerUp", menuName = "Neon Recall/PowerUps/Slow-Mo Power Up")]
    public class SlowMoPowerUp : PowerUpBase
    {
        [SerializeField] private float _speedMultiplier = 0.6f; // 40% slower (60% of original speed)

        private SequencePlayer _sequencePlayer;
        private PatternManager _patternManager;
        private float _originalSpeed = 1f;
        private bool _isSubscribedToRoundComplete = false;

        protected override void OnActivate()
        {
            if (_sequencePlayer == null)
                _sequencePlayer = FindObjectOfType<SequencePlayer>();

            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();

            if (_sequencePlayer != null)
            {
                _originalSpeed = _sequencePlayer.PlaybackSpeed;
                _sequencePlayer.SetPlaybackSpeed(_originalSpeed * _speedMultiplier);
                Debug.Log($"[SlowMoPowerUp] ✓ SLOW-MO ACTIVE! Playback speed reduced: {_originalSpeed} → {_originalSpeed * _speedMultiplier} ({_speedMultiplier * 100:F0}% speed)");
                Debug.Log($"[SlowMoPowerUp] Pattern playback is now slower - easier to follow and memorize!");
            }

            // Subscribe to round complete to auto-reset speed
            if (_patternManager != null && !_isSubscribedToRoundComplete)
            {
                _patternManager.OnRoundComplete += OnRoundComplete;
                _isSubscribedToRoundComplete = true;
            }

            EventBus.PublishPowerUpActivated(this);
        }

        protected override void OnDeactivate()
        {
            // Unsubscribe from events
            if (_patternManager != null && _isSubscribedToRoundComplete)
            {
                _patternManager.OnRoundComplete -= OnRoundComplete;
                _isSubscribedToRoundComplete = false;
            }

            // Reset speed
            if (_sequencePlayer != null)
            {
                _sequencePlayer.SetPlaybackSpeed(_originalSpeed);
                Debug.Log($"[SlowMoPowerUp] Playback speed restored: {_originalSpeed}");
            }

            EventBus.PublishPowerUpExpired(this);
        }

        /// <summary>
        /// Called when a round completes - auto-resets speed and deactivates.
        /// </summary>
        private void OnRoundComplete(int roundNumber)
        {
            Debug.Log($"[SlowMoPowerUp] Round {roundNumber} completed - auto-deactivating Slow-Mo power-up.");
            Deactivate();
        }
    }
}


