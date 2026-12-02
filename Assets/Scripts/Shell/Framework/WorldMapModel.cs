using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;
using AdventureLens.Core.Flow;

namespace NeonRecall.Shell.Framework
{
    public enum WorldMapNodeState
    {
        /// <summary>Drawn, not tappable.</summary>
        Locked,

        /// <summary>Tappable: entering plays the node's steps.</summary>
        Open,

        /// <summary>Done; still tappable to replay.</summary>
        Cleared
    }

    /// <summary>One map node: a Forge map node (or its fallback) and the World 1 steps it plays.</summary>
    public sealed class WorldMapNode
    {
        public string Id;
        public string StageId;
        public string Label;

        /// <summary>0..1 across the backdrop.</summary>
        public float X;

        /// <summary>0..1 down the backdrop (image space: 0 is the top).</summary>
        public float Y;

        public bool Hidden;

        /// <summary>Play order index (0 = first node a new game opens).</summary>
        public int Order;

        public readonly List<World1Step> Steps = new List<World1Step>();

        /// <summary>Node ids that must be cleared first.</summary>
        public readonly List<string> UnlockAfter = new List<string>();

        /// <summary>The stage's Forge unlockCondition JSON (flag clauses), or empty.</summary>
        public string ConditionJson;

        /// <summary>Flags (keys) set when the node clears and Forge has no effect for it yet (Mentor grants has_hoverboard).</summary>
        public readonly List<string> GrantFlagsOnClear = new List<string>();

        public bool HasMentor => Steps.Any(s => s.IsMentor);
        public World1Step BattleStep => Steps.LastOrDefault(s => s.Kind == World1StepKind.Battle);
        public IEnumerable<string> EncounterIds => Steps.Where(s => s.Kind == World1StepKind.HoverChain || s.Kind == World1StepKind.Battle).Select(s => s.EncounterId).Where(e => !string.IsNullOrEmpty(e)).Distinct();

        public override string ToString() => $"{Id} \"{Label}\" [{string.Join(", ", Steps)}]";
    }

    public sealed class WorldMapPath
    {
        public string From;
        public string To;
        public readonly List<float> Waypoints = new List<float>();
    }

    /// <summary>
    /// A world's map, read from the baked Forge content (worlds[].map: nodes, pos, paths, backdrop, startNodeId,
    /// and each node's stage: unlockAfter, unlockCondition, clearedBy). The world's entry scene is its intro and is
    /// never a node: it plays once, on first entry, before the map opens.
    ///
    /// Fallback while Forge still has the pre-map World 1 layout (the map starts on the stage whose entry scene
    /// is the world intro): nodes keep Forge's stages, steps and pos slots, but play order and unlocks follow the
    /// approved World 1 rule (Meet Your Mentor, then Hover Runs, then The Gate, each after the previous one), and
    /// node positions come from <see cref="World1MapPlaceholderLayout"/> (or Forge's pos slots in path order).
    /// Once Forge is re-authored (start node on its own stage), Forge's own order and unlocks are used as-is.
    /// </summary>
    public sealed class WorldMapDefinition
    {
        public const string HoverRunsLabel = "Hover Runs";
        public const string HasHoverboardFlagKey = "has_hoverboard";

        public string WorldId;
        public string WorldName;
        public string IntroSceneId;
        public string BackgroundAssetId;
        public string StartNodeId;

        /// <summary>"forge" when Forge's own graph is used, "fallback:world1-order" while Forge is pre-map.</summary>
        public string Source;

        public readonly List<WorldMapNode> Nodes = new List<WorldMapNode>();
        public readonly List<WorldMapPath> Paths = new List<WorldMapPath>();

        public bool HasIntro => !string.IsNullOrEmpty(IntroSceneId);
        public bool UsesFallback => Source != "forge";

        public WorldMapNode Find(string nodeId) => nodeId == null ? null : Nodes.FirstOrDefault(n => n.Id == nodeId);

