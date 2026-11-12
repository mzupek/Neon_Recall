using System.Collections;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Shell.GateHack;
using NeonRecall.Shell;
using NeonRecall.Game.Modes;

namespace NeonRecall.EditorTools
{
    /// <summary>
    /// PlayMode harness: drives GateHack phases, captures Game-view screenshots,
    /// and asserts a single music source. No Inspector steps.
    /// </summary>
    public static class GateHackPhaseCapture
    {
        public const string ResultPath = "/tmp/gatehack_phase_capture.txt";
        public const string ShotDir = "/Users/mzupek/Documents/Agencies/1182/Neon_Recall/Artifacts/GateHackPhases";

        [MenuItem("Neon Recall/Shell/Capture GateHack Phases")]
        public static void RunFromMenu() => Start();

        public static void Start()
        {
            Directory.CreateDirectory(ShotDir);
            File.WriteAllText(ResultPath, "RUNNING\n");
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
            }
            EditorSceneManager.OpenScene("Assets/Scenes/Adventure_Puzzle.unity");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            new GameObject("GateHackPhaseCaptureDriver").AddComponent<Driver>();
        }

        private sealed class Driver : MonoBehaviour
        {
            private void Start() => StartCoroutine(Run());

            private IEnumerator Run()
            {
                var log = new StringBuilder();

                if (GameFlowManager.Instance == null)
                {
                    new GameObject("GameFlowManager").AddComponent<GameFlowManager>();
                }

                float timeout = Time.realtimeSinceStartup + 15f;
                while (GateHackBattleSession.Active == null && Time.realtimeSinceStartup < timeout)
                    yield return null;

                var session = GateHackBattleSession.Active;
                if (session == null)
                {
                    log.AppendLine("FAIL GateHackBattleSession.Active is null");
                    File.WriteAllText(ResultPath, log.ToString());
                    EditorApplication.isPlaying = false;
                    yield break;
                }

                yield return WaitPhase(session, GateHackPhase.VsIntro, 12f);
                yield return Capture("01_vs", session, log);

                yield return WaitPhase(session, GateHackPhase.Watch, 8f);
                yield return Capture("02_watch", session, log);

                yield return WaitPhase(session, GateHackPhase.YourTurn, 8f);
                yield return Capture("03_your_turn", session, log);

                yield return AutoSolveCurrentLock(session);
                yield return WaitPhase(session, GateHackPhase.Hit, 6f);
                yield return Capture("04_hit", session, log);

                yield return WaitPhase(session, GateHackPhase.Watch, 8f);
                yield return Capture("05_lock2_watch", session, log);

                yield return WaitPhase(session, GateHackPhase.YourTurn, 8f);
                session.DebugForceMissOnce();
                yield return WaitPhase(session, GateHackPhase.Miss, 10f);
                yield return Capture("06_miss", session, log);

                timeout = Time.realtimeSinceStartup + 45f;
                while (session != null &&
                       session.Phase != GateHackPhase.Finisher &&
                       session.Phase != GateHackPhase.Results &&
                       session.Phase != GateHackPhase.Defeat &&
                       Time.realtimeSinceStartup < timeout)
                {
                    if (session.Phase == GateHackPhase.YourTurn)
                    {
                        yield return AutoSolveCurrentLock(session);
                    }
                    yield return null;
                }

                if (session != null && session.Phase == GateHackPhase.Finisher)
                {
                    yield return Capture("07_finisher", session, log);
                }

                timeout = Time.realtimeSinceStartup + 12f;
                while (Time.realtimeSinceStartup < timeout)
                {
                    if (SceneManager.GetActiveScene().name == ShellScenes.Results ||
                        (session != null && session.Phase == GateHackPhase.Results))
                    {
                        break;
                    }
                    yield return null;
                }

                yield return new WaitForSecondsRealtime(0.5f);
                yield return Capture("08_results", session, log, allowMissingSession: true);

                log.AppendLine("DONE");
                File.WriteAllText(ResultPath, log.ToString());
                Debug.Log("[GateHackPhaseCapture]\n" + log);
                EditorApplication.isPlaying = false;
            }

            private static IEnumerator AutoSolveCurrentLock(GateHackBattleSession session)
            {
                float timeout = Time.realtimeSinceStartup + 8f;
                while (session != null && session.Phase == GateHackPhase.YourTurn && Time.realtimeSinceStartup < timeout)
                {
                    session.DebugPressExpected();
                    yield return new WaitForSeconds(0.05f);
                }
            }

            private static IEnumerator WaitPhase(GateHackBattleSession session, GateHackPhase phase, float seconds)
            {
                float timeout = Time.realtimeSinceStartup + seconds;
                while (session != null && session.Phase != phase && Time.realtimeSinceStartup < timeout)
                    yield return null;
            }

            private IEnumerator Capture(string name, GateHackBattleSession session, StringBuilder log, bool allowMissingSession = false)
            {
                yield return new WaitForEndOfFrame();
                string path = Path.Combine(ShotDir, name + ".png");
                ScreenCapture.CaptureScreenshot(path);
                yield return null;
                yield return new WaitForSecondsRealtime(0.2f);

                int music = ShellMusicService.Ensure().CountPlayingMusicSources();
                string musicDesc = ShellMusicService.Ensure().DescribePlayingMusic();
                var player = FindFirstObjectByType<StoryboardPlayer>();
                bool heroOk = player != null && player.HeroImage != null && player.HeroImage.isActiveAndEnabled && player.HeroImage.sprite != null;
                bool droneOk = player != null && player.DroneImage != null && player.DroneImage.isActiveAndEnabled && player.DroneImage.sprite != null;

                string phaseLabel = session != null ? session.Phase.ToString() : SceneManager.GetActiveScene().name;
                log.AppendLine($"SHOT {name} phase={phaseLabel} musicCount={music} music={musicDesc} hero={heroOk} drone={droneOk} file={path}");
                if (music > 1) log.AppendLine($"WARN multiple music sources at {name}");

                bool expectFighters = !allowMissingSession &&
                    (name.StartsWith("01") || name.StartsWith("02") || name.StartsWith("03") ||
                     name.StartsWith("04") || name.StartsWith("05") || name.StartsWith("06") ||
                     name.StartsWith("07"));
                if (expectFighters && (!heroOk || !droneOk))
                {
                    log.AppendLine($"WARN missing fighters at {name}");
                }
            }
        }
    }
}
