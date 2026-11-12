using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using NeonRecall.Game.Modes;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;

namespace NeonRecall.Tests.PlayMode
{
    public class GateDroneEncounterPlayModeTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            InputContextService.ResetForTests();
            ProgressionService.ResetForTests();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator YourTurn_WaitsIndefinitely_UntilPress()
        {
            yield return LoadBattle();
            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc, "GateDroneEncounter should be active");

            float timeout = 20f;
            while (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            // Force into YourTurn if watch still playing (skip remaining watch delay).
            if (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
            {
                enc.DebugFinishWatchImmediate();
            }

            Assert.IsTrue(enc.IsWaitingForInput, "Should be on YOUR TURN");
            var phase = enc.Core.Phase;
            int index = enc.Core.InputIndex;

            // Wait several frames — must not auto-advance.
            for (int i = 0; i < 30; i++) yield return null;

            Assert.AreEqual(phase, enc.Core.Phase);
            Assert.AreEqual(index, enc.Core.InputIndex);
            Assert.IsTrue(enc.IsWaitingForInput);
        }

        [UnityTest]
        public IEnumerator WinPath_ReachesResults()
        {
            yield return LoadBattle();
            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc);

            float guard = 90f;
            while (enc != null && !enc.GetComponentInParent<ShellBattleHost>().IsFinished && guard > 0f)
            {
                if (enc.Core == null)
                {
                    yield return null;
                    guard -= Time.unscaledDeltaTime;
                    continue;
                }

                if (enc.Core.Phase == MemoryPhase.Watch)
                {
                    enc.DebugFinishWatchImmediate();
                }
                else if (enc.IsWaitingForInput)
                {
                    enc.DebugPressExpected();
                }
                else if (enc.Core.Phase == MemoryPhase.ResolvingUnlock ||
                         enc.Core.Phase == MemoryPhase.ResolvingMiss)
                {
                    // let coroutine advance
                }

                guard -= Time.unscaledDeltaTime;
                yield return null;
            }

            yield return WaitForScene(ShellScenes.Results);
            Assert.AreEqual(ShellScenes.Results, SceneManager.GetActiveScene().name);
            Assert.AreEqual(true, GameFlowManager.Instance.LastBattleWon);
        }

        [UnityTest]
        public IEnumerator LossPath_ReachesResults()
        {
            yield return LoadBattle();
            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc);

            float guard = 60f;
            while (enc != null && GateDroneEncounter.Active != null &&
                   !Object.FindFirstObjectByType<ShellBattleHost>().IsFinished && guard > 0f)
            {
                if (enc.Core == null)
                {
                    yield return null;
                    guard -= Time.unscaledDeltaTime;
                    continue;
                }

                if (enc.Core.Phase == MemoryPhase.Watch)
                {
                    enc.DebugFinishWatchImmediate();
                }
                else if (enc.IsWaitingForInput)
                {
                    enc.DebugPressWrong();
                }

                guard -= Time.unscaledDeltaTime;
                yield return null;
            }

            yield return WaitForScene(ShellScenes.Results);
            Assert.AreEqual(ShellScenes.Results, SceneManager.GetActiveScene().name);
            Assert.AreEqual(false, GameFlowManager.Instance.LastBattleWon);
        }

        private static IEnumerator LoadBattle()
        {
            var op = SceneManager.LoadSceneAsync(ShellScenes.Battle);
            while (op != null && !op.isDone) yield return null;
            yield return null;
            yield return null;
            float wait = 5f;
            while (GateDroneEncounter.Active == null && wait > 0f)
            {
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static IEnumerator WaitForScene(string name)
        {
            float t = 10f;
            while (SceneManager.GetActiveScene().name != name && t > 0f)
            {
                t -= Time.unscaledDeltaTime;
                yield return null;
            }
        }
    }
}
