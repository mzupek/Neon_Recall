using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Game.Modes;
using NeonRecall.Shell;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Captures Results victory/defeat at 16:9 and iPhone-tall. Menu-armed; disarms when Edit Mode idle.
    /// </summary>
    public static class ResultsScreenCapture
    {
        private const string ArmedKey = "NeonRecall.ResultsScreen.Armed";
        private const string PhaseKey = "NeonRecall.ResultsScreen.Phase";
        private const string OutDir = "Artifacts/ResultsScreen";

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

        [MenuItem("Neon Recall/Shell/Capture Results Screen Screenshots")]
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
            EditorSceneManager.OpenScene("Assets/Scenes/Results.unity");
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
            _phaseStart = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static double _phaseStart;
        private static bool _waitingShot;

        private static void Tick()
        {
            if (!SessionState.GetBool(ArmedKey, false) || !EditorApplication.isPlaying)
            {
                EditorApplication.update -= Tick;
                return;
            }

            int phase = SessionState.GetInt(PhaseKey, 0);
            float elapsed = (float)(EditorApplication.timeSinceStartup - _phaseStart);

            if (phase == 0)
            {
                GameFlowManager.Instance.ResetRunState();
                GameFlowManager.Instance.SetPlayerHp(100);
                GameFlowManager.Instance.CompleteEncounter(true);
                Advance(1);
                return;
            }

            if (phase == 1 && SceneManager.GetActiveScene().name == ShellScenes.Results && elapsed > 0.7f && !_waitingShot)
            {
                _waitingShot = true;
                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                EditorApplication.delayCall += () =>
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "victory_16x9.png"));
                    Screen.SetResolution(1170, 2532, FullScreenMode.Windowed);
                    EditorApplication.delayCall += () =>
                    {
                        ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "victory_iphone_tall.png"));
                        _waitingShot = false;
                        Advance(2);
                    };
                };
                return;
            }

            if (phase == 2)
            {
                GameFlowManager.Instance.ResetRunState();
                GameFlowManager.Instance.SetPlayerHp(40);
                GameFlowManager.Instance.CompleteEncounter(false);
                Advance(3);
                return;
            }

            if (phase == 3 && SceneManager.GetActiveScene().name == ShellScenes.Results && elapsed > 0.7f && !_waitingShot)
            {
                _waitingShot = true;
                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                EditorApplication.delayCall += () =>
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "defeat_16x9.png"));
                    Screen.SetResolution(1170, 2532, FullScreenMode.Windowed);
                    EditorApplication.delayCall += () =>
                    {
                        ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "defeat_iphone_tall.png"));
                        Finish("ok");
                    };
                };
                return;
            }

            if (elapsed > 45f) Finish("timeout phase=" + phase);
        }

        private static void Advance(int next)
        {
            SessionState.SetInt(PhaseKey, next);
            _phaseStart = EditorApplication.timeSinceStartup;
            _waitingShot = false;
        }

        private static void Finish(string status)
        {
            File.WriteAllText(Path.Combine(OutDir, "capture_status.txt"), status + "\n");
            SessionState.SetBool(ArmedKey, false);
            SessionState.SetInt(PhaseKey, 0);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            Debug.Log("[ResultsScreenCapture] " + status);
        }
    }
}
