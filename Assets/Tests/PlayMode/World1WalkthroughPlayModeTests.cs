using System.Collections;
using System.Collections.Generic;
using NeonRecall.Game.Modes;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NeonRecall.Tests.PlayMode
{
    /// <summary>
    /// The full MVP path from Title.unity: Start → Intro cutscene → 4 hover runs, each with its comm lock-in
    /// (pads 5-8 unlock one per lock-in) → mentor placeholder → two-phase Gate (locks, then the hack) → Results.
    /// The loss branch: Gate loss → continue prompt → World 1 start again, cleared hover chain skipped.
    /// </summary>
    public class World1WalkthroughPlayModeTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            InputContextService.ResetForTests();
            ProgressionService.ResetForTests();
            AdventureSessionService.ResetForTests();
#if UNITY_EDITOR
            UnityEditor.SessionState.SetBool("NeonRecall.PresentationPass.Armed", false);
            UnityEditor.SessionState.SetBool("ShellFlowSmoke.Armed", false);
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
        public IEnumerator Title_Start_Plays_Hover_Runs_LockIns_Mentor_TwoPhase_Gate_To_Results()
        {
            yield return StartFromTitle();
            var db = AdventureSessionService.Current.Content;
            var hover = db.FindEncounter("enc-hover-test");
            var gate = db.FindEncounter("enc-gate-drone");

            var log = new List<string>();
            var pads = new List<int>();
            yield return DriveWorld1ToBattle(log, pads);

            var world = db.FindWorld(db.header.startWorldId);
            var expected = new List<string> { "Cutscene:" + world.entrySceneId };
            foreach (var set in hover.lockInSetIds)
            {
                expected.Add("HoverRun:" + set);
                expected.Add("LockIn:" + set);
            }

            expected.Add("Cleared:" + hover.id);
            expected.Add("Cutscene:" + db.FindStage("meet_your_mentor").entrySceneId);
            expected.Add("Battle:" + gate.id);
            CollectionAssert.AreEqual(expected, log, string.Join(" > ", log));
            CollectionAssert.AreEqual(new[] { 4, 5, 6, 7, 8 }, pads, "one new pad after each lock-in");
            Assert.IsTrue(AdventureSessionService.Current.Flags.GetBool("hoverboard_test_passed"));

            yield return WaitForScene(ShellScenes.Battle, 15f);
            Assert.AreEqual(ShellScenes.Battle, SceneManager.GetActiveScene().name, "the Gate loads after the mentor scene");
            var sawHack = false;
            yield return DriveGate(win: true, onHack: () => sawHack = true);
            Assert.IsTrue(sawHack, "phase 2 (the wrist-comm hack) played");

            yield return WaitForScene(ShellScenes.Results, 15f);
            Assert.AreEqual(ShellScenes.Results, SceneManager.GetActiveScene().name, "a Gate win loads Results");
            Assert.AreEqual(true, GameFlowManager.Instance.LastBattleWon);
        }

        [UnityTest]
        public IEnumerator Gate_Loss_Continue_Returns_To_World1_Start_Skipping_Cleared_Hover_Then_Wins()
        {
            yield return StartFromTitle();
            var db = AdventureSessionService.Current.Content;
            var hover = db.FindEncounter("enc-hover-test");
            var gate = db.FindEncounter("enc-gate-drone");

            yield return DriveWorld1ToBattle(new List<string>(), new List<int>());
            yield return WaitForScene(ShellScenes.Battle, 15f);
            yield return DriveGate(win: false, onHack: null);

            var host = Object.FindFirstObjectByType<ShellBattleHost>();
            Assert.IsNotNull(host);
            Assert.IsTrue(host.IsFinished);
            Assert.IsNotNull(host.ContinueScreen);
            Assert.IsTrue(host.ContinueScreen.IsShowing, "a Gate loss shows the continue prompt");
            Assert.AreEqual(ShellScenes.Battle, SceneManager.GetActiveScene().name);

            host.ContinueScreen.Continue();
            yield return WaitForScene(ShellScenes.World1, 15f);
            Assert.AreEqual(ShellScenes.World1, SceneManager.GetActiveScene().name, "continue goes back to the World 1 start");
            Assert.AreEqual(1, AdventureSessionService.Current.Continues);
            yield return WaitForDirector();
            Assert.IsTrue(World1Director.Active.Flow.IsReplay);

            var log = new List<string>();
            yield return DriveWorld1ToBattle(log, new List<int>());
            var world = db.FindWorld(db.header.startWorldId);
            CollectionAssert.AreEqual(new[]
            {
                "Cutscene:" + world.entrySceneId,
                "Skipped:" + hover.id,
                "Cutscene:" + db.FindStage("meet_your_mentor").entrySceneId,
                "Battle:" + gate.id
            }, log, string.Join(" > ", log));
            Assert.AreEqual(8, AdventureSessionService.Current.Comm.PadCount, "pads kept across the continue");

            yield return WaitForScene(ShellScenes.Battle, 15f);
            yield return DriveGate(win: true, onHack: null);
            yield return WaitForScene(ShellScenes.Results, 15f);
            Assert.AreEqual(ShellScenes.Results, SceneManager.GetActiveScene().name);
        }

        // ---------- drivers ----------

        private static IEnumerator StartFromTitle()
        {
            var op = SceneManager.LoadSceneAsync(ShellScenes.Title);
            while (op != null && !op.isDone) yield return null;
            TitleMenuController title = null;
            float wait = 10f;
            while ((title == null || title.StartButton == null) && wait > 0f)
            {
                title = Object.FindFirstObjectByType<TitleMenuController>();
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsNotNull(title, "TitleMenuController in Title.unity");
            Assert.IsNotNull(title.StartButton, "Start button");
            // A route from the previous test may still be fading out; Start is ignored until it ends.
            wait = 5f;
            while (GameStateService.Instance != null && GameStateService.Instance.IsLoading && wait > 0f)
            {
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsFalse(GameStateService.Instance.IsLoading, "scene router idle before Start");
            title.StartButton.onClick.Invoke();
            yield return WaitForScene(ShellScenes.World1, 15f);
            Assert.AreEqual(ShellScenes.World1, SceneManager.GetActiveScene().name, "Start opens World 1, not the Gate");
            yield return WaitForDirector();
        }

        private static IEnumerator WaitForDirector()
        {
            float wait = 5f;
            while ((World1Director.Active == null || World1Director.Active.Flow == null) && wait > 0f)
            {
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsNotNull(World1Director.Active, "World1Director attached");
            Assert.IsNotNull(World1Director.Active.Flow);
        }

        /// <summary>Plays World 1 through its UI hooks until the Gate is requested. Records the flow log and the pad count before each lock-in.</summary>
        private static IEnumerator DriveWorld1ToBattle(List<string> log, List<int> padsSeen)
        {
            float guard = 240f;
            World1Flow flow = null;
            object lastLockIn = null;
            while (guard > 0f)
            {
                var d = World1Director.Active;
                if (d != null && d.Flow != null)
                {
                    flow = d.Flow;
                    if (flow.State == World1FlowState.BattleRequested) break;
                    switch (flow.State)
                    {
                        case World1FlowState.Cutscene:
                        case World1FlowState.LockInOutro:
                            d.DebugClearTapDebounce();
                            d.Tap();
                            break;
                        case World1FlowState.HoverRun:
                            d.DebugPressExpected();
                            break;
                        case World1FlowState.LockIn:
                            if (!ReferenceEquals(lastLockIn, flow.LockIn))
                            {
                                lastLockIn = flow.LockIn;
                                padsSeen.Add(flow.Session.Comm.PadCount);
                            }

                            if (d.IsWatching) d.DebugFinishWatchImmediate();
                            else if (d.IsLockInAwaitingPress) d.DebugPressExpected();
                            break;
                        case World1FlowState.Lost:
                            Assert.Fail("World 1 lost unexpectedly");
                            break;
                    }
                }

                guard -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsNotNull(flow);
            Assert.AreEqual(World1FlowState.BattleRequested, flow.State, "World 1 reached the Gate: " + string.Join(" > ", flow.Log));
            if (lastLockIn != null) padsSeen.Add(flow.Session.Comm.PadCount);
            log.AddRange(flow.Log);
        }

        private static IEnumerator DriveGate(bool win, System.Action onHack)
        {
            float wait = 8f;
            while (GateDroneEncounter.Active == null && wait > 0f)
            {
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }

            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc, "Gate encounter in Adventure_Puzzle");
            float guard = 180f;
            while (enc != null && enc.Host != null && !enc.Host.IsFinished && guard > 0f)
            {
                if (enc.Core == null)
                {
                    yield return DismissActiveCue();
                    guard -= Time.unscaledDeltaTime;
                    continue;
                }

                var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (presenter != null && presenter.IsCuePlaying)
                {
                    presenter.DebugTapContinue();
                    yield return null;
                    presenter.DebugTapContinue();
                    guard -= Time.unscaledDeltaTime;
                    yield return null;
                    continue;
                }

                if (enc.IsHackWaitingForInput) onHack?.Invoke();
                if (enc.Core.Phase == MemoryPhase.Watch)
                {
                    enc.DebugFinishWatchImmediate();
                }
                else if (enc.IsWaitingForInput)
                {
                    if (win) enc.DebugPressExpected();
                    else enc.DebugPressWrong();
                }

                guard -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsNotNull(enc);
            Assert.IsTrue(enc.Host.IsFinished, "the Gate finished");
            yield return null;
        }

        private static IEnumerator DismissActiveCue()
        {
            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            if (presenter == null || !presenter.IsCuePlaying)
            {
                yield return null;
                yield break;
            }

            yield return new WaitForSecondsRealtime(CuePlayer.DefaultInputDebounceSec + 0.05f);
            float guard = 8f;
            while (presenter != null && presenter.IsCuePlaying && guard > 0f)
            {
                presenter.DebugTapContinue();
                guard -= Time.unscaledDeltaTime;
                yield return null;
                presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            }
        }

        private static IEnumerator WaitForScene(string name, float timeout)
        {
            float t = timeout;
            while (SceneManager.GetActiveScene().name != name && t > 0f)
            {
                t -= Time.unscaledDeltaTime;
                yield return null;
            }

            yield return null;
        }
    }
}
