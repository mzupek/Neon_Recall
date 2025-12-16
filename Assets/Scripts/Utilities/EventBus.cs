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

        // Input Events
        public static event System.Action OnInputEnabled;
        public static event System.Action OnInputDisabled;

        // Rhythm Events
        public static event System.Action<float> OnTimingScored;
        public static event System.Action OnBeatDetected;

        // Scoring Events
        public static event System.Action<int> OnScoreUpdated;
        public static event System.Action<int> OnComboIncreased;
        public static event System.Action OnHighScoreBeaten;

        // Power-Up Events
        public static event System.Action<PowerUps.PowerUpBase> OnPowerUpActivated;
        public static event System.Action<PowerUps.PowerUpBase> OnPowerUpExpired;
        public static event System.Action<PowerUps.PowerUpBase> OnPowerUpCollected;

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

        public static void PublishInputEnabled() => OnInputEnabled?.Invoke();
        public static void PublishInputDisabled() => OnInputDisabled?.Invoke();

        public static void PublishTimingScored(float timing) => OnTimingScored?.Invoke(timing);
        public static void PublishBeatDetected() => OnBeatDetected?.Invoke();

        public static void PublishScoreUpdated(int score) => OnScoreUpdated?.Invoke(score);
        public static void PublishComboIncreased(int combo) => OnComboIncreased?.Invoke(combo);
        public static void PublishHighScoreBeaten() => OnHighScoreBeaten?.Invoke();

        public static void PublishPowerUpActivated(PowerUps.PowerUpBase powerUp) => OnPowerUpActivated?.Invoke(powerUp);
        public static void PublishPowerUpExpired(PowerUps.PowerUpBase powerUp) => OnPowerUpExpired?.Invoke(powerUp);
        public static void PublishPowerUpCollected(PowerUps.PowerUpBase powerUp) => OnPowerUpCollected?.Invoke(powerUp);

        public static void PublishStateChanged(Core.GameState state) => OnStateChanged?.Invoke(state);
        public static void PublishGamePaused() => OnGamePaused?.Invoke();
        public static void PublishGameResumed() => OnGameResumed?.Invoke();

        public static void PublishWorldUnlocked(Progression.WorldData world) => OnWorldUnlocked?.Invoke(world);
        public static void PublishLevelCompleted() => OnLevelCompleted?.Invoke();
        public static void PublishProgressSaved() => OnProgressSaved?.Invoke();

        // Run Event Publishers (New)
        public static void PublishRunStatusChanged(Game.Run.RunStatus status) => OnRunStatusChanged?.Invoke(status);
        public static void PublishRunPhaseChanged(Game.Run.RunPhase phase) => OnRunPhaseChanged?.Invoke(phase);
        public static void PublishDepthChanged(int depth) => OnDepthChanged?.Invoke(depth);
        public static void PublishStreakChanged(int streak) => OnStreakChanged?.Invoke(streak);
        public static void PublishRunStarted(Game.Run.RunController run) => OnRunStarted?.Invoke(run);
        public static void PublishRunCompleted(Game.Run.RunController run) => OnRunCompleted?.Invoke(run);
        public static void PublishRunFailed(Game.Run.RunController run) => OnRunFailed?.Invoke(run);
        public static void PublishDifficultyProfileLocked(Game.Config.DifficultyProfile profile) => OnDifficultyProfileLocked?.Invoke(profile);
        public static void PublishLevelConfigCompleted(Game.Config.LevelConfig level) => OnLevelConfigCompleted?.Invoke(level);

        public static void PublishAudioPlayed() => OnAudioPlayed?.Invoke();
        public static void PublishMusicChanged() => OnMusicChanged?.Invoke();

        public static void PublishEffectSpawned(int tileIndex) => OnEffectSpawned?.Invoke(tileIndex);
        public static void PublishEffectComplete() => OnEffectComplete?.Invoke();
    }
}

