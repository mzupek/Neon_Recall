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
    /// Short Title → VS card recording smoke test (~5s) for Unity Recorder audio+video.
    /// </summary>
    public static class PlaythroughRecorderVerify
    {
        const string ArmedKey = "NeonRecall.PlaythroughRecorderVerify.Armed";
        const string PhaseKey = "NeonRecall.PlaythroughRecorderVerify.Phase";
        const string LogPath = "Artifacts/Recorder/verify.txt";
        const string OutMarker = "Artifacts/Recorder/last_output.txt";

        static RecorderController _controller;
        static MovieRecorderSettings _movie;
        static double _phaseStart;
        static double _recordStart;
        static bool _subscribed;
        static int _errors;

        [InitializeOnLoadMethod]
        static void Boot()
        {
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            if (EditorApplication.isPlaying && SessionState.GetBool(ArmedKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("Neon Recall/Recording/Verify 5s Title→VS", false, 60)]
        public static void Run()
        {
            Directory.CreateDirectory("Artifacts/Recorder");
            Directory.CreateDirectory("Recordings");
            File.WriteAllText(LogPath, "ARMED\n");
            SessionState.SetBool(ArmedKey, true);
            SessionState.SetInt(PhaseKey, 0);
            PlaythroughRecorderSetup.EnsureAssets();
            PlaythroughRecorderSetup.ApplyPresetToGlobal();
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += Enter;
                return;
            }
            Enter();
        }

        static void Enter()
        {
            SessionState.SetBool(ArmedKey, true);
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
                _errors++;
        }

        static void Tick()
        {
            if (!SessionState.GetBool(ArmedKey, false) || !EditorApplication.isPlaying)
            {
                EditorApplication.update -= Tick;
                return;
            }

            int phase = SessionState.GetInt(PhaseKey, 0);
            float elapsed = (float)(EditorApplication.timeSinceStartup - _phaseStart);
            string scene = SceneManager.GetActiveScene().name;

            // Phase 0: start recorder + click Start
            if (phase == 0 && elapsed > 0.6f)
            {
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

            // Phase 1: wait for Battle / VS card, then hold ~5s from record start
            if (phase == 1)
            {
                if (scene == ShellScenes.Backstory || scene == "Backstory")
                {
                    GameStateService.Instance.GoBattle(fade: false);
                }
                else if (scene != ShellScenes.Battle && elapsed > 6f)
                {
                    GameStateService.Instance.GoBattle(fade: false);
                }

                bool vsUp = false;
                var board = Object.FindFirstObjectByType<StoryboardPlayer>();
                if (board != null && board.VersusCardActive)
                    vsUp = true;

                double recorded = EditorApplication.timeSinceStartup - _recordStart;
                bool longEnough = recorded >= 5.0;
                bool timeout = elapsed > 18f;

                if ((vsUp && longEnough) || (longEnough && scene == ShellScenes.Battle && recorded >= 5.0) || timeout)
                {
                    StopRecorder();
                    Advance(2);
                    EditorApplication.isPlaying = false;
                }
            }
        }

        static void StartRecorder()
        {
            var controllerSettings = PlaythroughRecorderSetup.BuildControllerSettings();
            // Use a fixed test filename so we can find the MP4 easily.
            foreach (var rec in controllerSettings.RecorderSettings)
            {
                if (rec is MovieRecorderSettings movie && movie.Enabled)
                {
                    movie.OutputFile = Path.Combine(
                        Directory.GetParent(Application.dataPath)!.FullName,
                        "Recordings",
                        "NeonRecall_VerifyTest");
                    _movie = movie;
                }
                else if (rec is MovieRecorderSettings disabled)
                {
                    disabled.Enabled = false;
                }
            }

            _controller = new RecorderController(controllerSettings);
            _controller.PrepareRecording();
            _controller.StartRecording();
            _recordStart = EditorApplication.timeSinceStartup;
            File.AppendAllText(LogPath, "RECORD_START\n");
            Debug.Log("[PlaythroughRecorderVerify] Recording started → Recordings/NeonRecall_VerifyTest.mp4");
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
            var projectRoot = Directory.GetParent(Application.dataPath)!.FullName;
            var recordings = Path.Combine(projectRoot, "Recordings");
            var candidates = Directory.Exists(recordings)
                ? Directory.GetFiles(recordings, "NeonRecall_VerifyTest*.mp4")
                    .Concat(Directory.GetFiles(recordings, "NeonRecall_VerifyTest.mp4"))
                    .Distinct()
                    .ToArray()
                : System.Array.Empty<string>();

            // Recorder may append extension or take number — also scan recent mp4s
            if (candidates.Length == 0 && Directory.Exists(recordings))
            {
                candidates = Directory.GetFiles(recordings, "*.mp4")
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .Take(3)
                    .ToArray();
            }

            using (var sw = new StreamWriter(LogPath, append: true))
            {
                sw.WriteLine($"ERRORS={_errors}");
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

                bool nontrivial = info.Length > 50_000;
                sw.WriteLine(nontrivial ? "RESULT=OK nontrivial" : "RESULT=WARN small");
                Debug.Log($"[PlaythroughRecorderVerify] MP4={path} size={info.Length} errors={_errors}");
            }
        }

        static void Advance(int phase)
        {
            SessionState.SetInt(PhaseKey, phase);
            _phaseStart = EditorApplication.timeSinceStartup;
        }
    }
}
