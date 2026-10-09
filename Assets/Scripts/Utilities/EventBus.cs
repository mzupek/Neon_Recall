using NeonRecall.UI;
using UnityEngine;

namespace NeonRecall.Utilities
{
    /// <summary>
    /// Centralized event bus for decoupled communication between systems.
    /// Provides static events for common game events.
    /// </summary>
    public static class EventBus
    {
        // Grid Events
        public static event System.Action<int> OnTileTapped;
        public static event System.Action<int> OnTileActivated;
        public static event System.Action OnGridReady;

        // Sequence Events
        public static event System.Action<System.Collections.Generic.List<int>> OnSequenceUpdated;
        public static event System.Action OnSequencePlaybackComplete;
        public static event System.Action OnSequenceValidated;
        public static event System.Action OnSequenceFailed;

        // Pattern Shape Events
        public static event System.Action<Game.Pattern.PatternShape> OnPatternStarted;
        public static event System.Action<Game.Pattern.PatternShape> OnShapeRecognized;

        // Input Events
        public static event System.Action OnInputEnabled;
        public static event System.Action OnInputDisabled;

        // Scoring Events
        public static event System.Action<int> OnScoreUpdated;
        public static event System.Action<int> OnComboIncreased;
        public static event System.Action OnHighScoreBeaten;

        // Power-Up Events
        public static event System.Action<PowerUps.PowerUpBase> OnPowerUpActivated;
        public static event System.Action<PowerUps.PowerUpBase> OnPowerUpExpired;
        public static event System.Action<PowerUps.PowerUpBase> OnPowerUpCollected;
        public static event System.Action<PowerUps.PowerUpType> OnPowerUpRewarded;
        public static event System.Action<PowerUps.PowerUpType> OnPowerUpUnlockedAndRewarded;

        // Game State Events
        public static event System.Action<Core.GameState> OnStateChanged;
        public static event System.Action OnGamePaused;
        public static event System.Action OnGameResumed;

        // Progression Events
        public static event System.Action<Progression.WorldData> OnWorldUnlocked;
        public static event System.Action OnLevelCompleted;
        public static event System.Action OnProgressSaved;

        // Run Events (New)
        public static event System.Action<Game.Run.RunStatus> OnRunStatusChanged;
        public static event System.Action<Game.Run.RunPhase> OnRunPhaseChanged;
        public static event System.Action<int> OnDepthChanged;
        public static event System.Action<int> OnStreakChanged;
        public static event System.Action<Game.Run.RunController> OnRunStarted;
        public static event System.Action<Game.Run.RunController> OnRunCompleted;
        public static event System.Action<Game.Run.RunController> OnRunFailed;
        public static event System.Action<Game.Config.DifficultyProfile> OnDifficultyProfileLocked;
        public static event System.Action<Game.Config.LevelConfig> OnLevelConfigCompleted;

        // Round Events
        public static event System.Action<int> OnRoundChanged;

        // Arcade milestone events (platform hooks: future Game Center / Play Games
        // leaderboards and achievements attach to these as a thin adapter layer)
        public static event System.Action<int> OnArcadeLevelReached;
        public static event System.Action<Progression.WorldData, int> OnWorldEntered;
        public static event System.Action OnCampaignCompleted;
        /// <summary>finalScore, highestLevelReached, runDurationSeconds</summary>
        public static event System.Action<long, int, float> OnRunEnded;

        // Energy Events (current, max) - the Endless Arcade life resource
        public static event System.Action<int, int> OnEnergyChanged;

        // Bonus Events
        public enum BonusType
        {
            PointMultiplier,
            ExtraLife,
            ScoreBoost
        }
        public static event System.Action<BonusType, string> OnBonusAwarded;

        // Audio Events
        public static event System.Action OnAudioPlayed;
        public static event System.Action OnMusicChanged;

        // Visual FX Events
        public static event System.Action<int> OnEffectSpawned;
        public static event System.Action OnEffectComplete;

        // Publish Methods
        public static void PublishTileTapped(int index) => OnTileTapped?.Invoke(index);
        public static void PublishTileActivated(int index) => OnTileActivated?.Invoke(index);
        public static void PublishGridReady() => OnGridReady?.Invoke();

        public static void PublishSequenceUpdated(System.Collections.Generic.List<int> sequence) => OnSequenceUpdated?.Invoke(sequence);
        public static void PublishSequencePlaybackComplete() => OnSequencePlaybackComplete?.Invoke();
        public static void PublishSequenceValidated() => OnSequenceValidated?.Invoke();
        public static void PublishSequenceFailed() => OnSequenceFailed?.Invoke();

