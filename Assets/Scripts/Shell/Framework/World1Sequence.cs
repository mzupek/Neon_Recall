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

        public override string ToString() => Kind + ":" + (EncounterId ?? SceneId) + (Label != null ? " (" + Label + ")" : "");
    }

    /// <summary>
    /// World 1's play order, read from the baked Forge content (no hard-coded ids): the world's stages in
    /// stage order; each stage's entry scene plays as a cutscene unless that scene belongs to the stage's own
    /// encounter; then each encounter in stages[].clearedBy. hover_test encounters with lock-in sets become a
    /// hover chain; everything else is a battle routed to Adventure_Puzzle.
    /// </summary>
    public static class World1Sequence
    {
        public const string HoverModuleId = "hover_test";

        public static List<World1Step> Build(ContentDatabase db, string worldIdOrKey)
        {
            var steps = new List<World1Step>();
            var world = db?.FindWorld(worldIdOrKey) ?? db?.FindWorld(db?.header?.startWorldId);
            if (world == null) return steps;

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
                    AddCutscene(steps, playedScenes, stage, world.entrySceneId);
                }

                if (!string.IsNullOrEmpty(scene) && encounters.All(e => e.sceneId != scene))
                {
                    AddCutscene(steps, playedScenes, stage, scene);
                }

                foreach (var e in encounters)
                {
                    var hover = e.moduleId == HoverModuleId && e.lockInSetIds != null && e.lockInSetIds.Count > 0;
                    steps.Add(new World1Step
                    {
                        Kind = hover ? World1StepKind.HoverChain : World1StepKind.Battle,
                        StageId = stage.id,
                        SceneId = e.sceneId,
                        EncounterId = e.id,
                        Label = e.key
                    });
                }
            }

            return steps;
        }

        private static void AddCutscene(List<World1Step> steps, HashSet<string> played, StageRecord stage, string sceneId)
        {
            if (!played.Add(sceneId)) return;
            steps.Add(new World1Step { Kind = World1StepKind.Cutscene, StageId = stage.id, SceneId = sceneId, Label = stage.key });
        }
    }
}
