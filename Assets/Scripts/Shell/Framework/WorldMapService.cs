using System;
using System.Collections;
using System.Collections.Generic;
using AdventureLens.Core.Flow;
using NeonRecall.Title;
using UnityEngine;

namespace NeonRecall.Shell.Framework
{
    /// <summary>What Adventure_World1 plays when it loads.</summary>
    public enum World1RunMode
    {
        /// <summary>The whole World 1 sequence in one go (pre-map behaviour; kept for harnesses and old tests).</summary>
        FullWorld,

        /// <summary>The world intro only (first entry, or Replay Intro), then back to the map.</summary>
        Intro,

        /// <summary>One map node's steps, then back to the map.</summary>
        Node
    }

    /// <summary>
    /// Routing for the world map: New Game → world intro → map; map node → Adventure_World1 → map;
    /// Continue (Title) → map from the thin save. Replaces the StageMapService stub. Per-world rule: the first
    /// entry to any world plays that world's intro (worlds[].entrySceneId), later entries open the map directly.
    /// </summary>
    public static class WorldMapService
    {
        private static WorldMapProgress _progress;
        private static WorldMapDefinition _cachedDef;

        public static WorldMapProgress Progress => _progress ?? (_progress = new WorldMapProgress());

        /// <summary>Set by the map when a node is entered; cleared when the node ends (back on the map).</summary>
        public static string ActiveNodeId { get; private set; }

        /// <summary>What Adventure_World1 should run on its next load.</summary>
        public static World1RunMode PendingRunMode { get; set; } = World1RunMode.FullWorld;

        /// <summary>True once a run is on the map system (New Game or a loaded save). Results/Quit route to the map.</summary>
        public static bool IsActive { get; private set; }

        public static bool IsAvailable => IsActive && Current != null && Current.Nodes.Count > 0;

        public static string CurrentWorldId => Progress.currentWorldId;

        public static WorldMapDefinition Current
        {
            get
            {
                var db = NeonRecallContent.Database;
                var worldId = Progress.currentWorldId ?? db?.header?.startWorldId;
                if (_cachedDef == null || _cachedDef.WorldId != worldId) _cachedDef = WorldMapDefinition.Build(db, worldId);
                return _cachedDef;
            }
        }

        public static WorldMapNode ActiveNode => Current?.Find(ActiveNodeId);

        // ---------------- entry points ----------------

        /// <summary>Title Start: a fresh session, then the start world's entry (intro first).</summary>
        public static void StartNewGame()
        {
            ResetState();
            IsActive = true;
            var db = NeonRecallContent.Database;
            EnterWorld(db?.header?.startWorldId);
        }

        /// <summary>Entering any world: intro on first entry, else straight to its map.</summary>
        public static void EnterWorld(string worldIdOrKey)
        {
            var db = NeonRecallContent.Database;
            var world = db?.FindWorld(worldIdOrKey) ?? db?.FindWorld(db?.header?.startWorldId);
            Progress.currentWorldId = world?.id;
            _cachedDef = null;
            var def = Current;
            Debug.Log($"[WorldMap] Enter world {def.WorldName} ({def.WorldId}) source={def.Source} nodes: {string.Join(" | ", def.Nodes)}");
            if (Progress.ShouldPlayIntroOnEntry(def))
            {
                PlayIntro(replay: false);
                return;
            }

            OpenMap();
        }

        /// <summary>The world's intro on Adventure_World1 (tap-advance), then the map.</summary>
        public static void PlayIntro(bool replay)
        {
            ActiveNodeId = null;
            PendingRunMode = World1RunMode.Intro;
            World1Director.PendingWorldId = Progress.currentWorldId;
            Debug.Log($"[WorldMap] {(replay ? "Replay intro" : "First entry: intro")} → {ShellScenes.World1}");
            Route(r => r.GoWorld(fade: true));
        }

        /// <summary>Adventure_World1 finished the intro: remember it and open the map.</summary>
        public static void OnIntroFinished()
        {
            Progress.MarkIntroSeen(Progress.currentWorldId);
            SaveNow();
            OpenMap();
        }

        public static void OpenMap()
        {
            IsActive = true;
            ActiveNodeId = null;
            PendingRunMode = World1RunMode.FullWorld;
            if (Time.timeScale <= 0f) Time.timeScale = 1f;
            GameStateService.Instance.Resume();
            Route(r => r.GoMap(fade: true));
        }

        /// <summary>A tap on an open (or cleared) node.</summary>
        public static bool EnterNode(string nodeId)
        {
            var def = Current;
            var node = def?.Find(nodeId);
            var session = AdventureSessionService.Current;
            if (node == null || def.StateOf(node, Progress, session) == WorldMapNodeState.Locked)
            {
                Debug.Log($"[WorldMap] Node {nodeId} is locked or missing; ignored");
                return false;
            }

            ActiveNodeId = node.Id;
            Progress.LastNodeId = node.Id;
            PendingRunMode = World1RunMode.Node;
            World1Director.PendingWorldId = Progress.currentWorldId;
            Debug.Log($"[WorldMap] Enter node {node} → {ShellScenes.World1}");
            Route(r => r.GoWorld(fade: true));
            return true;
        }