        /// <summary>The world intro as its own one-step sequence (tap-advance cutscene).</summary>
        public List<World1Step> IntroSteps()
        {
            var steps = new List<World1Step>();
            if (HasIntro) steps.Add(new World1Step { Kind = World1StepKind.Cutscene, SceneId = IntroSceneId, Label = "intro" });
            return steps;
        }

        public static WorldMapDefinition Build(ContentDatabase db, string worldIdOrKey)
        {
            var def = new WorldMapDefinition();
            var world = db?.FindWorld(worldIdOrKey) ?? db?.FindWorld(db?.header?.startWorldId);
            if (world == null) return def;
            def.WorldId = world.id;
            def.WorldName = world.name;
            def.IntroSceneId = world.entrySceneId;
            def.BackgroundAssetId = world.mapBackgroundAssetId;

            // Full play order (intro, mentor, hover chain, gate approach, gate), then group by stage.
            var sequence = World1Sequence.Build(db, world.id);
            var nodeSteps = sequence.Where(s => !(s.Kind == World1StepKind.Cutscene && !string.IsNullOrEmpty(def.IntroSceneId) && s.SceneId == def.IntroSceneId)).ToList();

            var mapNodes = world.mapNodes ?? new List<MapNodeRecord>();
            var startNode = mapNodes.FirstOrDefault(n => n.id == world.mapStartNodeId);
            var startStage = startNode != null ? db.FindStage(startNode.stageId) : null;
            bool preMap = mapNodes.Count == 0
                          || (startStage != null && !string.IsNullOrEmpty(def.IntroSceneId) && startStage.entrySceneId == def.IntroSceneId);
            def.Source = mapNodes.Count == 0 ? "fallback:no-forge-map" : preMap ? "fallback:world1-order" : "forge";

            // Forge nodes (or one synthetic node per stage that has steps when there is no Forge map).
            var byStage = new Dictionary<string, WorldMapNode>();
            if (mapNodes.Count > 0)
            {
                foreach (var mn in mapNodes)
                {
                    if (mn == null || string.IsNullOrEmpty(mn.id)) continue;
                    var stage = db.FindStage(mn.stageId);
                    var node = new WorldMapNode
                    {
                        Id = mn.id,
                        StageId = mn.stageId,
                        Hidden = mn.hidden,
                        X = mn.hasPos ? mn.posX : 0.5f,
                        Y = mn.hasPos ? mn.posY : 0.5f,
                        ConditionJson = stage?.unlockConditionJson
                    };
                    node.Steps.AddRange(nodeSteps.Where(s => s.StageId == mn.stageId));
                    if (node.Steps.Count == 0) continue; // e.g. a node whose only content is the world intro
                    node.Label = !string.IsNullOrEmpty(mn.label) ? mn.label : DefaultLabel(db, def, stage, node);
                    def.Nodes.Add(node);
                    if (mn.stageId != null && !byStage.ContainsKey(mn.stageId)) byStage[mn.stageId] = node;
                }
            }
            else
            {
                foreach (var group in nodeSteps.Where(s => s.StageId != null).GroupBy(s => s.StageId))
                {
                    var stage = db.FindStage(group.Key);
                    var node = new WorldMapNode { Id = "n-" + (stage?.key ?? group.Key), StageId = group.Key, ConditionJson = stage?.unlockConditionJson };
                    node.Steps.AddRange(group);
                    node.Label = DefaultLabel(db, def, stage, node);
                    def.Nodes.Add(node);
                    byStage[group.Key] = node;
                }
            }

            // Play order: first step index in the World 1 sequence.
            foreach (var n in def.Nodes) n.Order = nodeSteps.IndexOf(n.Steps[0]);
            def.Nodes.Sort((a, b) => a.Order.CompareTo(b.Order));
            for (int i = 0; i < def.Nodes.Count; i++) def.Nodes[i].Order = i;

            foreach (var n in def.Nodes)
            {
                if (n.HasMentor && db.FindFlag(HasHoverboardFlagKey) != null && !ForgeSetsFlag(db, HasHoverboardFlagKey))
                {
                    n.GrantFlagsOnClear.Add(HasHoverboardFlagKey);
                }
            }

            if (def.UsesFallback)
            {
                // Approved World 1 order; each node after the previous one. Forge pos slots are reused in path
                // order from the old start node so the authored layout still reads left to right.
                var slots = PosSlotsInPathOrder(world);
                bool placeholder = def.Nodes.Count == World1MapPlaceholderLayout.Count;
                for (int i = 0; i < def.Nodes.Count; i++)
                {
                    var n = def.Nodes[i];
                    if (i > 0) n.UnlockAfter.Add(def.Nodes[i - 1].Id);
                    if (placeholder)
                    {
                        n.X = World1MapPlaceholderLayout.NodeX[i];
                        n.Y = World1MapPlaceholderLayout.NodeY[i];
                    }
                    else if (i < slots.Count)
                    {
                        n.X = slots[i].Key;
                        n.Y = slots[i].Value;
                    }
                    else if (mapNodes.Count == 0)
                    {
                        n.X = def.Nodes.Count <= 1 ? 0.5f : 0.15f + 0.7f * i / (def.Nodes.Count - 1);
                        n.Y = i % 2 == 0 ? 0.62f : 0.42f;
                    }

                    if (i > 0)
                    {
                        var path = new WorldMapPath { From = def.Nodes[i - 1].Id, To = n.Id };
                        if (placeholder) path.Waypoints.AddRange(World1MapPlaceholderLayout.Waypoints[i - 1]);
                        def.Paths.Add(path);
                    }
                }

                def.StartNodeId = def.Nodes.Count > 0 ? def.Nodes[0].Id : null;
            }
            else
            {
                foreach (var n in def.Nodes)
                {
                    var stage = db.FindStage(n.StageId);
                    foreach (var prereqStage in stage?.unlockAfter ?? new List<string>())
                    {
                        // A prerequisite stage with no node (e.g. the intro stage) counts as done once the map is open.
                        if (byStage.TryGetValue(prereqStage, out var p) && p != n) n.UnlockAfter.Add(p.Id);
                    }
                }

                foreach (var p in world.mapPaths ?? new List<MapPathRecord>())
                {
                    if (def.Find(p.from) == null || def.Find(p.to) == null) continue;
                    var path = new WorldMapPath { From = p.from, To = p.to };
                    path.Waypoints.AddRange(p.waypoints ?? new List<float>());
                    def.Paths.Add(path);
                }

                def.StartNodeId = def.Find(world.mapStartNodeId) != null ? world.mapStartNodeId : def.Nodes.FirstOrDefault()?.Id;
            }

            return def;
        }

