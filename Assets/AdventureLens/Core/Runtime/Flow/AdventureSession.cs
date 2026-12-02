using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;

namespace AdventureLens.Core.Flow
{
    /// <summary>Neon Recall is Adventure-only; Classic was removed (ALSG-4).</summary>
    public enum GamePlayMode
    {
        Adventure
    }

    /// <summary>What happens at 0 life (Forge settings.playerLife.continuePolicy.adventure).</summary>
    public enum ContinuePolicy
    {
        /// <summary>Adventure: unlimited continues back to the world start (continueReset worldStart).</summary>
        ContinueToWorldStart,

        /// <summary>Game over: no continue (only if Forge sets continuePolicy.adventure to gameOver).</summary>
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

        /// <summary>Wrist comm earned state: pads (SW6), powers (SW7), shards (SW8). Kept by a continue.</summary>
        public AdventureLens.Core.Comm.CommState Comm { get; }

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
            Comm = new AdventureLens.Core.Comm.CommState(content, Flags);
            // A successful set lock-in steps "lock" noise profiles (SW3/SW8).
            Comm.SetLocked += _ => Noise.Notify(AdventureLens.Core.Noise.NoiseEvent.Lock);
        }

        /// <summary>Built-in default when Forge omits continuePolicy: Adventure continues.</summary>
        public static ContinuePolicy PolicyFor(GamePlayMode mode) => ContinuePolicy.ContinueToWorldStart;

        /// <summary>
        /// SW5: settings.playerLife.continuePolicy.adventure ("unlimited" or "gameOver"), baked by the importer.
        /// An unknown or empty value falls back to the built-in default.
        /// </summary>
        public static ContinuePolicy PolicyFor(ContentDatabase db, GamePlayMode mode)
        {
            var value = db?.continuePolicyAdventure;
            switch (value)
            {
                case "unlimited": return ContinuePolicy.ContinueToWorldStart;
                case "gameOver": return ContinuePolicy.GameOver;
                default: return PolicyFor(mode);
            }
        }

        public ContinuePolicy Policy => PolicyFor(Content, Mode);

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
                throw new InvalidOperationException("this play mode's continuePolicy is gameOver; it has no continue");
            }

            Continues++;
            IsWorldStartReplay = true;
            ResetIncompleteHoverProgress();
            return WorldStart.Resolve(Content, worldId);
        }

        /// <summary>
        /// If the hover encounter was not cleared, the hover section restarts: pads back to 4 and
        /// hover lock-in sets unlocked. A Gate-loss continue after a passed hover keeps pads at 8.
        /// </summary>
        private void ResetIncompleteHoverProgress()
        {
            if (Content?.encounters == null) return;
            EncounterRecord hover = null;
            foreach (var e in Content.encounters)
            {
                if (e != null && e.moduleId == "hover_test")
                {
                    hover = e;
                    break;
                }
            }

            if (hover == null || IsCleared(hover.id)) return;
            Comm?.ResetHoverAttempt(hover.lockInSetIds);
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

        /// <summary>The map's start stage (map chain), when the world has a map.</summary>
        public string StageId;

        /// <summary>The map's start node, when the world has a map.</summary>
        public string NodeId;

        /// <summary>"worldEntryScene", "mapStartNode", "mapStartStage" or "none" (for logs and tests).</summary>
        public string Source = "none";

        public bool HasScene => !string.IsNullOrEmpty(SceneId);
    }

    /// <summary>
    /// Where a world starts (continueReset worldStart).
    /// Until Unity has a world map (Step 8, <see cref="UseMapChain"/> false): worlds[].entrySceneId first
    /// (the interim rule), then the map chain. With a map: map.startNodeId, the node's derived sceneId or
    /// its stageId, stages[].entrySceneId; worlds[].entrySceneId as the fallback.
    /// When nothing is exported the title falls back to its own entry route.
    /// </summary>
    public static class WorldStart
    {
        /// <summary>Flip on when the world map exists (Step 8).</summary>
        public static bool UseMapChain;

        public static WorldStartTarget Resolve(ContentDatabase db, string worldId)
        {
            var world = db?.FindWorld(worldId) ?? db?.FindWorld(db?.header?.startWorldId);
            var target = new WorldStartTarget { WorldId = world?.id ?? worldId };
            if (world == null) return target;

            ResolveMapStart(db, world, out var nodeId, out var stageId, out var mapScene, out var mapSource);
            target.NodeId = nodeId;
            target.StageId = stageId;
            var worldScene = string.IsNullOrEmpty(world.entrySceneId) ? null : world.entrySceneId;

            if (UseMapChain && mapScene != null)
            {
                target.SceneId = mapScene;
                target.Source = mapSource;
            }
            else if (worldScene != null)
            {
                target.SceneId = worldScene;
                target.Source = "worldEntryScene";
            }
            else if (mapScene != null)
            {
                target.SceneId = mapScene;
                target.Source = mapSource;
            }

            return target;
        }

        /// <summary>map.startNodeId, then that node's sceneId (derived at export) or its stage's entrySceneId.</summary>
        private static void ResolveMapStart(ContentDatabase db, WorldRecord world, out string nodeId, out string stageId, out string sceneId, out string source)
        {
            nodeId = null;
            stageId = null;
            sceneId = null;
            source = "none";
            if (string.IsNullOrEmpty(world.mapStartNodeId) || world.mapNodes == null) return;

            MapNodeRecord node = null;
            foreach (var n in world.mapNodes)
            {
                if (n != null && n.id == world.mapStartNodeId)
                {
                    node = n;
                    break;
                }
            }

            if (node == null) return;
            nodeId = node.id;
            var stage = db.FindStage(node.stageId);
            stageId = stage?.id ?? node.stageId;
            if (!string.IsNullOrEmpty(node.sceneId))
            {
                sceneId = node.sceneId;
                source = "mapStartNode";
            }
            else if (stage != null && !string.IsNullOrEmpty(stage.entrySceneId))
            {
                sceneId = stage.entrySceneId;
                source = "mapStartStage";
            }
        }

        /// <summary>The world an encounter belongs to (encounter.stageId, then stage.worldId).</summary>
        public static string WorldOfEncounter(ContentDatabase db, EncounterRecord encounter)
        {
            var stage = encounter != null ? db?.FindStage(encounter.stageId) : null;
            return stage?.worldId ?? db?.header?.startWorldId;
        }
    }
}
