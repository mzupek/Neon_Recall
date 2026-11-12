using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Game.Modes;

namespace NeonRecall.Shell.GateHack
{
    /// <summary>
    /// Runtime auto-playthrough + screenshot harness for GateHack.
    /// Armed by creating the empty file /tmp/gatehack_arm before PlayMode.
    /// </summary>
    public class GateHackAutoPlaythrough : MonoBehaviour
    {
        public const string ArmFile = "/tmp/gatehack_arm";
        public const string ResultPath = "/tmp/gatehack_phase_capture.txt";
        public const string ShotDir = "/Users/mzupek/Documents/Agencies/1182/Neon_Recall/Artifacts/GateHackPhases";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeArm()
        {
            // Never auto-drive a normal Play session. Editor-only + explicit opt-in + arm file.
#if !UNITY_EDITOR
            return;
#else
            if (!Application.isPlaying) return;
            if (SceneManager.GetActiveScene().name != ShellScenes.Battle) return;
            // Opt-in EditorPrefs (default false) AND /tmp/gatehack_arm must both be set.
            if (!UnityEditor.EditorPrefs.GetBool("NeonRecall.GateHackAutoPlay_OptIn", false)) return;
            if (!File.Exists(ArmFile)) return;
            try { File.Delete(ArmFile); } catch { /* ignore */ }

            var go = new GameObject("GateHackAutoPlaythrough");
            DontDestroyOnLoad(go);
            go.AddComponent<GateHackAutoPlaythrough>();
            Debug.LogWarning("[GateHackAutoPlaythrough] ARMED — auto-solving GateHack (opt-in). Delete arm file / disable EditorPrefs to stop.");
#endif
        }

        private void Start() => StartCoroutine(Run());

        private IEnumerator Run()
        {
            Directory.CreateDirectory(ShotDir);
            var log = new StringBuilder();
            log.AppendLine("RUNNING");
            File.WriteAllText(ResultPath, log.ToString());

            if (GameFlowManager.Instance == null)
            {
                new GameObject("GameFlowManager").AddComponent<GameFlowManager>();
            }

            float timeout = Time.realtimeSinceStartup + 20f;
            while (GateHackBattleSession.Active == null && Time.realtimeSinceStartup < timeout)
                yield return null;

            var session = GateHackBattleSession.Active;
            if (session == null)
            {
                log.AppendLine("FAIL no session");
                File.WriteAllText(ResultPath, log.ToString());
                yield break;
            }

            yield return WaitAndShot(session, GateHackPhase.VsIntro, "01_vs", log, 15f);
            yield return WaitAndShot(session, GateHackPhase.Watch, "02_watch", log, 10f);
            yield return WaitAndShot(session, GateHackPhase.YourTurn, "03_your_turn", log, 10f);

            yield return Solve(session);
            yield return WaitAndShot(session, GateHackPhase.Hit, "04_hit", log, 8f);

            yield return WaitAndShot(session, GateHackPhase.Watch, "05_lock2_watch", log, 10f);
            yield return WaitPhase(session, GateHackPhase.YourTurn, 10f);
            session.DebugForceMissOnce();
            yield return WaitAndShot(session, GateHackPhase.Miss, "06_miss", log, 10f);

            timeout = Time.realtimeSinceStartup + 60f;
            while (session != null &&
                   session.Phase != GateHackPhase.Finisher &&
                   session.Phase != GateHackPhase.Results &&
                   session.Phase != GateHackPhase.Defeat &&
                   Time.realtimeSinceStartup < timeout)
            {
                if (session.Phase == GateHackPhase.YourTurn)
                    yield return Solve(session);
                yield return null;
            }

            if (session != null && session.Phase == GateHackPhase.Finisher)
                yield return Shot("07_finisher", session, log);

            timeout = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < timeout)
            {
                if (SceneManager.GetActiveScene().name == ShellScenes.Results ||
                    (session != null && session.Phase == GateHackPhase.Results))
                    break;
                yield return null;
            }

            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("08_results", session, log);

            log.AppendLine("DONE");
            File.WriteAllText(ResultPath, log.ToString());
            Debug.Log("[GateHackAutoPlaythrough]\n" + log);
            File.WriteAllText("/tmp/gatehack_arm_done", "1");
        }

        private static IEnumerator Solve(GateHackBattleSession session)
        {
            float timeout = Time.realtimeSinceStartup + 8f;
            while (session != null && session.Phase == GateHackPhase.YourTurn && Time.realtimeSinceStartup < timeout)
            {
                session.DebugPressExpected();
                yield return new WaitForSecondsRealtime(0.05f);
            }
        }

        private static IEnumerator WaitPhase(GateHackBattleSession session, GateHackPhase phase, float seconds)
        {
            float timeout = Time.realtimeSinceStartup + seconds;
            while (session != null && session.Phase != phase && Time.realtimeSinceStartup < timeout)
                yield return null;
            if (session != null && session.Phase != phase)
            {
                Debug.LogWarning($"[GateHackAutoPlaythrough] timeout waiting for {phase}, have {session.Phase}");
            }
        }

        private IEnumerator WaitAndShot(GateHackBattleSession session, GateHackPhase phase, string name, StringBuilder log, float seconds)
        {
            yield return WaitPhase(session, phase, seconds);
            yield return Shot(name, session, log);
        }

        private IEnumerator Shot(string name, GateHackBattleSession session, StringBuilder log)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(ShotDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(0.25f);

            int music = ShellMusicService.Ensure().CountPlayingMusicSources();
            string musicDesc = ShellMusicService.Ensure().DescribePlayingMusic();
            var player = FindFirstObjectByType<StoryboardPlayer>();
            bool heroOk = player != null && player.HeroImage != null && player.HeroImage.isActiveAndEnabled && player.HeroImage.sprite != null;
            bool droneOk = player != null && player.DroneImage != null && player.DroneImage.isActiveAndEnabled && player.DroneImage.sprite != null;
            string phase = session != null ? session.Phase.ToString() : SceneManager.GetActiveScene().name;
            log.AppendLine($"SHOT {name} phase={phase} musicCount={music} music={musicDesc} hero={heroOk} drone={droneOk} file={path}");
            if (music > 1) log.AppendLine("WARN multi-music " + name);
            if (!name.StartsWith("08") && (!heroOk || !droneOk)) log.AppendLine("WARN missing fighters " + name);
            File.WriteAllText(ResultPath, log.ToString());
        }
    }
}