        private static string DefaultLabel(ContentDatabase db, WorldMapDefinition def, StageRecord stage, WorldMapNode node)
        {
            // Pre-map Forge: the hover chain still sits on the "Intro" stage, whose entry scene is the world intro.
            bool introStage = stage != null && !string.IsNullOrEmpty(def.IntroSceneId) && stage.entrySceneId == def.IntroSceneId;
            if (introStage && node.Steps.All(s => s.Kind == World1StepKind.HoverChain)) return HoverRunsLabel;
            if (!string.IsNullOrEmpty(stage?.name)) return stage.name;
            return node.Id;
        }

        private static List<KeyValuePair<float, float>> PosSlotsInPathOrder(WorldRecord world)
        {
            var slots = new List<KeyValuePair<float, float>>();
            var nodes = world.mapNodes ?? new List<MapNodeRecord>();
            var paths = world.mapPaths ?? new List<MapPathRecord>();
            var seen = new HashSet<string>();
            var cur = nodes.FirstOrDefault(n => n.id == world.mapStartNodeId) ?? nodes.FirstOrDefault();
            while (cur != null && seen.Add(cur.id))
            {
                if (cur.hasPos) slots.Add(new KeyValuePair<float, float>(cur.posX, cur.posY));
                var next = paths.FirstOrDefault(p => p.from == cur.id && !seen.Contains(p.to));
                cur = next != null ? nodes.FirstOrDefault(n => n.id == next.to) : null;
            }

            foreach (var n in nodes)
            {
                if (!seen.Contains(n.id) && n.hasPos) slots.Add(new KeyValuePair<float, float>(n.posX, n.posY));
            }

            return slots;
        }

