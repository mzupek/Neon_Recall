using System.Collections.Generic;
using NeonRecall.Game.Pattern;
using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.PowerUps
{
    /// <summary>
    /// Reveal power-up replays the current pattern and keeps the next pattern lit.
    /// Gives the player another chance to see the current pattern sequence,
    /// and provides visual assistance for the next pattern by keeping tiles lit.
    /// </summary>
    [CreateAssetMenu(fileName = "RevealPowerUp", menuName = "Neon Recall/PowerUps/Reveal Power Up")]
    public class RevealPowerUp : PowerUpBase
    {
        private PatternManager _patternManager;
        private PowerUpManager _powerUpManager;
        private SequencePlayer _sequencePlayer;

        protected override void OnActivate()
        {
            
            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();

            if (_powerUpManager == null)
                _powerUpManager = FindObjectOfType<PowerUpManager>();

            if (_sequencePlayer == null)
            {
                _sequencePlayer = FindObjectOfType<SequencePlayer>();
                
            }
            else
            {
            }

            if (_patternManager != null)
            {
                // CRITICAL: Subscribe AFTER StartPatternPlayback is called
                // because StartPatternPlayback removes all subscribers and re-adds only PatternManager's
                // So we need to subscribe after that happens
                
                // Replay the current pattern (helps player remember after interruption)
                
                _patternManager.StartPatternPlayback();
                Debug.Log("[RevealPowerUp] Pattern replay triggered.");
                
                // Subscribe AFTER StartPatternPlayback (which removes all subscribers)
                if (_sequencePlayer != null)
                {
                    
                    _sequencePlayer.OnPlaybackComplete += OnPatternReplayComplete;
                    
                    Debug.Log("[RevealPowerUp] Subscribed to pattern playback completion (after StartPatternPlayback).");
                }
                else
                {
                }
                
                // Note: Pattern tiles will be kept lit after replay completes (handled in OnPatternReplayComplete)
            }
            else
            {
                Debug.LogWarning("[RevealPowerUp] PatternManager not found!");
                // If PatternManager not found, deactivate immediately
                DeactivateWhenDone();
            }

            EventBus.PublishPowerUpActivated(this);
        }

        private void OnPatternReplayComplete()
        {
            
            Debug.Log("[RevealPowerUp] Pattern replay completed - keeping pattern tiles lit.");
            
            // Keep the replayed pattern tiles lit so player can easily copy it
            if (_patternManager != null)
            {
                // Get the preserved pattern that was just replayed and keep those tiles lit
                List<int> preservedPattern = _patternManager.GetPreservedPatternForReplay();
                
                if (preservedPattern != null && preservedPattern.Count > 0)
                {
                    _patternManager.KeepPatternTilesLit(preservedPattern);
                    
                    Debug.Log($"[RevealPowerUp] Kept {preservedPattern.Count} pattern tiles lit: [{string.Join(",", preservedPattern)}]");
                }
                else
                {
                    
                    Debug.LogWarning("[RevealPowerUp] Preserved pattern is empty - cannot keep tiles lit.");
                }
            }
            
            // Unsubscribe from event
            if (_sequencePlayer != null)
            {
                _sequencePlayer.OnPlaybackComplete -= OnPatternReplayComplete;
            }
            
            // Deactivate the power-up (this will remove the icon from PowerUpUI)
            DeactivateWhenDone();
        }

        private void DeactivateWhenDone()
        {
            if (_powerUpManager != null)
            {
                _powerUpManager.DeactivatePowerUp(this);
            }
            else
            {
                // Fallback: manually deactivate if PowerUpManager not found
                Deactivate();
                EventBus.PublishPowerUpExpired(this);
            }
        }

        protected override void OnDeactivate()
        {
            
            // CRITICAL: Don't unsubscribe here if playback hasn't completed yet
            // The subscription will be removed in OnPatternReplayComplete() after the callback fires
            // Only unsubscribe if we're being deactivated for a different reason (e.g., manual deactivation)
            // We'll check if the callback has already been called by checking if _sequencePlayer is still set
            
            // Note: We intentionally DON'T unsubscribe here to prevent the subscription from being lost
            // before OnPatternReplayComplete() can be called. The subscription will be cleaned up in
            // OnPatternReplayComplete() after the pattern replay finishes.
            
            EventBus.PublishPowerUpExpired(this);
        }
        
        protected override void OnUpdateEffect(float deltaTime)
        {
            // CRITICAL: Override to prevent instant deactivation for RevealPowerUp
            // RevealPowerUp needs to stay active until OnPatternReplayComplete() is called
            // Don't call base.UpdateEffect() which would deactivate immediately due to duration = 0
            // The power-up will be deactivated manually in OnPatternReplayComplete()
        }
    }
}


