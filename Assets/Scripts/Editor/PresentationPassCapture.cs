using System.Collections;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using NeonRecall.Game.Modes;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;

namespace NeonRecall.Editor
{
    /// <summary>
    /// PlayMode presentation capture + automated pad solve for agents.
    /// Menu: Neon Recall / Shell / Capture Presentation Pass
    /// </summary>
    public static class PresentationPassCapture
    {
        public const string OutDir = "Artifacts/PresentationPass";
        private const string ArmedKey = "NeonRecall.PresentationPass.Armed";
        private const string ReenterKey = "NeonRecall.PresentationPass.Reenter";
        private static int _attachFrames;

        [InitializeOnLoadMethod]
        private static void Bootstrap()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("Neon Recall/Shell/Capture Presentation Pass")]
        public static void Run()
        {
            SessionState.SetBool(ArmedKey, true);
            _attachFrames = 0;

            if (EditorApplication.isPlaying)
            {
                SessionState.SetBool(ReenterKey, true);
                Debug.Log("[PresentationPassCapture] Stopping PlayMode before re-entry…");
                EditorApplication.isPlaying = false;
                return;
            }

            EnterPlayForCapture();
        }

        /// <summary>Attach runner into an already-running PlayMode session (MCP / agents).</summary>
        public static void AttachRunnerNow()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[PresentationPassCapture] AttachRunnerNow requires PlayMode");
                return;
            }

            if (Object.FindFirstObjectByType<PresentationPassRunner>() != null)
            {
                Debug.Log("[PresentationPassCapture] Runner already present");
                return;
            }

            var go = new GameObject("PresentationPassRunner");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<PresentationPassRunner>();
            SessionState.SetBool(ArmedKey, false);
            Debug.Log("[PresentationPassCapture] Runner attached (now)");
        }

        private static void EnterPlayForCapture()
        {
            SessionState.SetBool(ReenterKey, false);
            SessionState.SetBool(ArmedKey, true);
            _attachFrames = 0;
            EditorSceneManager.OpenScene("Assets/Scenes/Adventure_Puzzle.unity");
            Debug.Log("[PresentationPassCapture] Entering PlayMode…");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ReenterKey, false))
            {
                SessionState.SetBool(ReenterKey, false);
                EditorApplication.delayCall += EnterPlayForCapture;
                return;
            }

            if (change != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(ArmedKey, false)) return;

            // Survive domain reload: poll a few frames then attach.
            EditorApplication.update -= PollAttachRunner;
            EditorApplication.update += PollAttachRunner;
        }

        private static void PollAttachRunner()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorApplication.update -= PollAttachRunner;
                return;
            }

            if (!SessionState.GetBool(ArmedKey, false))
            {
                EditorApplication.update -= PollAttachRunner;
                return;
            }

            _attachFrames++;
            if (_attachFrames < 8) return;

            EditorApplication.update -= PollAttachRunner;
            AttachRunnerNow();
        }
    }

    public sealed class PresentationPassRunner : MonoBehaviour
    {
        private string _dir;
        private readonly StringBuilder _log = new StringBuilder();

        private IEnumerator Start()
        {
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", PresentationPassCapture.OutDir));
            Directory.CreateDirectory(_dir);

            float t = 25f;
            while (FindEncounter() == null && t > 0f)
            {
                t -= Time.unscaledDeltaTime;
                yield return null;
            }

            var enc = FindEncounter();
            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            _log.AppendLine($"enc={enc != null} presenter={presenter != null}");

            // Let Establish/VS start, capture VS framing, then skip into WATCH.
            float vsWait = 3.5f;
            while (presenter != null && !presenter.IsCuePlaying && vsWait > 0f)
            {
                vsWait -= Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Capture("01_vs");

            float boot = 12f;
            while (presenter != null && presenter.IsCuePlaying && boot > 0f)
            {
                presenter.DebugRequestSkip();
                boot -= Time.unscaledDeltaTime;
                yield return null;
            }

            yield return new WaitForSecondsRealtime(0.35f);

            // Natural first watch frames, then skip to YOUR TURN
            float watch = 3f;
            while (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Watch && watch > 0f)
            {
                watch -= Time.unscaledDeltaTime;
                yield return null;
            }

            yield return Capture("02_watch_chars");
            if (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
            {
                enc.DebugFinishWatchImmediate();
            }

            float yt = 6f;
            while (enc != null && !enc.IsWaitingForInput && yt > 0f)
            {
                if (enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                {
                    enc.DebugFinishWatchImmediate();
                }
                yt -= Time.unscaledDeltaTime;
                yield return null;
            }

            _log.AppendLine($"fightersVisible={presenter != null && presenter.DebugFightersVisible()}");
            _log.AppendLine($"yourTurn={enc != null && enc.IsWaitingForInput}");
            yield return Capture("03_your_turn");

            // Miss cue
            if (enc != null && enc.IsWaitingForInput) enc.DebugPressWrong();
            float miss = 3f;
            while ((presenter != null && presenter.IsCuePlaying) ||
                   (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.ResolvingMiss))
            {
                if (miss <= 0f) break;
                miss -= Time.unscaledDeltaTime;
                yield return null;
            }
            yield return Capture("05_miss");

            // Solve to win; capture first Hit
            bool hitShot = false;
            bool finisherShot = false;
            float guard = 180f;
            while (guard > 0f)
            {
                enc = FindEncounter();
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == ShellScenes.Results)
                {
                    break;
                }

                if (enc == null || enc.Core == null)
                {
                    yield return null;
                    guard -= Time.unscaledDeltaTime;
                    continue;
                }

                presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (!hitShot && enc.Core.Phase == MemoryPhase.ResolvingUnlock)
                {
                    yield return Capture("04_hit");
                    hitShot = true;
                }
                if (!finisherShot && enc.Core.Phase == MemoryPhase.Won)
                {
                    yield return Capture("06_finisher");
                    finisherShot = true;
                }

                if (presenter != null && presenter.IsCuePlaying)
                {
                    yield return null;
                    guard -= Time.unscaledDeltaTime;
                    continue;
                }

                if (enc.Core.Phase == MemoryPhase.Watch) enc.DebugFinishWatchImmediate();
                else if (enc.IsWaitingForInput) enc.DebugPressExpected();

                guard -= Time.unscaledDeltaTime;
                yield return null;
            }

            // If we won, try finisher frame
            presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            if (presenter != null && presenter.IsCuePlaying)
            {
                yield return Capture("06_finisher");
                float fin = 4f;
                while (presenter.IsCuePlaying && fin > 0f)
                {
                    fin -= Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            float r = 12f;
            while (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != ShellScenes.Results && r > 0f)
            {
                r -= Time.unscaledDeltaTime;
                yield return null;
            }

            yield return Capture("08_results");
            _log.AppendLine($"scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
            _log.AppendLine($"won={GameFlowManager.Instance.LastBattleWon}");
            File.WriteAllText(Path.Combine(_dir, "verify.txt"), _log.ToString());
            Debug.Log("[PresentationPassRunner]\n" + _log);

            // Defeat capture: reload battle and force loss presentation
            yield return CaptureDefeat();

            yield return new WaitForSecondsRealtime(0.2f);
            EditorApplication.isPlaying = false;
        }

        private IEnumerator CaptureDefeat()
        {
            // Start a fresh encounter via Retry for defeat pose/cue.
            GameFlowManager.Instance.RetryAdventure();
            float t = 15f;
            while (FindEncounter() == null && t > 0f)
            {
                t -= Time.unscaledDeltaTime;
                yield return null;
            }

            var enc = FindEncounter();
            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            float boot = 10f;
            while (presenter != null && presenter.IsCuePlaying && boot > 0f)
            {
                presenter.DebugRequestSkip();
                boot -= Time.unscaledDeltaTime;
                yield return null;
            }

            // Drain HP with wrong presses
            bool defeatShot = false;
            float guard = 90f;
            while (enc != null && FindEncounter() != null && guard > 0f)
            {
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == ShellScenes.Results) break;
                enc = FindEncounter();
                presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (!defeatShot && enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Lost)
                {
                    yield return Capture("07_defeat");
                    defeatShot = true;
                }
                if (presenter != null && presenter.IsCuePlaying)
                {
                    yield return null;
                    guard -= Time.unscaledDeltaTime;
                    continue;
                }

                if (enc == null || enc.Core == null) { yield return null; continue; }
                if (enc.Core.Phase == MemoryPhase.Watch) enc.DebugFinishWatchImmediate();
                else if (enc.IsWaitingForInput) enc.DebugPressWrong();
                guard -= Time.unscaledDeltaTime;
                yield return null;
            }

            if (!File.Exists(Path.Combine(_dir, "07_defeat.png")))
            {
                yield return Capture("07_defeat");
            }
        }

        private static GateDroneEncounter FindEncounter()
        {
            if (GateDroneEncounter.Active != null) return GateDroneEncounter.Active;
            return Object.FindFirstObjectByType<GateDroneEncounter>();
        }

        private IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_dir, name + ".png");
            bool ok = false;
            string err = null;
            try
            {
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.Destroy(tex);
                ok = File.Exists(path);
                _log.AppendLine($"shot={path} bytes={(ok ? new FileInfo(path).Length : 0)}");
            }
            catch (System.Exception ex)
            {
                err = ex.Message;
            }

            if (!ok)
            {
                _log.AppendLine($"shotFail={name} {err}");
                ScreenCapture.CaptureScreenshot(path);
                yield return new WaitForEndOfFrame();
                yield return null;
            }
        }
    }
}