        public static void PublishPatternStarted(Game.Pattern.PatternShape shape) => OnPatternStarted?.Invoke(shape);
        public static void PublishShapeRecognized(Game.Pattern.PatternShape shape) => OnShapeRecognized?.Invoke(shape);

        public static void PublishInputEnabled() => OnInputEnabled?.Invoke();
        public static void PublishInputDisabled() => OnInputDisabled?.Invoke();

        public static void PublishScoreUpdated(int score) => OnScoreUpdated?.Invoke(score);
        public static void PublishComboIncreased(int combo) => OnComboIncreased?.Invoke(combo);
        public static void PublishHighScoreBeaten() => OnHighScoreBeaten?.Invoke();

        public static void PublishPowerUpActivated(PowerUps.PowerUpBase powerUp) => OnPowerUpActivated?.Invoke(powerUp);
        public static void PublishPowerUpExpired(PowerUps.PowerUpBase powerUp) => OnPowerUpExpired?.Invoke(powerUp);
        public static void PublishPowerUpCollected(PowerUps.PowerUpBase powerUp) => OnPowerUpCollected?.Invoke(powerUp);
        public static void PublishPowerUpRewarded(PowerUps.PowerUpType powerUpType)
        {
            int subscriberCount = OnPowerUpRewarded?.GetInvocationList().Length ?? 0;
            UnityEngine.Debug.Log($"[EventBus] PublishPowerUpRewarded({powerUpType}) - {subscriberCount} subscriber(s)");
            
            // If no subscribers, try to find and initialize PowerUpRewardNotification
            if (subscriberCount == 0)
            {
                UnityEngine.Debug.LogWarning("[EventBus] No subscribers to OnPowerUpRewarded - attempting to find PowerUpRewardNotification...");
                
                // Try finding active GameObject first
                var notification = UnityEngine.Object.FindObjectOfType<UI.PowerUpRewardNotification>();
                
                if (notification == null)
                {
                    // Try finding inactive GameObjects too
                    var allNotifications = UnityEngine.Resources.FindObjectsOfTypeAll<UI.PowerUpRewardNotification>();
                    
                    if (allNotifications.Length > 0)
                    {
                        notification = allNotifications[0];
                        
                        UnityEngine.Debug.LogWarning($"[EventBus] Found PowerUpRewardNotification but it's INACTIVE! GameObject: {notification.gameObject.name}, ActiveSelf: {notification.gameObject.activeSelf}, ActiveInHierarchy: {notification.gameObject.activeInHierarchy}, Script Enabled: {notification.enabled}");
                        
                        // Try to enable it and initialize
                        if (!notification.gameObject.activeSelf)
                        {
                            notification.gameObject.SetActive(true);
                            UnityEngine.Debug.Log("[EventBus] Enabled PowerUpRewardNotification GameObject - it should initialize now.");
                        }
                    }
                }
                
                if (notification != null)
                {
                    // Check parent state
                    Transform parent = notification.transform.parent;
                    string parentInfo = parent != null ? $"Parent: {parent.name}, Parent ActiveSelf: {parent.gameObject.activeSelf}, Parent ActiveInHierarchy: {parent.gameObject.activeInHierarchy}" : "No parent";
                    
                    UnityEngine.Debug.Log($"[EventBus] Found PowerUpRewardNotification - GameObject: {notification.gameObject.name}, ActiveSelf: {notification.gameObject.activeSelf}, ActiveInHierarchy: {notification.gameObject.activeInHierarchy}, Script Enabled: {notification.enabled}, {parentInfo}");
                    
                    // If GameObject is active but script might not be initialized, try to force initialization
                    // by toggling the GameObject (this will call Awake/Start if they haven't run)
                    if (notification.gameObject.activeInHierarchy && !notification.enabled)
                    {
                        UnityEngine.Debug.LogWarning("[EventBus] PowerUpRewardNotification script component is disabled - enabling it...");
                        notification.enabled = true;
                    }
                }
                else
                {
                    
                    UnityEngine.Debug.LogError("[EventBus] PowerUpRewardNotification GameObject not found in scene! Please add it to your scene.");
                }
            }
            
            // Reward events fire synchronously from inside the round-completion flow.
            // A UI exception here must never abort gameplay (it would freeze the
            // level-up transition), so isolate subscribers from the game loop.
            try
            {
                OnPowerUpRewarded?.Invoke(powerUpType);
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogError($"[EventBus] OnPowerUpRewarded subscriber threw: {e}");
            }
        }
        public static void PublishPowerUpUnlockedAndRewarded(PowerUps.PowerUpType powerUpType)
        {
            int subscriberCount = OnPowerUpUnlockedAndRewarded?.GetInvocationList().Length ?? 0;
            UnityEngine.Debug.Log($"[EventBus] PublishPowerUpUnlockedAndRewarded({powerUpType}) - {subscriberCount} subscriber(s)");
            try
            {
                OnPowerUpUnlockedAndRewarded?.Invoke(powerUpType);
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogError($"[EventBus] OnPowerUpUnlockedAndRewarded subscriber threw: {e}");
            }
        }

