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
    /// Title → Battle → Results (win) → Title → Battle → Results (loss).
    /// Writes console errors/warnings collected during the run.
    /// </summary>
    public static class ResultsConsolePlaythrough
    {
        private const string ArmedKey = "NeonRecall.ResultsConsole.Armed";
        private const string PhaseKey = "NeonRecall.ResultsConsole.Phase";
        private const string OutDir = "Artifacts/ResultsScreen";
        private const string LogPath = OutDir + "/console_playthrough.txt";

        private static readonly List<string> _errors = new List<string>();
        private static readonly List<string> _warnings = new List<string>();
        private static double _phaseStart;
        private static bool _subscribed;

        [InitializeOnLoadMethod]
        private static void Boot()
        {
            // Do not clear Armed on domain reload — EnteredEditMode / Finish disarm.
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            if (EditorApplication.isPlaying && SessionState.GetBool(ArmedKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("Neon Recall/Shell/Results Console Playthrough")]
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

            // 0: Title → start adventure battle
            if (phase == 0 && elapsed > 0.5f)
            {
                GameFlowManager.Instance.StartNewGame();
                // StartNewGame may go Backstory; force puzzle for speed if needed.
                Advance(1);
                return;
            }

            // 1: Wait until battle or push puzzle
            if (phase == 1)
            {
                if (scene == ShellScenes.Battle)
                {
                    Advance(2);
                    return;
                }
                if (scene == ShellScenes.Backstory || scene == "Backstory")
                {
                    // Skip ahead to battle
                    GameStateService.Instance.GoBattle(fade: false);
                    return;
                }
                if (elapsed > 8f)
                {
                    GameStateService.Instance.GoBattle(fade: false);
                    return;
                }
                if (elapsed > 20f) { Finish("timeout enter battle"); return; }
                return;
            }

            // 2: Win path
            if (phase == 2 && elapsed > 1f)
            {
                var host = Object.FindFirstObjectByType<ShellBattleHost>();
                if (host != null) host.ReportWin();
                else
                {
                    GameFlowManager.Instance.PrepareResultsState(true, 100, 100);
                    GameFlowManager.Instance.CompleteEncounter(true);
                }
                if (scene != ShellScenes.Results)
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
                    GameStateService.Instance?.GoTitle(fade: false);
                    Advance(4);
                    return;
                }
                if (elapsed > 20f) { Finish("timeout win results"); return; }
                return;
            }

            // 4: back to battle for loss
            if (phase == 4)
            {
                if (scene != ShellScenes.Title && elapsed > 1f)
                    GameStateService.Instance?.GoTitle(fade: false);
                if (scene == ShellScenes.Title && elapsed > 0.8f)
                {
                    GameStateService.Instance.GoBattle(fade: false);
                    Advance(5);
                    return;
                }
                if (elapsed > 15f) { Finish("timeout return title"); return; }
                return;
            }

            if (phase == 5 && scene == ShellScenes.Battle && elapsed > 1f)
            {
                var host = Object.FindFirstObjectByType<ShellBattleHost>();
                if (host != null) host.ReportLoss();
                else
                {
                    GameFlowManager.Instance.PrepareResultsState(false, 0, 40);
                    GameFlowManager.Instance.CompleteEncounter(false);
                }
                if (scene != ShellScenes.Results)
                {
                    GameFlowManager.Instance.PrepareResultsState(false, 0, 40);
                    GameStateService.Instance?.GoResults(fade: false);
                }
                Advance(6);
                return;
            }

            if (phase == 6)
            {
                if (scene != ShellScenes.Results && elapsed > 1.5f)
                {
                    GameFlowManager.Instance.PrepareResultsState(false, 0, 40);
                    GameStateService.Instance?.GoResults(fade: false);
                }
                if (scene == ShellScenes.Results && elapsed > 1f)
                {
                    Finish("ok");
                    return;
                }
                if (elapsed > 20f) { Finish("timeout loss results"); return; }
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
            Debug.Log("[ResultsConsolePlaythrough] " + status + " err=" + _errors.Count + " warn=" + _warnings.Count);
        }
    }
}
