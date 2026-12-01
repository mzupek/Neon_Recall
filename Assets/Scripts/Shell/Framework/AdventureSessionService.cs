using AdventureLens.Core.Flow;
using NeonRecall.Title;
using UnityEngine;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Neon Recall's one Adventure session across scene loads: earned flags and cleared encounters,
    /// kept by a continue and by Quit to map. A New Game starts a fresh one. Saving to disk is Step 6.
    /// The shell battle is always Adventure; Classic never runs through here and keeps its game over.
    /// </summary>
    public static class AdventureSessionService
    {
        private static AdventureSession _current;

        public static AdventureSession Current => _current ?? (_current = new AdventureSession(NeonRecallContent.Database, GamePlayMode.Adventure));

        public static AdventureSession StartNew()
        {
            _current = new AdventureSession(NeonRecallContent.Database, GamePlayMode.Adventure);
            LastLostEncounterKey = null;
            return _current;
        }

        /// <summary>The encounter whose loss opened the continue screen (its world is the one that restarts).</summary>
        public static string LastLostEncounterKey { get; private set; }

        public static void RecordLoss(string encounterKey)
        {
            if (!string.IsNullOrEmpty(encounterKey)) LastLostEncounterKey = encounterKey;
        }

        /// <summary>
        /// Continue to the world start of the encounter that was lost. Everything earned is kept;
        /// hearts and Echo refill when the next encounter starts.
        /// </summary>
        public static WorldStartTarget ContinueToWorldStart(string encounterKey)
        {
            var session = Current;
            var encounter = session.Content != null ? session.Content.FindEncounter(encounterKey) : null;
            var worldId = WorldStart.WorldOfEncounter(session.Content, encounter);
            var target = session.ContinueToWorldStart(worldId);
            Debug.Log($"[AdventureSession] Continue #{session.Continues} to world start world={target.WorldId} " +
                      $"scene={(target.HasScene ? target.SceneId : "(none exported; title entry route)")} source={target.Source} " +
                      $"startNode={target.NodeId ?? "-"} startStage={target.StageId ?? "-"} policy={session.Policy}");
            return target;
        }

        public static void ResetForTests()
        {
            _current = null;
            LastLostEncounterKey = null;
        }
    }
}