        /// <summary>True when some baked trigger or encounter effect already sets the flag (then the code fallback stays off).</summary>
        private static bool ForgeSetsFlag(ContentDatabase db, string flagKey)
        {
            var flag = db.FindFlag(flagKey);
            if (flag == null) return false;
            bool Sets(IEnumerable<EffectRecord> effects) => effects != null && effects.Any(e => e != null && e.kind == EffectKind.SetFlag && (e.targetId == flag.id || e.targetId == flag.key));
            if (db.encounters.Any(e => e != null && (Sets(e.onWin) || Sets(e.onLose)))) return true;
            return db.triggers.Any(t => t != null && Sets(t.effects));
        }

        // ---------------- state ----------------

        public bool IsCleared(WorldMapNode node, WorldMapProgress progress, AdventureSession session)
        {
            if (node == null) return false;
            if (progress != null && progress.IsNodeCleared(node.Id)) return true;
            var encounters = node.EncounterIds.ToList();
            return encounters.Count > 0 && session != null && encounters.All(session.IsCleared);
        }

        public bool IsUnlocked(WorldMapNode node, WorldMapProgress progress, AdventureSession session)
        {
            if (node == null) return false;
            foreach (var id in node.UnlockAfter)
            {
                if (!IsCleared(Find(id), progress, session)) return false;
            }

            return WorldMapCondition.Evaluate(node.ConditionJson, session?.Flags);
        }

        public WorldMapNodeState StateOf(WorldMapNode node, WorldMapProgress progress, AdventureSession session)
        {
            if (IsCleared(node, progress, session)) return WorldMapNodeState.Cleared;
            return IsUnlocked(node, progress, session) ? WorldMapNodeState.Open : WorldMapNodeState.Locked;
        }

        /// <summary>Hidden nodes are drawn once they unlock.</summary>
        public bool IsVisible(WorldMapNode node, WorldMapProgress progress, AdventureSession session) =>
            node != null && (!node.Hidden || StateOf(node, progress, session) != WorldMapNodeState.Locked);

        /// <summary>Where the hero stands: the last node entered if it is still on the map, else the furthest cleared node, else the start.</summary>
        public WorldMapNode HeroNode(WorldMapProgress progress, AdventureSession session)
        {
            var last = Find(progress?.LastNodeId);
            if (last != null) return last;
            WorldMapNode best = Find(StartNodeId) ?? Nodes.FirstOrDefault();
            foreach (var n in Nodes)
            {
                if (IsCleared(n, progress, session)) best = n;
            }

            return best;
        }

        /// <summary>The first node that is open and not cleared (the suggested next tap), or null.</summary>
        public WorldMapNode NextOpenNode(WorldMapProgress progress, AdventureSession session) =>
            Nodes.FirstOrDefault(n => StateOf(n, progress, session) == WorldMapNodeState.Open);

        /// <summary>Marks the node cleared and applies its fallback grants (has_hoverboard after the Mentor).</summary>
        public void MarkCleared(WorldMapNode node, WorldMapProgress progress, AdventureSession session)
        {
            if (node == null || progress == null) return;
            progress.MarkNodeCleared(node.Id);
            if (session == null) return;
            // Hover chains mark themselves cleared in World1Flow; a battle is won in another scene, so mark it here.
            if (node.BattleStep != null) session.MarkCleared(node.BattleStep.EncounterId);

            foreach (var key in node.GrantFlagsOnClear)
            {
                if (session.Flags.IsDeclared(key) && session.Flags.Declaration(key).type == FlagType.Bool)
                {
                    session.Flags.Set(key, new FlagValue { type = FlagType.Bool, boolValue = true });
                }
            }
        }
    }

