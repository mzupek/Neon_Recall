using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;

namespace NeonRecall.Editor
{
    /// <summary>
    /// One-shot screenshot capture for BattleFlowFix2. Menu-armed only; SessionState disarmed when idle.
    /// </summary>
    public static class BattleFlowFix2Capture
    {
        private const string ArmedKey = "NeonRecall.BattleFlowFix2.Armed";
        private const string PhaseKey = "NeonRecall.BattleFlowFix2.Phase";
        private const string OutDir = "Artifacts/BattleFlowFix2";

        [InitializeOnLoadMethod]
        private static void Bootstrap()
        {
            if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool(ArmedKey, false);
                SessionState.SetInt(PhaseKey, 0);
            }
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
        }

        [MenuItem("Neon Recall/Shell/Capture BattleFlowFix2 Screenshots")]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(Path.Combine(OutDir, "capture_status.txt"), "ARMED\n");
            SessionState.SetBool(ArmedKey, true);
            SessionState.SetInt(PhaseKey, 0);
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += EnterPlay;
                return;
            }
            EnterPlay();
        }

        private static void EnterPlay()
        {
            SessionState.SetBool(ArmedKey, true);
            EditorSceneManager.OpenScene("Assets/Scenes/Adventure_Puzzle.unity");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlay(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(ArmedKey, false);
                EditorApplication.update -= Tick;
                return;
            }
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(ArmedKey, false)) return;
            SessionState.SetInt(PhaseKey, 0);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static double _phaseStart;

        private static void Tick()
        {
            if (!SessionState.GetBool(ArmedKey, false) || !EditorApplication.isPlaying)
            {
                EditorApplication.update -= Tick;
                return;
            }

            int phase = SessionState.GetInt(PhaseKey, 0);
            if (_phaseStart <= 0) _phaseStart = EditorApplication.timeSinceStartup;
            float elapsed = (float)(EditorApplication.timeSinceStartup - _phaseStart);

            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            var enc = GateDroneEncounter.Active;

            if (phase == 0)
            {
                if (presenter != null && presenter.ActiveCueId == PresentationShotCues.Establish &&
                    presenter.ActiveCuePhase == CuePhase.Holding)
                {
                    presenter.DebugTapContinue();
                }
                else if (presenter != null && presenter.ActiveCueId == PresentationShotCues.VsIntro &&
                         presenter.ActiveCuePhase == CuePhase.Holding)
                {
                    Capture("01_vs_hold.png", "vs");
                    Advance(1);
                }
                else if (elapsed > 30f) Fail("timeout establish/vs");
                return;
            }

            if (phase == 1)
            {
                if (presenter != null && presenter.IsCuePlaying)
                {
                    presenter.DebugTapContinue();
                    return;
                }
                if (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                    enc.DebugFinishWatchImmediate();
                if (enc != null && enc.IsWaitingForInput)
                {
                    Capture("02_your_turn.png", "yourturn");
                    Advance(2);
                }
                else if (elapsed > 35f) Fail("timeout yourturn");
                return;
            }

            if (phase == 2)
            {
                if (enc != null && enc.IsWaitingForInput) enc.DebugPressExpected();
                if (presenter != null && presenter.ActiveCueId == PresentationShotCues.Hit &&
                    presenter.ActiveCuePhase == CuePhase.Holding)
                {
                    Capture("03_hit_hold.png", "hit");
                    Advance(3);
                }
                else if (elapsed > 30f) Fail("timeout hit");
                return;
            }

            if (phase == 3)
            {
                if (presenter != null && presenter.IsCuePlaying)
                {
                    if (presenter.ActiveCueId == PresentationShotCues.FinisherKo &&
                        presenter.ActiveCuePhase == CuePhase.Holding)
                    {
                        Capture("04_finisher_hold.png", "finisher");
                        File.AppendAllText(Path.Combine(OutDir, "capture_status.txt"), "DONE\n");
                        Finish();
                        return;
                    }
                    presenter.DebugTapContinue();
                    return;
                }
                if (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                    enc.DebugFinishWatchImmediate();
                else if (enc != null && enc.IsWaitingForInput)
                    enc.DebugPressExpected();
                if (elapsed > 100f) Fail("timeout finisher");
            }
        }

        private static void Advance(int phase)
        {
            SessionState.SetInt(PhaseKey, phase);
            _phaseStart = EditorApplication.timeSinceStartup;
        }

        private static void Capture(string file, string tag)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, file));
            File.AppendAllText(Path.Combine(OutDir, "capture_status.txt"), tag + "\n");
        }

        private static void Fail(string why)
        {
            File.AppendAllText(Path.Combine(OutDir, "capture_status.txt"), "FAIL " + why + "\n");
            Finish();
        }

        private static void Finish()
        {
            SessionState.SetBool(ArmedKey, false);
            SessionState.SetInt(PhaseKey, 0);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
        }
    }
}
