using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Game.Modes;
using NeonRecall.Shell;

namespace NeonRecall.Editor
{
    /// <summary>
    /// PlayMode smoke for the Adventure shell. Survives domain reload via SessionState.
    /// Writes TestResults/shell-smoke.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class ShellFlowSmokeRunner
    {
        private const string ResultsPath = "TestResults/shell-smoke.txt";
        private const string KeyArmed = "ShellFlowSmoke.Armed";
        private const string KeyPhase = "ShellFlowSmoke.Phase";

        static ShellFlowSmokeRunner()
        {
            // Sticky Armed from a crashed smoke run would ReportWin on the next plain Play.
            // Only the menu item may arm. Clear while idle in Edit Mode; keep Armed across the
            // PlayMode domain reload that follows an intentional menu run.
            if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool(KeyArmed, false);
                SessionState.SetInt(KeyPhase, 0);
            }
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Neon Recall/Shell/Run Flow Smoke")]
        public static void Run()
        {
            var log = new StringBuilder();
            log.AppendLine($"started={System.DateTime.Now:O}");

            PlayerPrefs.DeleteKey(AudioVolumeService.MusicPrefsKey);
            PlayerPrefs.DeleteKey(AudioVolumeService.SfxPrefsKey);
            AudioVolumeService.ResetForTests();
            AudioVolumeService.SetMusicVolume(0.42f);
            AudioVolumeService.SetSfxVolume(0.63f);
            AudioVolumeService.ResetForTests();
            log.AppendLine($"volumePersist={Mathf.Abs(AudioVolumeService.MusicVolume - 0.42f) < 0.001f && Mathf.Abs(AudioVolumeService.SfxVolume - 0.63f) < 0.001f}");
            Write(log.ToString());

            SessionState.SetBool(KeyArmed, true);
            SessionState.SetInt(KeyPhase, 0);

            if (EditorApplication.isPlaying)
            {
                EditorApplication.ExitPlaymode();
                EditorApplication.delayCall += () =>
                {
                    EditorSceneManager.OpenScene("Assets/Scenes/Adventure_Puzzle.unity");
                    EditorApplication.EnterPlaymode();
                };
                return;
            }

            EditorSceneManager.OpenScene("Assets/Scenes/Adventure_Puzzle.unity");
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(KeyArmed, false)) return;

            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                EditorApplication.delayCall += () => EditorApplication.delayCall += Tick;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                Append("returnedToEditMode=True");
                // Always disarm on leaving Play so the next plain Play is clean.
                SessionState.SetBool(KeyArmed, false);
                SessionState.SetInt(KeyPhase, 0);
            }
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(KeyArmed, false)) return;
            int phase = SessionState.GetInt(KeyPhase, 0);

            try
            {
                switch (phase)
                {
                    case 0:
                        StepPauseAndWin();
                        break;
                    case 1:
                        StepAfterWin();
                        break;
                    case 2:
                        StepAfterRetry();
                        break;
                    case 3:
                        StepAfterLoss();
                        break;
                    case 4:
                        StepAfterQuit();
                        break;
                }
            }
            catch (System.Exception ex)
            {
                Append($"FAIL exception={ex.Message}");
                SessionState.SetBool(KeyArmed, false);
                EditorApplication.ExitPlaymode();
            }
        }

        private static void StepPauseAndWin()
        {
            var host = Object.FindFirstObjectByType<ShellBattleHost>();
            var pause = Object.FindFirstObjectByType<ShellPauseMenu>();
            Append($"host={host != null} pause={pause != null} scene={SceneManager.GetActiveScene().name}");

            if (host == null || pause == null)
            {
                Append("FAIL missing shell objects");
                SessionState.SetBool(KeyArmed, false);
                EditorApplication.ExitPlaymode();
                return;
            }

            pause.Pause();
            bool pauseOk = pause.IsPaused && Mathf.Approximately(Time.timeScale, 0f);
            pause.Resume();
            pauseOk = pauseOk && !pause.IsPaused && Time.timeScale > 0f;
            Append($"pauseOk={pauseOk}");

            SessionState.SetInt(KeyPhase, 1);
            host.ReportWin();
            EditorApplication.delayCall += () => EditorApplication.delayCall += Tick;
        }

        private static void StepAfterWin()
        {
            bool winOk = SceneManager.GetActiveScene().name == ShellScenes.Results
                         && GameFlowManager.Instance.LastBattleWon == true;
            Append($"winToResults={winOk} scene={SceneManager.GetActiveScene().name}");

            SessionState.SetInt(KeyPhase, 2);
            GameFlowManager.Instance.RetryAdventure();
            EditorApplication.delayCall += () => EditorApplication.delayCall += Tick;
        }

        private static void StepAfterRetry()
        {
            var host = Object.FindFirstObjectByType<ShellBattleHost>();
            bool retryOk = SceneManager.GetActiveScene().name == ShellScenes.Battle
                           && host != null
                           && GameFlowManager.Instance.LastBattleWon == null;
            Append($"retryToBattle={retryOk} scene={SceneManager.GetActiveScene().name}");

            if (host == null)
            {
                Append("FAIL no host after retry");
                SessionState.SetBool(KeyArmed, false);
                EditorApplication.ExitPlaymode();
                return;
            }

            SessionState.SetInt(KeyPhase, 3);
            host.ReportLoss();
            EditorApplication.delayCall += () => EditorApplication.delayCall += Tick;
        }

        private static void StepAfterLoss()
        {
            bool lossOk = SceneManager.GetActiveScene().name == ShellScenes.Results
                          && GameFlowManager.Instance.LastBattleWon == false;
            Append($"lossToResults={lossOk} scene={SceneManager.GetActiveScene().name}");

            SessionState.SetInt(KeyPhase, 4);
            GameFlowManager.Instance.ReturnToTitle();
            EditorApplication.delayCall += () => EditorApplication.delayCall += Tick;
        }

        private static void StepAfterQuit()
        {
            bool quitOk = SceneManager.GetActiveScene().name == ShellScenes.Title;
            Append($"quitToTitle={quitOk} scene={SceneManager.GetActiveScene().name}");
            Append("SHELL_SMOKE_DONE");
            SessionState.SetInt(KeyPhase, 5);
            SessionState.SetBool(KeyArmed, false);
            EditorApplication.ExitPlaymode();
        }

        private static void Append(string line)
        {
            string existing = File.Exists(ResultsPath) ? File.ReadAllText(ResultsPath) : "";
            Write(existing + line + "\n");
            Debug.Log($"[ShellFlowSmoke] {line}");
        }

        private static void Write(string contents)
        {
            var dir = Path.GetDirectoryName(ResultsPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(ResultsPath, contents);
        }
    }
}
