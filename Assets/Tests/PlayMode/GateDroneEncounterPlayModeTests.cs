using System.Collections;
using System.Collections.Generic;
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

        /// <summary>
        /// With no input for 20s, battle must still hold on Establish (tap-to-continue).
        /// </summary>
        [UnityTest]
        public IEnumerator Establish_NoInput_For20Seconds_StaysHolding()
        {
            yield return LoadBattle();

            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            Assert.IsNotNull(presenter);

            float waitCue = 8f;
            while (waitCue > 0f &&
                   (presenter.ActiveCueId != PresentationShotCues.Establish ||
                    presenter.ActiveCuePhase == CuePhase.Idle))
            {
                waitCue -= Time.unscaledDeltaTime;
                yield return null;
                presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (presenter == null) break;
            }

            Assert.IsNotNull(presenter);
            Assert.AreEqual(PresentationShotCues.Establish, presenter.ActiveCueId,
                "Should be on Establish cue");
            Assert.IsTrue(
                presenter.ActiveCuePhase == CuePhase.Playing || presenter.ActiveCuePhase == CuePhase.Holding,
                $"Expected Playing or Holding, got {presenter.ActiveCuePhase}");

            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc);
            // Core must not have started — still in boot before StartEncounter.
            Assert.IsTrue(enc.Core == null || enc.Core.Phase == MemoryPhase.Idle,
                $"Core must stay Idle during Establish hold, got {enc.Core?.Phase}");

            float remaining = 20f;
            while (remaining > 0f)
            {
                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }

            presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            Assert.IsNotNull(presenter);
            Assert.AreEqual(PresentationShotCues.Establish, presenter.ActiveCueId,
                "Establish must still be active after 20s with no input");
            Assert.IsTrue(presenter.IsCuePlaying);
            Assert.IsTrue(
                presenter.ActiveCuePhase == CuePhase.Playing || presenter.ActiveCuePhase == CuePhase.Holding);
            enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc);
            Assert.IsTrue(enc.Core == null || enc.Core.Phase == MemoryPhase.Idle,
                "State must be unchanged after 20s idle on Establish");
        }

        /// <summary>
        /// Hit video clip must hold for 20s with no input (same contract as still cues).
        /// </summary>
        [UnityTest]
        public IEnumerator HitClip_NoInput_For20Seconds_StaysHolding()
        {
            yield return LoadBattle();
            yield return SkipBootAndReachYourTurn();

            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc);
            while (enc.IsWaitingForInput)
            {
                enc.DebugPressExpected();
                yield return null;
            }

            yield return WaitForCueId(PresentationShotCues.Hit, 12f);
            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            Assert.IsNotNull(presenter);
            Assert.AreEqual(PresentationShotCues.Hit, presenter.ActiveCueId);

            // Wait until Playing→Holding (clip end) if needed, then idle 20s.
            float toHold = 30f;
            while (toHold > 0f && presenter.ActiveCuePhase == CuePhase.Playing)
            {
                toHold -= Time.unscaledDeltaTime;
                yield return null;
                presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (presenter == null) break;
            }

            Assert.IsNotNull(presenter);
            Assert.AreEqual(PresentationShotCues.Hit, presenter.ActiveCueId);
            Assert.AreEqual(CuePhase.Holding, presenter.ActiveCuePhase,
                "Hit clip must reach Holding (last frame) without auto-dismiss");

            float remaining = 20f;
            while (remaining > 0f)
            {
                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }

            presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            Assert.IsNotNull(presenter);
            Assert.AreEqual(PresentationShotCues.Hit, presenter.ActiveCueId,
                "Hit clip must still hold after 20s with no input");
            Assert.AreEqual(CuePhase.Holding, presenter.ActiveCuePhase);
            Assert.IsTrue(presenter.IsCuePlaying);
            enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc);
            Assert.AreEqual(MemoryPhase.ResolvingUnlock, enc.Core.Phase,
                "Core must stay on ResolvingUnlock until Hit is dismissed");
        }

        /// <summary>
        /// At most one music-role AudioSource across Title-less battle phases + Results.
        /// </summary>
        [UnityTest]
        public IEnumerator MusicRole_AtMostOneSource_AcrossBattlePhases()
        {
            yield return LoadBattle();
            var music = ShellMusicService.Ensure();
            music.SilenceForeignAudio();

            yield return AssertMusicRoleAtMostOne(music, "boot");
            yield return TapThroughCue(PresentationShotCues.Establish, null);
            yield return AssertMusicRoleAtMostOne(music, "afterEstablish");
            yield return TapThroughCue(PresentationShotCues.VsIntro, null);
            yield return AssertMusicRoleAtMostOne(music, "vs");

            var enc = GateDroneEncounter.Active;
            float watchGuard = 25f;
            while (enc != null && !enc.IsWaitingForInput && watchGuard > 0f)
            {
                if (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                    enc.DebugFinishWatchImmediate();
                watchGuard -= Time.unscaledDeltaTime;
                yield return null;
            }
            yield return AssertMusicRoleAtMostOne(music, "yourTurn");

            while (enc != null && enc.IsWaitingForInput)
            {
                enc.DebugPressExpected();
                yield return null;
            }
            yield return WaitForCueId(PresentationShotCues.Hit, 12f);
            yield return AssertMusicRoleAtMostOne(music, "hitClip");
            yield return TapThroughCue(PresentationShotCues.Hit, null, alreadyOnCue: true);
            yield return AssertMusicRoleAtMostOne(music, "afterHit");

            // Drive to Finisher
            float guard = 90f;
            while (enc != null && GateDroneEncounter.Active != null &&
                   SceneManager.GetActiveScene().name != ShellScenes.Results && guard > 0f)
            {
                yield return AssertMusicRoleAtMostOne(music, "drive");
                var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (presenter != null && presenter.IsCuePlaying)
                {
                    if (presenter.ActiveCueId == PresentationShotCues.FinisherKo)
                        yield return AssertMusicRoleAtMostOne(music, "finisher");
                    presenter.DebugTapContinue();
                    yield return null;
                    presenter.DebugTapContinue();
                }
                else if (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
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
            music.SilenceForeignAudio();
            yield return AssertMusicRoleAtMostOne(music, "results");
        }

        /// <summary>
        /// Tap through Establish → VS → WATCH → YOUR TURN → Hit → WATCH, and Miss path.
        /// </summary>
        [UnityTest]
        public IEnumerator CueSequence_TapThrough_EstablishVsWatchYourTurnHitMiss()
        {
            yield return LoadBattle();
            var music = ShellMusicService.Ensure();
            var sequence = new List<string>();

            yield return TapThroughCue(PresentationShotCues.Establish, sequence);
            yield return TapThroughCue(PresentationShotCues.VsIntro, sequence);

            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc);

            // After VS dismiss, watch should start (timed) then YOUR TURN.
            float watchGuard = 25f;
            while (enc != null && !enc.IsWaitingForInput && watchGuard > 0f)
            {
                if (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                {
                    // Let watch run naturally once; if too slow, finish for test speed after a beat.
                    if (watchGuard < 18f) enc.DebugFinishWatchImmediate();
                }
                Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, "Music bus during watch");
                watchGuard -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(enc.IsWaitingForInput, "YOUR TURN after Establish→VS→WATCH");
            sequence.Add("YOUR_TURN");

            // Solve lock 1 → Hit cue → tap → WATCH again.
            while (enc.IsWaitingForInput)
            {
                enc.DebugPressExpected();
                yield return null;
            }

            yield return WaitForCueId(PresentationShotCues.Hit, 6f);
            yield return AssertMusicCleanAfterCueReady(music);
            yield return TapThroughCue(PresentationShotCues.Hit, sequence, alreadyOnCue: true);

            // Back to watch / your turn
            watchGuard = 20f;
            while (enc != null && !enc.IsWaitingForInput && watchGuard > 0f)
            {
                if (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                    enc.DebugFinishWatchImmediate();
                // Dismiss residual hold if any
                var p = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (p != null && p.IsCuePlaying) p.DebugTapContinue();
                watchGuard -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(enc.IsWaitingForInput, "YOUR TURN after Hit tap");
            sequence.Add("YOUR_TURN_2");

            // Miss path
            enc.DebugPressWrong();
            yield return WaitForCueId(PresentationShotCues.Miss, 6f);
            yield return AssertMusicCleanAfterCueReady(music);
            yield return TapThroughCue(PresentationShotCues.Miss, sequence, alreadyOnCue: true);

            watchGuard = 20f;
            while (enc != null && !enc.IsWaitingForInput && watchGuard > 0f)
            {
                if (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                    enc.DebugFinishWatchImmediate();
                var p = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (p != null && p.IsCuePlaying) p.DebugTapContinue();
                watchGuard -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(enc.IsWaitingForInput || enc.Core.Phase == MemoryPhase.Watch,
                "After Miss tap, watch or YOUR TURN");

            CollectionAssert.AreEqual(
                new[]
                {
                    PresentationShotCues.Establish,
                    PresentationShotCues.VsIntro,
                    "YOUR_TURN",
                    PresentationShotCues.Hit,
                    "YOUR_TURN_2",
                    PresentationShotCues.Miss
                },
                sequence);
        }

        [UnityTest]
        public IEnumerator CueDismiss_LeavesSingleMusicBus_NoOrphanSfx()
        {
            yield return LoadBattle();
            var music = ShellMusicService.Ensure();

            yield return TapThroughCue(PresentationShotCues.Establish, null);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.LessOrEqual(music.CountLoudBusPlaying(), 1);
            Assert.AreEqual(0, music.CountOrphanSfxPlaying(), "Orphan SFX after Establish dismiss");
            Assert.IsFalse(music.IsSfxPlaying, "Shell SFX must stop after Establish dismiss");

            yield return TapThroughCue(PresentationShotCues.VsIntro, null);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, "One music bus after VS");
            Assert.AreEqual(0, music.CountOrphanSfxPlaying());
            Assert.IsFalse(music.IsSfxPlaying);

            // Reach YOUR TURN and fire Hit
            var enc = GateDroneEncounter.Active;
            float guard = 25f;
            while (enc != null && !enc.IsWaitingForInput && guard > 0f)
            {
                if (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                    enc.DebugFinishWatchImmediate();
                guard -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(enc != null && enc.IsWaitingForInput);
            while (enc.IsWaitingForInput)
            {
                enc.DebugPressExpected();
                yield return null;
            }
            yield return WaitForCueId(PresentationShotCues.Hit, 6f);
            yield return TapThroughCue(PresentationShotCues.Hit, null, alreadyOnCue: true);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, "One music bus after Hit dismiss");
            Assert.AreEqual(0, music.CountOrphanSfxPlaying(), "No orphan SFX after Hit dismiss");
            Assert.IsFalse(music.IsSfxPlaying, "Shell SFX stopped after Hit dismiss");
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

            float remaining = 15f;
            while (remaining > 0f)
            {
                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }

            enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc, "Encounter must still be active");
            Assert.AreEqual(MemoryPhase.YourTurn, enc.Core.Phase);
            Assert.IsTrue(enc.IsWaitingForInput);
            Assert.AreEqual(locksBefore, enc.Core.LocksOpened);
            Assert.AreEqual(hpBefore, enc.Core.HeroHp);
            Assert.AreEqual(indexBefore, enc.Core.InputIndex);
        }

        [UnityTest]
        public IEnumerator MusicBus_AtMostOneLoudSource_AcrossPhases()
        {
            yield return LoadBattle();
            var music = ShellMusicService.Ensure();
            Assert.IsNotNull(music);

            yield return SampleMusic(music, "boot", 1.0f);
            yield return SkipBootAndReachYourTurn();
            yield return SampleMusic(music, "yourTurn", 0.5f);

            var enc = GateDroneEncounter.Active;
            enc.DebugPressWrong();
            yield return WaitForCueId(PresentationShotCues.Miss, 6f);
            float missHold = 2f;
            while (missHold > 0f)
            {
                Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, "Miss cue: >1 loud music bus");
                missHold -= Time.unscaledDeltaTime;
                yield return null;
            }
            yield return DismissActiveCue();

            float settle = 8f;
            while (settle > 0f && !enc.IsWaitingForInput)
            {
                if (enc.Core.Phase == MemoryPhase.Watch) enc.DebugFinishWatchImmediate();
                Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, "Settle: >1 loud music bus");
                settle -= Time.unscaledDeltaTime;
                yield return null;
            }

            if (enc.IsWaitingForInput)
            {
                while (enc.IsWaitingForInput)
                {
                    enc.DebugPressExpected();
                    yield return null;
                }
            }

            yield return WaitForCueId(PresentationShotCues.Hit, 6f);
            float hitHold = 2f;
            while (hitHold > 0f)
            {
                Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, "Hit cue: >1 loud music bus");
                hitHold -= Time.unscaledDeltaTime;
                yield return null;
            }
            yield return DismissActiveCue();
            Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, "Post-hit music bus");
        }

        [UnityTest]
        public IEnumerator WinPath_ReachesResults()
        {
            yield return LoadBattle();
            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc);

            float guard = 120f;
            while (enc != null && !enc.GetComponentInParent<ShellBattleHost>().IsFinished && guard > 0f)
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
                    // Playing→Hold then Hold→complete needs two taps across frames.
                    yield return null;
                    presenter.DebugTapContinue();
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
        public IEnumerator LossPath_ShowsContinueScreen_NotResults()
        {
            yield return LoadBattle();
            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc);

            float guard = 90f;
            while (enc != null && GateDroneEncounter.Active != null &&
                   !Object.FindFirstObjectByType<ShellBattleHost>().IsFinished && guard > 0f)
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

            // Adventure: 0 life shows the continue screen (Continue to world start, or Quit to map).
            yield return null;
            var host = Object.FindFirstObjectByType<ShellBattleHost>();
            Assert.IsNotNull(host);
            Assert.IsTrue(host.IsFinished, "the loss should have finished the battle");
            Assert.AreEqual(ShellScenes.Battle, SceneManager.GetActiveScene().name);
            Assert.IsNotNull(host.ContinueScreen);
            Assert.IsTrue(host.ContinueScreen.IsShowing);
            Assert.AreEqual(false, GameFlowManager.Instance.LastBattleWon);
            Assert.IsNotNull(enc.Runner);
            Assert.AreEqual(AdventureLens.Core.Flow.EncounterExit.ContinueScreen, enc.Runner.Outcome.Exit);
        }

        private static IEnumerator TapThroughCue(string cueId, List<string> sequence, bool alreadyOnCue = false)
        {
            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            Assert.IsNotNull(presenter);

            if (!alreadyOnCue)
            {
                yield return WaitForCueId(cueId, 10f);
                presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            }

            Assert.IsNotNull(presenter);
            Assert.AreEqual(cueId, presenter.ActiveCueId, $"Expected cue {cueId}");

            // Ensure debounce elapsed, then tap Playing→Hold (if needed) and Hold→complete.
            yield return new WaitForSecondsRealtime(CuePlayer.DefaultInputDebounceSec + 0.05f);

            float guard = 12f;
            while (presenter != null && presenter.IsCuePlaying &&
                   presenter.ActiveCueId == cueId && guard > 0f)
            {
                presenter.DebugTapContinue();
                guard -= Time.unscaledDeltaTime;
                yield return null;
                presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            }

            Assert.IsTrue(presenter == null || presenter.ActiveCueId != cueId || !presenter.IsCuePlaying,
                $"Cue {cueId} should have completed");
            sequence?.Add(cueId);
        }

        private static IEnumerator WaitForCueId(string cueId, float timeout)
        {
            float t = timeout;
            while (t > 0f)
            {
                var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (presenter != null && presenter.ActiveCueId == cueId && presenter.IsCuePlaying)
                    yield break;
                t -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.Fail($"Timed out waiting for cue '{cueId}'");
        }

        private static IEnumerator DismissActiveCue()
        {
            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            if (presenter == null || !presenter.IsCuePlaying) yield break;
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

        private static IEnumerator AssertMusicCleanAfterCueReady(ShellMusicService music)
        {
            Assert.LessOrEqual(music.CountLoudBusPlaying(), 1);
            Assert.AreEqual(0, music.CountOrphanSfxPlaying());
            Assert.LessOrEqual(music.CountMusicRoleSourcesPlaying(), 1);
            yield break;
        }

        private static IEnumerator AssertMusicRoleAtMostOne(ShellMusicService music, string label)
        {
            int n = music.CountMusicRoleSourcesPlaying();
            Assert.LessOrEqual(n, 1,
                $"{label}: music-role sources playing={n} ({music.DescribePlayingMusic()})");
            Assert.LessOrEqual(music.CountLoudBusPlaying(), 1, $"{label}: loud bus >1");
            yield return null;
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

        private static IEnumerator SkipBootAndReachYourTurn()
        {
            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc, "GateDroneEncounter should be active");

            yield return TapThroughCue(PresentationShotCues.Establish, null);
            yield return TapThroughCue(PresentationShotCues.VsIntro, null);

            float timeout = 25f;
            while (enc != null && !enc.IsWaitingForInput && timeout > 0f)
            {
                if (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                {
                    enc.DebugFinishWatchImmediate();
                }
                var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (presenter != null && presenter.IsCuePlaying)
                {
                    presenter.DebugTapContinue();
                }
                timeout -= Time.unscaledDeltaTime;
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