        /// <summary>Adventure_World1 finished a node without a battle step (Mentor, Hover Runs): clear it, save, map.</summary>
        public static void OnNodeFinished()
        {
            ClearActiveNode();
            OpenMap();
        }

        /// <summary>A battle won inside the active node (the Gate): clear the node and save. Results then routes to the map.</summary>
        public static void OnBattleWon()
        {
            if (ActiveNode == null) return;
            ClearActiveNode(keepActive: true);
        }

        /// <summary>Continue at 0 hearts or after a missed lock-in: restart inside the same node.</summary>
        public static bool RestartActiveNode()
        {
            if (!IsActive || ActiveNode == null) return false;
            PendingRunMode = World1RunMode.Node;
            World1Director.PendingWorldId = Progress.currentWorldId;
            Debug.Log($"[WorldMap] Continue → restart node {ActiveNodeId}");
            Route(r => r.GoWorld(fade: true));
            return true;
        }

        /// <summary>Continue screen Quit (or pause Quit inside a node): drop the node attempt and open the map.</summary>
        public static void QuitToMap()
        {
            var node = ActiveNode;
            var session = AdventureSessionService.Current;
            if (node != null && session != null)
            {
                // An unfinished hover chain restarts from run 1 next time (same rule as a Continue).
                foreach (var step in node.Steps)
                {
                    if (step.Kind != World1StepKind.HoverChain || session.IsCleared(step.EncounterId)) continue;
                    var hover = session.Content?.FindEncounter(step.EncounterId);
                    if (hover != null) session.Comm.ResetHoverAttempt(hover.lockInSetIds);
                }
            }

            Debug.Log($"[WorldMap] Quit node {ActiveNodeId ?? "-"} → map");
            SaveNow();
            OpenMap();
        }

        /// <summary>Title Continue: load the thin save into a new session and open its world's map.</summary>
        public static bool ContinueFromSave()
        {
            var data = WorldMapSave.TryRead();
            if (data == null) return false;
            ResetState();
            var session = AdventureSessionService.StartNew();
            data.ApplyTo(session);
            _progress = data.progress ?? new WorldMapProgress();
            IsActive = true;
            Debug.Log($"[WorldMap] Continue from save ({data.savedAtUtc}): world={_progress.currentWorldId} cleared=[{string.Join(",", _progress.clearedNodes)}]");
            // A save is only written after the intro (or later), so the map opens directly.
            OpenMap();
            return true;
        }

        public static void SaveNow()
        {
            if (!IsActive) return;
            WorldMapSave.Write(AdventureSessionService.Current, Progress);
        }

        public static void ResetState()
        {
            _progress = new WorldMapProgress();
            _cachedDef = null;
            ActiveNodeId = null;
            PendingRunMode = World1RunMode.FullWorld;
            IsActive = false;
        }

        /// <summary>The map scene was opened directly (editor Play on Adventure_WorldMap): use the current session and start world.</summary>
        public static void EnsureActive()
        {
            if (IsActive) return;
            IsActive = true;
            if (Progress.currentWorldId == null) Progress.currentWorldId = NeonRecallContent.Database?.header?.startWorldId;
            _cachedDef = null;
        }

        /// <summary>Tests: start on the map system without routing.</summary>
        public static void BeginForTests(WorldMapProgress progress = null)
        {
            ResetState();
            _progress = progress ?? new WorldMapProgress();
            IsActive = true;
        }

        /// <summary>
        /// The router drops a fade route while another fade is running (e.g. a tap on Results NEXT during the fade
        /// into Results), so map routes wait for it to go idle.
        /// </summary>
        private static void Route(Action<GameStateService> go)
        {
            var router = GameStateService.Instance;
            if (!router.IsLoading || !Application.isPlaying)
            {
                go(router);
                return;
            }

            router.StartCoroutine(RouteWhenIdle(router, go));
        }

        private static IEnumerator RouteWhenIdle(GameStateService router, Action<GameStateService> go)
        {
            while (router != null && router.IsLoading) yield return null;
            if (router != null) go(router);
        }

        private static void ClearActiveNode(bool keepActive = false)
        {
            var def = Current;
            var node = def?.Find(ActiveNodeId);
            if (node != null)
            {
                def.MarkCleared(node, Progress, AdventureSessionService.Current);
                Progress.LastNodeId = node.Id;
                Debug.Log($"[WorldMap] Node cleared: {node.Id} ({node.Label})");
            }

            SaveNow();
            if (!keepActive) ActiveNodeId = null;
        }
    }
}
