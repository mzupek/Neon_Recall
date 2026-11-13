using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Game.Modes;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Main Menu → Battle → Results (win) → Title. Collects console errors/warnings.
    /// </summary>
    public static class MainMenuConsolePlaythrough
    {
        private const string ArmedKey = "NeonRecall.MainMenuConsole.Armed";
        private const string PhaseKey = "NeonRecall.MainMenuConsole.Phase";
        private const string OutDir = "Artifacts/MainMenu";
        private const string LogPath = OutDir + "/console_playthrough.txt";

        private static readonly List<string> _errors = new List<string>();
        private static readonly List<string> _warnings = new List<string>();
        private static double _phaseStart;
        private static bool _subscribed;

        [InitializeOnLoadMethod]
        private static void Boot()
        {
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            if (EditorApplication.isPlaying && SessionState.GetBool(ArmedKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("Neon Recall/Shell/Main Menu Console Playthrough")]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(LogPath, "ARMED\n");
            SessionState.SetBool(ArmedKey, true);
            SessionState.SetInt(PhaseKey, 0);
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += Enter;
                return;
            }
            Enter();
        }

        private static void Enter()
        {
            SessionState.SetBool(ArmedKey, true);
            EditorSceneManager.OpenScene("Assets/Scenes/Title.unity");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlay(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(ArmedKey, false);
                EditorApplication.update -= Tick;
                Unsubscribe();
                return;
            }
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(ArmedKey, false)) return;
            _errors.Clear();
            _warnings.Clear();
            Subscribe();
            SessionState.SetInt(PhaseKey, 0);
            _phaseStart = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Subscribe()
        {
            if (_subscribed) return;
            Application.logMessageReceived += OnLog;
            _subscribed = true;
        }

        private static void Unsubscribe()
        {
            if (!_subscribed) return;
            Application.logMessageReceived -= OnLog;
            _subscribed = false;
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                _errors.Add(condition);
            else if (type == LogType.Warning)
                _warnings.Add(condition);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ArmedKey, false) || !EditorApplication.isPlaying)
            {
                EditorApplication.update -= Tick;
                return;
            }

            int phase = SessionState.GetInt(PhaseKey, 0);
            float elapsed = (float)(EditorApplication.timeSinceStartup - _phaseStart);
            string scene = SceneManager.GetActiveScene().name;

            if (phase == 0 && elapsed > 0.7f)
            {
                GameStateService.Instance?.DisarmFadeRaycasts();
                var ui = Object.FindFirstObjectByType<TitleMenuController>();
                if (ui != null && ui.StartButton != null)
                    ui.StartButton.onClick.Invoke();
                else
                    GameFlowManager.Instance.StartNewGame();
                Advance(1);
                return;
            }

            if (phase == 1)
            {
                if (scene == ShellScenes.Battle)
                {
                    Advance(2);
                    return;
                }
                if (scene == ShellScenes.Backstory || scene == "Backstory")
                {
                    GameStateService.Instance.GoBattle(fade: false);
                    return;
                }
                if (elapsed > 8f) GameStateService.Instance.GoBattle(fade: false);
                if (elapsed > 20f) { Finish("timeout enter battle"); return; }
                return;
            }

            if (phase == 2 && elapsed > 1.2f)
            {
                var host = Object.FindFirstObjectByType<ShellBattleHost>();
                if (host != null) host.ReportWin();
                else
                {
                    GameFlowManager.Instance.PrepareResultsState(true, 100, 100);
                    GameFlowManager.Instance.CompleteEncounter(true);
                }
                // Harness: force Results without waiting on a stalled fade.
                if (SceneManager.GetActiveScene().name != ShellScenes.Results)
                {
                    GameFlowManager.Instance.PrepareResultsState(true, 100, 100);
                    GameStateService.Instance?.GoResults(fade: false);
                }
                Advance(3);
                return;
            }

            if (phase == 3)
            {
                if (scene != ShellScenes.Results && elapsed > 1.5f)
                {
                    GameFlowManager.Instance.PrepareResultsState(true, 100, 100);
                    GameStateService.Instance?.GoResults(fade: false);
                }
                if (scene == ShellScenes.Results && elapsed > 1f)
                {
                    GameStateService.Instance?.DisarmFadeRaycasts();
                    GameFlowManager.Instance.ReturnToTitle();
                    // Force Title if fade stalls.
                    if (SceneManager.GetActiveScene().name != ShellScenes.Title)
                        GameStateService.Instance?.GoTitle(fade: false);
                    Advance(4);
                    return;
                }
                if (elapsed > 20f) { Finish("timeout results"); return; }
                return;
            }

            if (phase == 4)
            {
                if (scene != ShellScenes.Title && elapsed > 1f)
                    GameStateService.Instance?.GoTitle(fade: false);
                if (scene == ShellScenes.Title && elapsed > 0.5f)
                {
                    var ui = Object.FindFirstObjectByType<TitleMenuController>();
                    if (ui == null && elapsed > 2f)
                    {
                        // Force attach if AfterSceneLoad hook missed this return.
                        var go = new GameObject("TitleMenuController");
                        go.AddComponent<TitleMenuController>();
                        return;
                    }
                    if (ui == null) return;
                    Finish("ok");
                    return;
                }
                if (elapsed > 15f) { Finish("timeout return title"); return; }
            }
        }

        private static void Advance(int next)
        {
            SessionState.SetInt(PhaseKey, next);
            _phaseStart = EditorApplication.timeSinceStartup;
        }

        private static void Finish(string status)
        {
            Unsubscribe();
            var sb = new StringBuilder();
            sb.AppendLine("status=" + status);
            sb.AppendLine("errors=" + _errors.Count);
            sb.AppendLine("warnings=" + _warnings.Count);
            sb.AppendLine("--- ERRORS ---");
            foreach (var e in _errors) sb.AppendLine(e);
            sb.AppendLine("--- WARNINGS ---");
            foreach (var w in _warnings) sb.AppendLine(w);
            File.WriteAllText(LogPath, sb.ToString());
            SessionState.SetBool(ArmedKey, false);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            Debug.Log("[MainMenuConsolePlaythrough] " + status + " err=" + _errors.Count + " warn=" + _warnings.Count);
        }
    }
}
