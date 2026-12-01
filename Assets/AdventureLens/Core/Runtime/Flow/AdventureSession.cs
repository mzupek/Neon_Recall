using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;

namespace AdventureLens.Core.Flow
{
    public enum GamePlayMode
    {
        Adventure,
        Classic
    }

    /// <summary>What happens at 0 life (Forge continuePolicy by play mode).</summary>
    public enum ContinuePolicy
    {
        /// <summary>Adventure: unlimited continues back to the world start (continueReset worldStart).</summary>
        ContinueToWorldStart,

        /// <summary>Classic: game over.</summary>
        GameOver
    }

    /// <summary>
    /// One Adventure play session: earned flags and cleared encounters, which survive a continue.
    /// In-world encounter progress (opened locks, phases, encounter state) lives in the encounter
    /// itself and is thrown away by the continue's reload. No paid continues, no timers.
    /// </summary>
    public sealed class AdventureSession
    {
        private readonly HashSet<string> _cleared = new HashSet<string>(StringComparer.Ordinal);

        public ContentDatabase Content { get; }
        public FlagStore Flags { get; }
        public GamePlayMode Mode { get; }

        /// <summary>Noise profile stages for this session (SW3); carried stages survive a continue.</summary>
        public AdventureLens.Core.Noise.NoiseTracker Noise { get; } = new AdventureLens.Core.Noise.NoiseTracker();

        /// <summary>How many continues this session (shown nowhere; for logs and tests).</summary>
        public int Continues { get; private set; }

        /// <summary>True from a continue until the next encounter brief: encounters replay idempotently.</summary>
        public bool IsWorldStartReplay { get; private set; }

        public AdventureSession(ContentDatabase content, GamePlayMode mode = GamePlayMode.Adventure)
        {
            Content = content;
            Mode = mode;
            Flags = new FlagStore(content);
        }

        public static ContinuePolicy PolicyFor(GamePlayMode mode) =>
            mode == GamePlayMode.Classic ? ContinuePolicy.GameOver : ContinuePolicy.ContinueToWorldStart;

        public ContinuePolicy Policy => PolicyFor(Mode);

        public bool IsCleared(string encounterId) => encounterId != null && _cleared.Contains(encounterId);

        public IEnumerable<string> ClearedEncounters => _cleared;

        public void MarkCleared(string encounterId)
        {
            if (!string.IsNullOrEmpty(encounterId)) _cleared.Add(encounterId);
        }

        /// <summary>
        /// Idempotent replay after a world-start continue: an encounter already won is not refought.
        /// Outside a replay every encounter plays (Retry on Results, a hotspot, and so on).
        /// </summary>
        public bool ShouldSkipOnReplay(string encounterId) => IsWorldStartReplay && IsCleared(encounterId);

        /// <summary>
        /// Continue (Ocarina style): keep shards, pads, powers, heart containers, reveal tokens and earned
        /// flags (all of which live in <see cref="Flags"/> and the cleared set); hearts and Echo refill at the
        /// next encounter start. Returns where the world starts.
        /// </summary>
        public WorldStartTarget ContinueToWorldStart(string worldId)
        {
            if (Policy != ContinuePolicy.ContinueToWorldStart)
            {
                throw new InvalidOperationException("Classic has no continue; it ends in game over");
            }

            Continues++;
            IsWorldStartReplay = true;
            return WorldStart.Resolve(Content, worldId);
        }

        /// <summary>Called by the runner once an encounter has been briefed.</summary>
        public void EndReplayWindow() => IsWorldStartReplay = false;
    }

    /// <summary>Where a world starts.</summary>
    public sealed class WorldStartTarget
    {
        public string WorldId;

        /// <summary>Forge scene id to play, or null when the title should use its own world-start route.</summary>
        public string SceneId;

        public bool HasScene => !string.IsNullOrEmpty(SceneId);
    }

    /// <summary>
    /// World start until the world map exists (Step 8): worlds[].entrySceneId (export 3.1, read by SW1).
    /// With a map the chain becomes map.startNodeId, nodes[].stageId, stages[].entrySceneId.
    /// When none is exported the title falls back to its own entry route.
    /// </summary>
    public static class WorldStart
    {
        public static WorldStartTarget Resolve(ContentDatabase db, string worldId)
        {
            var world = db?.FindWorld(worldId) ?? db?.FindWorld(db?.header?.startWorldId);
            return new WorldStartTarget
            {
                WorldId = world?.id ?? worldId,
                SceneId = string.IsNullOrEmpty(world?.entrySceneId) ? null : world.entrySceneId
            };
        }

        /// <summary>The world an encounter belongs to (encounter.stageId, then stage.worldId).</summary>
        public static string WorldOfEncounter(ContentDatabase db, EncounterRecord encounter)
        {
            var stage = encounter != null ? db?.FindStage(encounter.stageId) : null;
            return stage?.worldId ?? db?.header?.startWorldId;
        }
    }
}