        public static void PublishStateChanged(Core.GameState state) => OnStateChanged?.Invoke(state);
        public static void PublishGamePaused() => OnGamePaused?.Invoke();
        public static void PublishGameResumed() => OnGameResumed?.Invoke();

        public static void PublishWorldUnlocked(Progression.WorldData world) => OnWorldUnlocked?.Invoke(world);
        public static void PublishLevelCompleted() => OnLevelCompleted?.Invoke();
        public static void PublishProgressSaved() => OnProgressSaved?.Invoke();

        // Run Event Publishers (New)
        public static void PublishRunStatusChanged(Game.Run.RunStatus status) => OnRunStatusChanged?.Invoke(status);
        public static void PublishRunPhaseChanged(Game.Run.RunPhase phase) => OnRunPhaseChanged?.Invoke(phase);
        public static void PublishDepthChanged(int depth)
        {
            int subscriberCount = OnDepthChanged?.GetInvocationList().Length ?? 0;
            if (subscriberCount > 0)
            {
                UnityEngine.Debug.Log($"[EventBus] PublishDepthChanged({depth}) - {subscriberCount} subscriber(s)");
            }
            else
            {
                UnityEngine.Debug.LogWarning($"[EventBus] PublishDepthChanged({depth}) - NO SUBSCRIBERS!");
            }
            OnDepthChanged?.Invoke(depth);
        }
        public static void PublishStreakChanged(int streak) => OnStreakChanged?.Invoke(streak);
        public static void PublishRunStarted(Game.Run.RunController run) => OnRunStarted?.Invoke(run);
        public static void PublishRunCompleted(Game.Run.RunController run) => OnRunCompleted?.Invoke(run);
        public static void PublishRunFailed(Game.Run.RunController run) => OnRunFailed?.Invoke(run);
        public static void PublishDifficultyProfileLocked(Game.Config.DifficultyProfile profile) => OnDifficultyProfileLocked?.Invoke(profile);
        public static void PublishLevelConfigCompleted(Game.Config.LevelConfig level) => OnLevelConfigCompleted?.Invoke(level);

        // Round Event Publishers
        public static void PublishRoundChanged(int roundNumber)
        {
            UnityEngine.Debug.Log($"[EventBus] PublishRoundChanged({roundNumber})");
            OnRoundChanged?.Invoke(roundNumber);
        }

        // Arcade Milestone Publishers (platform hooks)
        public static void PublishArcadeLevelReached(int level)
        {
            UnityEngine.Debug.Log($"[EventBus] PublishArcadeLevelReached({level})");
            OnArcadeLevelReached?.Invoke(level);
        }

        public static void PublishWorldEntered(Progression.WorldData world, int level)
        {
            UnityEngine.Debug.Log($"[EventBus] PublishWorldEntered({(world != null ? world.WorldName : "null")}, level {level})");
            OnWorldEntered?.Invoke(world, level);
        }

        public static void PublishCampaignCompleted()
        {
            UnityEngine.Debug.Log("[EventBus] PublishCampaignCompleted()");
            OnCampaignCompleted?.Invoke();
        }

        public static void PublishRunEnded(long finalScore, int highestLevel, float durationSeconds)
        {
            UnityEngine.Debug.Log($"[EventBus] PublishRunEnded(score={finalScore}, level={highestLevel}, duration={durationSeconds:F1}s)");
            OnRunEnded?.Invoke(finalScore, highestLevel, durationSeconds);
        }

        // Energy Event Publishers
        public static void PublishEnergyChanged(int current, int max)
        {
            UnityEngine.Debug.Log($"[EventBus] PublishEnergyChanged({current}/{max})");
            OnEnergyChanged?.Invoke(current, max);
        }

        // Bonus Event Publishers
        public static void PublishBonusAwarded(BonusType type, string message)
        {
            UnityEngine.Debug.Log($"[EventBus] PublishBonusAwarded({type}, {message})");
            OnBonusAwarded?.Invoke(type, message);
        }

        public static void PublishAudioPlayed() => OnAudioPlayed?.Invoke();
        public static void PublishMusicChanged() => OnMusicChanged?.Invoke();

        public static void PublishEffectSpawned(int tileIndex) => OnEffectSpawned?.Invoke(tileIndex);
        public static void PublishEffectComplete() => OnEffectComplete?.Invoke();
    }
}