    /// <summary>
    /// Code-side World 1 placeholder layout (Asset Manager map preview, wm_node_layout.json, top-left origin) used
    /// while Forge still has the pre-map stages. Play order: Meet Your Mentor, Hover Runs, The Gate. Replaced by
    /// Forge pos/paths as soon as the stages are re-authored. Positions only; no art is imported.
    /// </summary>
    public static class World1MapPlaceholderLayout
    {
        public static readonly float[] NodeX = { 0.1198f, 0.2500f, 0.3599f };
        public static readonly float[] NodeY = { 0.8898f, 0.9148f, 0.8296f };

        /// <summary>Bend points between node i and i+1 (flattened x,y), following the preview's path polyline.</summary>
        public static readonly float[][] Waypoints =
        {
            new[] { 0.1468f, 0.8909f, 0.1736f, 0.8987f, 0.1999f, 0.9085f, 0.2254f, 0.9155f },
            new[] { 0.2751f, 0.9045f, 0.3008f, 0.8877f, 0.3249f, 0.8675f, 0.3454f, 0.8471f }
        };

        public static int Count => NodeX.Length;
    }

    /// <summary>
    /// Evaluates the Forge unlockCondition subset the export uses today: flag clauses
    /// {"flag":{"flagId":..,"op":"eq|neq|gte|lte|gt|lt","value":..}}, combined with AND (also inside "all"),
    /// and "any" when it is the top-level key. An unreadable condition is treated as met and logged by the caller.
    /// </summary>
    public static class WorldMapCondition
    {
        private static readonly Regex FlagClause = new Regex("\"flag\"\\s*:\\s*\\{(?<body>[^{}]*)\\}", RegexOptions.Compiled);
        private static readonly Regex Field = new Regex("\"(?<k>flagId|op|value)\"\\s*:\\s*(?<v>\"[^\"]*\"|true|false|-?\\d+(\\.\\d+)?)", RegexOptions.Compiled);

        public static bool Evaluate(string json, FlagStore flags)
        {
            if (string.IsNullOrWhiteSpace(json)) return true;
            var clauses = FlagClause.Matches(json);
            if (clauses.Count == 0) return true;
            bool any = Regex.IsMatch(json, "^\\s*\\{\\s*\"any\"");
            bool result = !any;
            foreach (Match c in clauses)
            {
                var ok = EvaluateClause(c.Groups["body"].Value, flags);
                if (any && ok) return true;
                if (!any && !ok) return false;
            }

            return result;
        }

        private static bool EvaluateClause(string body, FlagStore flags)
        {
            string flagId = null, op = "eq", raw = "true";
            foreach (Match f in Field.Matches(body))
            {
                var v = f.Groups["v"].Value.Trim('"');
                switch (f.Groups["k"].Value)
                {
                    case "flagId": flagId = v; break;
                    case "op": op = v; break;
                    case "value": raw = v; break;
                }
            }

            if (flagId == null || flags == null) return false;
            int have, want;
            var decl = flags.Declaration(flagId);
            if (decl != null && decl.type == FlagType.Int) have = flags.GetInt(flagId);
            else have = flags.GetBool(flagId) ? 1 : 0;
            if (raw == "true") want = 1;
            else if (raw == "false") want = 0;
            else want = (int)Math.Round(double.Parse(raw, CultureInfo.InvariantCulture));

            switch (op)
            {
                case "neq": case "ne": return have != want;
                case "gte": case "ge": return have >= want;
                case "lte": case "le": return have <= want;
                case "gt": return have > want;
                case "lt": return have < want;
                default: return have == want;
            }
        }
    }
}
