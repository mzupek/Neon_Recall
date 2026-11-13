using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;
using NeonRecall.Shell.GateHack;
using NeonRecall.Game.Modes;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Title → Battle → Results recording soak (≥90s) for Unity Recorder audio+video.
    /// </summary>
    public static class PlaythroughRecorderVerify
    {
        const string ArmedKey = "NeonRecall.PlaythroughRecorderVerify.Armed";
        const string PhaseKey = "NeonRecall.PlaythroughRecorderVerify.Phase";
        const string RecordStartKey = "NeonRecall.PlaythroughRecorderVerify.RecordStart";
        const string LogPath = "Artifacts/Recorder/verify.txt";
        const string OutMarker = "Artifacts/Recorder/last_output.txt";
        const string OutputStem = "NeonRecall_LongVerify";
        const double MinRecordSeconds = 90.0;

        static RecorderController _controller;
        static MovieRecorderSettings _movie;
        static double _phaseStart;
        static double _recordStart;
        static bool _subscribed;
        static int _errors;
        static int _encodeErrors;
        static bool _sawBattle;
        static bool _sawResults;

        static string AutoArmFlag => Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Artifacts/Recorder/auto_arm_90s.flag");
        static string StopFlagPath => Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Artifacts/Recorder/stop.flag");

        [InitializeOnLoadMethod]
        static void Boot()
        {
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            EditorApplication.update -= WatchAutoArmFlag;
            EditorApplication.update += WatchAutoArmFlag;
            if (EditorApplication.isPlaying && SessionState.GetBool(ArmedKey, false))
            {
                // Domain reload mid-run: restore record clock and keep ticking.
                if (double.TryParse(SessionState.GetString(RecordStartKey, "0"), out var restored))
                    _recordStart = restored;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        /// <summary>
        /// Agent-friendly arming: drop auto_arm_90s.flag and the editor enters Play on Title.
        /// Polled on EditorApplication.update so MCP can arm without calling isPlaying directly.
        /// </summary>
        static void WatchAutoArmFlag()
        {
            if (File.Exists(StopFlagPath) && EditorApplication.isPlaying)
            {
                try { File.Delete(StopFlagPath); } catch { /* ignore */ }
                SessionState.SetBool(ArmedKey, false);
                Debug.Log("[PlaythroughRecorderVerify] Stop flag — exiting Play Mode.");
                EditorApplication.delayCall += () => { EditorApplication.isPlaying = false; };
                return;
            }

            if (!File.Exists(AutoArmFlag)) return;
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SessionState.GetBool(ArmedKey, false)) return;
            try { File.Delete(AutoArmFlag); } catch { /* ignore */ }
            Debug.Log("[PlaythroughRecorderVerify] Auto-arm flag detected — starting 90s verify.");
            // Cannot toggle Play Mode from EditorApplication.update; defer via delayCall.
            EditorApplication.delayCall += Run;
        }

        [MenuItem("Neon Recall/Recording/Verify 90s Title→Battle→Results", false, 60)]
        public static void Run()
        {
            Directory.CreateDirectory("Artifacts/Recorder");
            PlaythroughRecorderSetup.EnsureRecordingsFolder();
            File.WriteAllText(LogPath, "ARMED\n");
            SessionState.SetBool(ArmedKey, true);
            SessionState.SetInt(PhaseKey, 0);
            PlaythroughRecorderSetup.EnsureAssets();
            PlaythroughRecorderSetup.ApplyPresetToGlobal();
            // Defer Game View sizing + Play Mode enter (both unsafe mid-update).
            EditorApplication.delayCall += () =>
            {
                try
                {
                    PlaythroughRecorderSetup.ForceGameViewSize(
                        PlaythroughRecorderSetup.DesktopWidth,
                        PlaythroughRecorderSetup.DesktopHeight);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[PlaythroughRecorderVerify] ForceGameViewSize: " + e.Message);
                    File.AppendAllText(LogPath, "FORCE_GV_WARN=" + e.Message + "\n");
                }

                if (EditorApplication.isPlaying)
                {
                    EditorApplication.isPlaying = false;
                    EditorApplication.delayCall += Enter;
                }
                else
                {
                    Enter();
                }
            };
        }

        static void Enter()
        {
            SessionState.SetBool(ArmedKey, true);
            if (SceneManager.GetActiveScene().path != "Assets/Scenes/Title.unity")
                EditorSceneManager.OpenScene("Assets/Scenes/Title.unity");
            EditorApplication.isPlaying = true;
        }

        static void OnPlay(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                if (SessionState.GetBool(ArmedKey, false))
                    FinishEditMode();
                SessionState.SetBool(ArmedKey, false);
                EditorApplication.update -= Tick;
                Unsubscribe();
                _controller = null;
                _movie = null;
                return;
            }
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(ArmedKey, false)) return;
            _errors = 0;
            _encodeErrors = 0;
            _sawBattle = false;
            _sawResults = false;
            Subscribe();
            SessionState.SetInt(PhaseKey, 0);
            _phaseStart = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void Subscribe()
        {
            if (_subscribed) return;
            Application.logMessageReceived += OnLog;
            _subscribed = true;
        }

        static void Unsubscribe()
        {
            if (!_subscribed) return;
            Application.logMessageReceived -= OnLog;
            _subscribed = false;
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _errors++;
                if (condition.Contains("Unable to encode") ||
                    condition.Contains("appendPixelBuffer") ||
                    condition.Contains("Cannot create file") ||
                    condition.Contains("Failed to add video") ||
                    condition.Contains("Failed to produce encoded"))
                {
                    _encodeErrors++;
                }
            }
        }

        static void Tick()
        {
            if (!SessionState.GetBool(ArmedKey, false) || !EditorApplication.isPlaying)
            {
                EditorApplication.update -= Tick;
                return;
            }

            if (File.Exists(StopFlagPath))
            {
                try { File.Delete(StopFlagPath); } catch { /* ignore */ }
                File.AppendAllText(LogPath, "STOP_FLAG\n");
                StopAndExit();
                return;
            }

            int phase = SessionState.GetInt(PhaseKey, 0);
            float elapsed = (float)(EditorApplication.timeSinceStartup - _phaseStart);
            string scene = SceneManager.GetActiveScene().name;
            if (_recordStart <= 0 &&
                double.TryParse(SessionState.GetString(RecordStartKey, "0"), out var restoredStart))
                _recordStart = restoredStart;
            double recorded = _recordStart > 0
                ? EditorApplication.timeSinceStartup - _recordStart
                : 0;

            if (scene == ShellScenes.Battle) _sawBattle = true;
            if (scene == ShellScenes.Results) _sawResults = true;

            // Phase 0: start recorder + click Start
            if (phase == 0 && elapsed > 0.8f)
            {
                PlaythroughRecorderSetup.ForceGameViewSize(
                    PlaythroughRecorderSetup.DesktopWidth,
                    PlaythroughRecorderSetup.DesktopHeight);
                StartRecorder();
                GameStateService.Instance?.DisarmFadeRaycasts();
                var ui = Object.FindFirstObjectByType<TitleMenuController>();
                if (ui != null && ui.StartButton != null)
                    ui.StartButton.onClick.Invoke();
                else
                    GameFlowManager.Instance.StartNewGame();
                Advance(1);
                return;
            }

            // Phase 1: reach Battle (skip backstory if needed), soak VS / intro
            if (phase == 1)
            {
                if (scene == ShellScenes.Backstory || scene == "Backstory")
                    GameStateService.Instance.GoBattle(fade: false);
                else if (scene != ShellScenes.Battle && elapsed > 6f)
                    GameStateService.Instance.GoBattle(fade: false);

                if (scene == ShellScenes.Battle && recorded >= 25.0)
                {
                    Advance(2);
                    return;
                }
                if (elapsed > 45f && scene == ShellScenes.Battle)
                {
                    Advance(2);
                    return;
                }
                if (elapsed > 60f)
                {
                    // Force battle then continue
                    GameStateService.Instance.GoBattle(fade: false);
                    Advance(2);
                }
                return;
            }

            // Phase 2: win → Results
            if (phase == 2)
            {
                if (scene != ShellScenes.Results)
                {
                    var host = Object.FindFirstObjectByType<ShellBattleHost>();
                    if (host != null) host.ReportWin();
                    GameFlowManager.Instance.PrepareResultsState(true, 100, 100);
                    GameFlowManager.Instance.CompleteEncounter(true);
                    if (SceneManager.GetActiveScene().name != ShellScenes.Results)
                        GameStateService.Instance?.GoResults(fade: false);
                }
                if (scene == ShellScenes.Results && recorded >= MinRecordSeconds)
                {
                    StopAndExit();
                    return;
                }
                // Hold on Results until 90s of recording
                if (scene == ShellScenes.Results && recorded < MinRecordSeconds)
                    return;
                if (elapsed > 40f)
                {
                    GameStateService.Instance?.GoResults(fade: false);
                }
                if (recorded >= MinRecordSeconds + 15.0)
                    StopAndExit();
            }
        }

        static void StartRecorder()
        {
            var controllerSettings = PlaythroughRecorderSetup.BuildControllerSettings();
            foreach (var rec in controllerSettings.RecorderSettings)
            {
                if (rec is MovieRecorderSettings movie)
                {
                    if (movie.Enabled)
                    {
                        movie.OutputFile = Path.Combine(
                            PlaythroughRecorderSetup.GetRecordingsFolder(),
                            OutputStem).Replace('\\', '/');
                        _movie = movie;
                    }
                    else
                    {
                        movie.Enabled = false;
                    }
                }
            }

            _controller = new RecorderController(controllerSettings);
            _controller.PrepareRecording();
            _controller.StartRecording();
            _recordStart = EditorApplication.timeSinceStartup;
            SessionState.SetString(RecordStartKey, _recordStart.ToString("R"));
            File.AppendAllText(LogPath, $"RECORD_START path={_movie?.OutputFile}\n");
            Debug.Log($"[PlaythroughRecorderVerify] Recording started → {_movie?.OutputFile}.mp4");
        }

        static void StopAndExit()
        {
            StopRecorder();
            Advance(3);
            EditorApplication.isPlaying = false;
        }

        static void StopRecorder()
        {
            if (_controller != null && _controller.IsRecording())
                _controller.StopRecording();
            File.AppendAllText(LogPath, "RECORD_STOP\n");
            Debug.Log("[PlaythroughRecorderVerify] Recording stopped.");
        }

        static void FinishEditMode()
        {
            var recordings = PlaythroughRecorderSetup.GetRecordingsFolder();
            var candidates = Directory.Exists(recordings)
                ? Directory.GetFiles(recordings, OutputStem + "*.mp4")
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .ToArray()
                : System.Array.Empty<string>();

            using (var sw = new StreamWriter(LogPath, append: true))
            {
                sw.WriteLine($"ERRORS={_errors}");
                sw.WriteLine($"ENCODE_ERRORS={_encodeErrors}");
                sw.WriteLine($"SAW_BATTLE={_sawBattle}");
                sw.WriteLine($"SAW_RESULTS={_sawResults}");
                if (candidates.Length == 0)
                {
                    sw.WriteLine("RESULT=FAIL no mp4");
                    File.WriteAllText(OutMarker, "");
                    Debug.LogError("[PlaythroughRecorderVerify] No MP4 found in Recordings/");
                    return;
                }

                var path = candidates[0];
                var info = new FileInfo(path);
                sw.WriteLine($"FILE={path}");
                sw.WriteLine($"SIZE={info.Length}");
                File.WriteAllText(OutMarker, path);

                bool ok = info.Length > 500_000 && _encodeErrors == 0 && _sawBattle && _sawResults;
                sw.WriteLine(ok ? "RESULT=OK" : "RESULT=WARN");
                Debug.Log($"[PlaythroughRecorderVerify] MP4={path} size={info.Length} encodeErr={_encodeErrors} battle={_sawBattle} results={_sawResults}");
            }
        }

        static void Advance(int phase)
        {
            SessionState.SetInt(PhaseKey, phase);
            _phaseStart = EditorApplication.timeSinceStartup;
        }
    }
}
