using NUnit.Framework;
using UnityEngine;
using NeonRecall.Game.Modes;
using NeonRecall.Shell;

namespace NeonRecall.Tests.EditMode
{
    public class ShellFlowEditModeTests
    {
        [Test]
        public void ResetRunState_ClearsOutcomeAndHp()
        {
            var go = new GameObject("TestFlow");
            var flow = go.AddComponent<GameFlowManager>();

            flow.ResetRunState();
            Assert.AreEqual(100, flow.PlayerHP);
            Assert.AreEqual(0, flow.CurrentEncounterIndex);
            Assert.IsNull(flow.LastBattleWon);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void ShellScenes_BattleIsAdventurePuzzle()
        {
            Assert.AreEqual("Adventure_Puzzle", ShellScenes.Battle);
            Assert.AreEqual("Results", ShellScenes.Results);
            Assert.AreEqual("Title", ShellScenes.Title);
        }

        [Test]
        public void ShellScenes_WalkIsNotBattleRoute()
        {
            Assert.AreNotEqual(ShellScenes.Walk, ShellScenes.Battle);
            Assert.AreEqual("Adventure_Walk", ShellScenes.Walk);
        }
    }
}
