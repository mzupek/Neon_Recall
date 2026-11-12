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
            // Disarm Editor capture harness so it cannot auto-press during tests.
#if UNITY_EDITOR
            UnityEditor.SessionState.SetBool("NeonRecall.PresentationPass.Armed", false);
#endif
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
            yield return SkipBootAndReachYourTurn();

            var enc = GateDroneEncounter.Active;
            Assert.IsTrue(enc.IsWaitingForInput, "Should be on YOUR TURN");
            var phase = enc.Core.Phase;
            int index = enc.Core.InputIndex;
            int locks = enc.Core.LocksOpened;
            int hp = enc.Core.HeroHp;

            for (int i = 0; i < 30; i++) yield return null;

            Assert.AreEqual(phase, enc.Core.Phase);
            Assert.AreEqual(index, enc.Core.InputIndex);
            Assert.AreEqual(locks, enc.Core.LocksOpened);
            Assert.AreEqual(hp, enc.Core.HeroHp);
            Assert.IsTrue(enc.IsWaitingForInput);
        }

        /// <summary>
        /// Regression: presentation harness / audio must not auto-advance YOUR TURN.
        /// Sends NO input for 15s of simulated time.
        /// </summary>
        [UnityTest]
        public IEnumerator YourTurn_NoInput_For15SimulatedSeconds_StaysWaiting()
        {
            yield return LoadBattle();
            yield return SkipBootAndReachYourTurn();

            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc);
            Assert.IsTrue(enc.IsWaitingForInput, "Precondition: YOUR TURN");
            Assert.AreEqual(MemoryPhase.YourTurn, enc.Core.Phase);

            int locksBefore = enc.Core.LocksOpened;
            int hpBefore = enc.Core.HeroHp;
            int indexBefore = enc.Core.InputIndex;

            // 15 seconds of simulated time — do not call DebugPress* / FinishWatch.
            float remaining = 15f;
            while (remaining > 0f)
            {
                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }

            enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc, "Encounter must still be active");
            Assert.IsNotNull(enc.Core);
            Assert.IsTrue(
                enc.Core.Phase == MemoryPhase.YourTurn || enc.Core.Phase == MemoryPhase.Watch,
                $"Expected Watch or YOUR TURN after idle wait, got {enc.Core.Phase}");
            // If still Watch (boot edge), finish once then assert YourTurn holds — but never Press.
            if (enc.Core.Phase == MemoryPhase.Watch)
            {
                Assert.Fail("Fell back to Watch without Press — state machine advanced incorrectly");
            }

            Assert.AreEqual(MemoryPhase.YourTurn, enc.Core.Phase);
            Assert.IsTrue(enc.IsWaitingForInput);
            Assert.AreEqual(locksBefore, enc.Core.LocksOpened, "Lock count must not change without Press");
            Assert.AreEqual(hpBefore, enc.Core.HeroHp, "HP must not change without Press");
            Assert.AreEqual(indexBefore, enc.Core.InputIndex, "Input index must not advance without Press");
        }

        [UnityTest]
        public IEnumerator MusicBus_AtMostOneLoudSource_AcrossPhases()
        {
            yield return LoadBattle();
            var music = ShellMusicService.Ensure();
            Assert.IsNotNull(music);

            // VS / boot
            yield return SampleMusic(music, "boot", 1.5f);

            yield return SkipBootAndReachYourTurn();
            yield return SampleMusic(music, "yourTurn", 0.5f);

            var enc = GateDroneEncounter.Active;
            // Miss cue
            enc.DebugPressWrong();
            float missWait = 2f;
            while (missWait > 0f && (enc.Core.Phase == MemoryPhase.ResolvingMiss ||
                                     (enc.Presenter != null && enc.Presenter.IsCuePlaying)))
            {
                Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, "Miss cue: >1 loud music bus");
                Assert.LessOrEqual(CountForeignMusicSources(music), 0, "Miss cue: foreign music playing");
                missWait -= Time.unscaledDeltaTime;
                yield return null;
            }

            // Back to watch / your turn
            float settle = 8f;
            while (settle > 0f && !enc.IsWaitingForInput)
            {
                if (enc.Core.Phase == MemoryPhase.Watch) enc.DebugFinishWatchImmediate();
                Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, "Settle: >1 loud music bus");
                settle -= Time.unscaledDeltaTime;
                yield return null;
            }

            // Hit cue (correct solve one lock)
            if (enc.IsWaitingForInput)
            {
                while (enc.IsWaitingForInput)
                {
                    enc.DebugPressExpected();
                    yield return null;
                }
            }

            float hitWait = 2.5f;
            while (hitWait > 0f && enc.Core != null &&
                   (enc.Core.Phase == MemoryPhase.ResolvingUnlock ||
                    (enc.Presenter != null && enc.Presenter.IsCuePlaying)))
            {
                Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, "Hit cue: >1 loud music bus");
                hitWait -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, "Post-hit music bus");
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

                var presenter = enc.Presenter;
                if (presenter != null && presenter.IsCuePlaying)
                {
                    guard -= Time.unscaledDeltaTime;
                    yield return null;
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

                var presenter = enc.Presenter;
                if (presenter != null && presenter.IsCuePlaying)
                {
                    guard -= Time.unscaledDeltaTime;
                    yield return null;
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

        private static IEnumerator SampleMusic(ShellMusicService music, string label, float seconds)
        {
            float t = seconds;
            while (t > 0f)
            {
                Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, $"{label}: loud bus >1 ({music.DescribePlayingMusic()})");
                t -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static int CountForeignMusicSources(ShellMusicService music)
        {
            int n = 0;
            foreach (var src in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (src == null || !src.isPlaying || src.clip == null) continue;
                if (src.transform.IsChildOf(music.transform)) continue;
                if (src.loop || src.clip.length > 5f) n++;
            }
            return n;
        }

        private static IEnumerator SkipBootAndReachYourTurn()
        {
            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc, "GateDroneEncounter should be active");

            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            float boot = 12f;
            while (presenter != null && presenter.IsCuePlaying && boot > 0f)
            {
                presenter.DebugRequestSkip();
                boot -= Time.unscaledDeltaTime;
                yield return null;
                presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            }
            if (presenter != null && presenter.IsCuePlaying)
            {
                presenter.DebugForceEndBoot();
            }

            float timeout = 20f;
            while (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Idle && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            timeout = 20f;
            while (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Watch && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            if (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
            {
                enc.DebugFinishWatchImmediate();
            }

            float yt = 6f;
            while (enc != null && !enc.IsWaitingForInput && yt > 0f)
            {
                if (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                {
                    enc.DebugFinishWatchImmediate();
                }
                yt -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(enc != null && enc.IsWaitingForInput, "Should be on YOUR TURN");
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
