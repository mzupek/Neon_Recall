using System.Collections.Generic;
using System.Linq;
using AdventureLens.Core.Content;

namespace NeonRecall.Shell.Framework
{
    public enum World1StepKind
    {
        /// <summary>A Forge scene's storyboard, tap to advance (intro, mentor placeholder).</summary>
        Cutscene,

        /// <summary>A hover_test encounter: hover run, then its comm lock-in, once per lock-in set.</summary>
        HoverChain,

        /// <summary>Short beat before the Gate: optional tutorial exploration shard, then onward.</summary>
        GateApproach,

        /// <summary>A battle encounter (the two-phase Gate) in the Adventure_Puzzle scene.</summary>
        Battle
    }

    public sealed class World1Step
    {
        public World1StepKind Kind;
        public string StageId;
        public string SceneId;
        public string EncounterId;
        public string Label;

        public bool IsMentor => Kind == World1StepKind.Cutscene && Label == World1Sequence.MentorStageKey;

        public override string ToString() => Kind + ":" + (EncounterId ?? SceneId) + (Label != null ? " (" + Label + ")" : "");
    }

    /// <summary>
    /// World 1's play order. Roles are read from the baked Forge content (no authored Forge writes): the
    /// world's entry scene, the mentor stage (key meet_your_mentor), the hover_test chain, a Gate approach
    /// beat, then the Gate battle. This order is the Dec 1 World 1 rule; it does not follow stages[].order
    /// when that list still places the mentor after the hover chain.
    /// </summary>
    public static class World1Sequence
    {
        public const string HoverModuleId = "hover_test";
        public const string MentorStageKey = "meet_your_mentor";
        public const string GateApproachLabel = "gate_approach";

        public static List<World1Step> Build(ContentDatabase db, string worldIdOrKey)
        {
            var raw = new List<World1Step>();
            var world = db?.FindWorld(worldIdOrKey) ?? db?.FindWorld(db?.header?.startWorldId);
            if (world == null) return raw;

            var playedScenes = new HashSet<string>();
            var stages = db.stages.Where(s => s != null && s.worldId == world.id).OrderBy(s => s.order).ToList();
            for (int si = 0; si < stages.Count; si++)
            {
                var stage = stages[si];
                var encounters = (stage.clearedBy ?? new List<string>())
                    .Select(id => db.FindEncounter(id)).Where(e => e != null).ToList();
                var scene = !string.IsNullOrEmpty(stage.entrySceneId) ? stage.entrySceneId : (si == 0 ? world.entrySceneId : null);
                if (si == 0 && !string.IsNullOrEmpty(world.entrySceneId) && world.entrySceneId != scene)
                {
                    AddCutscene(raw, playedScenes, stage, world.entrySceneId, stage.key);
                }

                if (!string.IsNullOrEmpty(scene) && encounters.All(e => e.sceneId != scene))
                {
                    AddCutscene(raw, playedScenes, stage, scene, stage.key);
                }

                foreach (var e in encounters)
                {
                    var hover = e.moduleId == HoverModuleId && e.lockInSetIds != null && e.lockInSetIds.Count > 0;
                    raw.Add(new World1Step
                    {
                        Kind = hover ? World1StepKind.HoverChain : World1StepKind.Battle,
                        StageId = stage.id,
                        SceneId = e.sceneId,
                        EncounterId = e.id,
                        Label = e.key
                    });
                }
            }

            return ApplyPlayOrder(raw, world);
        }

        /// <summary>Intro → Mentor → Hover runs → Gate approach → Gate.</summary>
        public static List<World1Step> ApplyPlayOrder(List<World1Step> raw, WorldRecord world)
        {
            var ordered = new List<World1Step>();
            if (raw == null) return ordered;

            var introScene = world != null ? world.entrySceneId : null;
            World1Step intro = null;
            World1Step mentor = null;
            var otherCut = new List<World1Step>();
            var hovers = new List<World1Step>();
            var battles = new List<World1Step>();
            foreach (var s in raw)
            {
                if (s == null) continue;
                switch (s.Kind)
                {
                    case World1StepKind.Cutscene:
                        if (intro == null && !string.IsNullOrEmpty(introScene) && s.SceneId == introScene) intro = s;
                        else if (mentor == null && s.Label == MentorStageKey) mentor = s;
                        else otherCut.Add(s);
                        break;
                    case World1StepKind.HoverChain:
                        hovers.Add(s);
                        break;
                    case World1StepKind.Battle:
                        battles.Add(s);
                        break;
                    default:
                        ordered.Add(s);
                        break;
                }
            }

            if (mentor == null)
            {
                for (int i = 0; i < otherCut.Count; i++)
                {
                    if (otherCut[i].SceneId != introScene)
                    {
                        mentor = otherCut[i];
                        otherCut.RemoveAt(i);
                        break;
                    }
                }
            }

            if (intro != null) ordered.Add(intro);
            if (mentor != null) ordered.Add(mentor);
            foreach (var c in otherCut) ordered.Add(c);
            foreach (var h in hovers) ordered.Add(h);

            var battle = battles.Count > 0 ? battles[0] : null;
            if (battle != null)
            {
                ordered.Add(new World1Step
                {
                    Kind = World1StepKind.GateApproach,
                    StageId = battle.StageId,
                    EncounterId = battle.EncounterId,
                    Label = GateApproachLabel
                });
                ordered.Add(battle);
                for (int i = 1; i < battles.Count; i++) ordered.Add(battles[i]);
            }

            return ordered;
        }

        private static void AddCutscene(List<World1Step> steps, HashSet<string> played, StageRecord stage, string sceneId, string label)
        {
            if (!played.Add(sceneId)) return;
            steps.Add(new World1Step { Kind = World1StepKind.Cutscene, StageId = stage.id, SceneId = sceneId, Label = label });
        }
    }
}
