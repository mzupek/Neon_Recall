using NeonRecall.Game.Pattern;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Tempo Freeze power-up slows down playback speed.
    /// Makes sequences easier to follow and memorize.
    /// </summary>
    [CreateAssetMenu(fileName = "TempoFreezePowerUp", menuName = "Neon Recall/PowerUps/Tempo Freeze Power Up")]
    public class TempoFreezePowerUp : PowerUpBase
    {
        [SerializeField] private float _speedMultiplier = 0.5f;

        private SequencePlayer _sequencePlayer;
        private float _originalSpeed = 1f;

        protected override void OnActivate()
        {
            if (_sequencePlayer == null)
                _sequencePlayer = FindObjectOfType<SequencePlayer>();

            if (_sequencePlayer != null)
            {
                _originalSpeed = _sequencePlayer.PlaybackSpeed;
                _sequencePlayer.SetPlaybackSpeed(_originalSpeed * _speedMultiplier);
            }

            EventBus.PublishPowerUpActivated(this);
        }

        protected override void OnDeactivate()
        {
            if (_sequencePlayer != null)
            {
                _sequencePlayer.SetPlaybackSpeed(_originalSpeed);
            }

            EventBus.PublishPowerUpExpired(this);
        }
    }
}

