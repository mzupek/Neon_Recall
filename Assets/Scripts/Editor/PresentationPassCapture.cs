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
    /// PlayMode presentation capture driven by EditorApplication.update
    /// (no Editor-assembly MonoBehaviour coroutines — those can stall under MCP).
    /// Menu: Neon Recall / Shell / Capture Presentation Pass
    /// </summary>
    public static class PresentationPassCapture
    {
        public const string OutDir = "Artifacts/PresentationPass";
        private const string ArmedKey = "NeonRecall.PresentationPass.Armed";
        private const string ReenterKey = "NeonRecall.PresentationPass.Reenter";

        private enum Step
        {
            WaitEncounter,
            CaptureVs,
            SkipBoot,
            CaptureWatch,
            ToYourTurn,
            CaptureYourTurn,
            PressMiss,
            CaptureMiss,
            WaitMissCue,
            Solve,
            CaptureResults,
            StartDefeat,
            SkipDefeatBoot,
            DrainHp,
            Done
        }

        private static Step _step;
        private static string _dir;
        private static StringBuilder _log;
        private static double _stepStart;
        private static bool _hitShot;
        private static bool _finisherShot;
        private static bool _defeatShot;
        private static bool _missCaptured;
        private static int _captureWaitFrames;
        private static string _pendingCapture;
        private static bool _running;

        [InitializeOnLoadMethod]
        private static void Bootstrap()
        {
            // Only the Capture Presentation Pass menu may arm. Clear leftovers while idle in Edit Mode,
            // but do NOT clear while entering PlayMode — SessionState must survive that domain reload
            // for an intentional menu-armed capture. Sticky Armed after a crash is cleared here when idle.
            if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool(ArmedKey, false);
                SessionState.SetBool(ReenterKey, false);
            }
            _running = false;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("Neon Recall/Shell/Capture Presentation Pass")]
        public static void Run()
        {
            SessionState.SetBool(ArmedKey, true);
            if (EditorApplication.isPlaying)
            {
                SessionState.SetBool(ReenterKey, true);
                Debug.Log("[PresentationPassCapture] Stopping PlayMode before re-entry…");
                EditorApplication.isPlaying = false;
                return;
            }

            EnterPlayForCapture();
        }

        /// <summary>Start or resume the update-driven harness in a live PlayMode session.</summary>
        public static void AttachRunnerNow()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[PresentationPassCapture] AttachRunnerNow requires PlayMode");
                return;
            }

            if (_running)
            {
                Debug.Log("[PresentationPassCapture] Harness already running");
                return;
            }

            BeginHarness();
        }

        private static void EnterPlayForCapture()
        {
            SessionState.SetBool(ReenterKey, false);
            SessionState.SetBool(ArmedKey, true);
            EditorSceneManager.OpenScene("Assets/Scenes/Adventure_Puzzle.unity");
            Debug.Log("[PresentationPassCapture] Entering PlayMode…");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                if (SessionState.GetBool(ReenterKey, false))
                {
                    SessionState.SetBool(ReenterKey, false);
                    EditorApplication.delayCall += EnterPlayForCapture;
                    return;
                }

                // Leaving Play always disarms so the next plain Play is clean.
                SessionState.SetBool(ArmedKey, false);
                _running = false;
                EditorApplication.update -= Tick;
                return;
            }

            if (change != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(ArmedKey, false)) return;

            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlaying)
                    BeginHarness();
            };
        }

        private static void BeginHarness()
        {
            SessionState.SetBool(ArmedKey, false);
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutDir));
            Directory.CreateDirectory(_dir);
            _log = new StringBuilder();
            _step = Step.WaitEncounter;
            _stepStart = EditorApplication.timeSinceStartup;
            _hitShot = false;
            _finisherShot = false;
            _defeatShot = false;
            _missCaptured = false;
            _captureWaitFrames = 0;
            _pendingCapture = null;
            _running = true;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Debug.Log("[PresentationPassCapture] Update harness started");
        }

        private static void Tick()
        {
            if (!_running) return;
            if (!EditorApplication.isPlaying)
            {
                Finish("play stopped early");
                return;
            }

            if (EditorApplication.isCompiling)
                return;

            // Under MCP the player loop often freezes while Editor update still runs.
            // Pause + Step forces one PlayMode frame per editor tick so cues/logic advance.
            if (!EditorApplication.isPaused)
                EditorApplication.isPaused = true;
            try
            {
                EditorApplication.Step();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[PresentationPassCapture] Step failed: " + ex.Message);
            }

            if (_pendingCapture != null)
            {
                _captureWaitFrames++;
                if (_captureWaitFrames < 2) return;
                DoCapture(_pendingCapture);
                _pendingCapture = null;
                _captureWaitFrames = 0;
            }

            var enc = FindEncounter();
            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            double now = EditorApplication.timeSinceStartup;
            double elapsed = now - _stepStart;

            switch (_step)
            {
                case Step.WaitEncounter:
                    if (enc != null && presenter != null)
                    {
                        _log.AppendLine($"enc=True presenter=True t={now:F1}");
                        Advance(Step.CaptureVs);
                    }
                    else if (elapsed > 25)
                    {
                        Finish("timeout waiting for encounter");
                    }
                    break;

                case Step.CaptureVs:
                    // Let VS frames paint, then snapshot.
                    if (elapsed >= 1.2)
                    {
                        QueueCapture("01_vs");
                        Advance(Step.SkipBoot);
                    }
                    break;

                case Step.SkipBoot:
                    if (presenter != null && presenter.IsCuePlaying)
                    {
                        presenter.DebugRequestSkip();
                        if (elapsed > 2.5)
                            presenter.DebugForceEndBoot();
                    }
                    if (presenter == null || !presenter.IsCuePlaying || elapsed > 8)
                    {
                        Advance(Step.CaptureWatch);
                    }
                    break;

                case Step.CaptureWatch:
                    if (elapsed >= 1.0)
                    {
                        QueueCapture("02_watch_chars");
                        if (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                            enc.DebugFinishWatchImmediate();
                        Advance(Step.ToYourTurn);
                    }
                    break;

                case Step.ToYourTurn:
                    if (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                        enc.DebugFinishWatchImmediate();
                    if (enc != null && enc.IsWaitingForInput)
                    {
                        Advance(Step.CaptureYourTurn);
                    }
                    else if (elapsed > 8)
                    {
                        Advance(Step.CaptureYourTurn);
                    }
                    break;

                case Step.CaptureYourTurn:
                    _log.AppendLine($"fightersVisible={presenter != null && presenter.DebugFightersVisible()}");
                    _log.AppendLine($"yourTurn={enc != null && enc.IsWaitingForInput}");
                    QueueCapture("03_your_turn");
                    Advance(Step.PressMiss);
                    break;

                case Step.PressMiss:
                    if (enc != null && enc.IsWaitingForInput)
                        enc.DebugPressWrong();
                    Advance(Step.CaptureMiss);
                    break;

                case Step.CaptureMiss:
                    if (!_missCaptured &&
                        ((presenter != null && presenter.IsCuePlaying) ||
                         (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.ResolvingMiss) ||
                         elapsed > 0.35))
                    {
                        QueueCapture("05_miss");
                        _missCaptured = true;
                    }
                    if (_missCaptured && elapsed > 0.2)
                        Advance(Step.WaitMissCue);
                    break;

                case Step.WaitMissCue:
                    if (presenter == null || !presenter.IsCuePlaying || elapsed > 4)
                        Advance(Step.Solve);
                    break;

                case Step.Solve:
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == ShellScenes.Results)
                    {
                        Advance(Step.CaptureResults);
                        break;
                    }

                    if (enc == null || enc.Core == null)
                    {
                        if (elapsed > 180) Finish("solve timeout enc lost");
                        break;
                    }

                    if (!_hitShot && enc.Core.Phase == MemoryPhase.ResolvingUnlock)
                    {
                        QueueCapture("04_hit");
                        _hitShot = true;
                    }
                    if (!_finisherShot && enc.Core.Phase == MemoryPhase.Won)
                    {
                        QueueCapture("06_finisher");
                        _finisherShot = true;
                    }

                    if (presenter != null && presenter.IsCuePlaying)
                        break;

                    if (enc.Core.Phase == MemoryPhase.Watch) enc.DebugFinishWatchImmediate();
                    else if (enc.IsWaitingForInput) enc.DebugPressExpected();

                    if (elapsed > 180) Finish("solve timeout");
                    break;

                case Step.CaptureResults:
                    if (elapsed < 0.4) break;
                    QueueCapture("08_results");
                    _log.AppendLine($"scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
                    if (GameFlowManager.Instance != null)
                        _log.AppendLine($"won={GameFlowManager.Instance.LastBattleWon}");
                    Advance(Step.StartDefeat);
                    break;

                case Step.StartDefeat:
                    if (GameFlowManager.Instance == null)
                    {
                        Finish("no GameFlowManager for defeat");
                        break;
                    }
                    GameFlowManager.Instance.RetryAdventure();
                    Advance(Step.SkipDefeatBoot);
                    break;

                case Step.SkipDefeatBoot:
                    if (presenter != null && presenter.IsCuePlaying)
                    {
                        presenter.DebugRequestSkip();
                        if (elapsed > 2.5) presenter.DebugForceEndBoot();
                    }
                    if ((presenter == null || !presenter.IsCuePlaying) && FindEncounter() != null)
                        Advance(Step.DrainHp);
                    else if (elapsed > 12)
                        Advance(Step.DrainHp);
                    break;

                case Step.DrainHp:
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == ShellScenes.Results)
                    {
                        if (!_defeatShot) QueueCapture("07_defeat");
                        Advance(Step.Done);
                        break;
                    }

                    enc = FindEncounter();
                    presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                    if (!_defeatShot && enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Lost)
                    {
                        QueueCapture("07_defeat");
                        _defeatShot = true;
                    }

                    if (presenter != null && presenter.IsCuePlaying)
                        break;

                    if (enc != null && enc.Core != null)
                    {
                        if (enc.Core.Phase == MemoryPhase.Watch) enc.DebugFinishWatchImmediate();
                        else if (enc.IsWaitingForInput) enc.DebugPressWrong();
                    }

                    if (elapsed > 90)
                    {
                        if (!_defeatShot) QueueCapture("07_defeat");
                        Advance(Step.Done);
                    }
                    break;

                case Step.Done:
                    Finish("ok");
                    break;
            }
        }

        private static void Advance(Step next)
        {
            _step = next;
            _stepStart = EditorApplication.timeSinceStartup;
            Debug.Log($"[PresentationPassCapture] → {next}");
        }

        private static void QueueCapture(string name)
        {
            _pendingCapture = name;
            _captureWaitFrames = 0;
        }

        private static void DoCapture(string name)
        {
            string path = Path.Combine(_dir, name + ".png");
            try
            {
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex != null)
                {
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    _log.AppendLine($"shot={path} bytes={(File.Exists(path) ? new FileInfo(path).Length : 0)}");
                    return;
                }
            }
            catch (System.Exception ex)
            {
                _log.AppendLine($"shotFail={name} {ex.Message}");
            }

            // Fallback path (may write next frame).
            ScreenCapture.CaptureScreenshot(path);
            _log.AppendLine($"shotQueued={path}");
        }

        private static void Finish(string reason)
        {
            if (!_running) return;
            _running = false;
            EditorApplication.update -= Tick;
            SessionState.SetBool(ArmedKey, false);
            SessionState.SetBool(ReenterKey, false);
            _log.AppendLine($"done={reason}");
            try
            {
                File.WriteAllText(Path.Combine(_dir, "verify.txt"), _log.ToString());
            }
            catch { /* ignore */ }
            Debug.Log("[PresentationPassCapture]\n" + _log);
            EditorApplication.isPaused = false;
            EditorApplication.isPlaying = false;
        }

        private static GateDroneEncounter FindEncounter()
        {
            if (GateDroneEncounter.Active != null) return GateDroneEncounter.Active;
            return Object.FindFirstObjectByType<GateDroneEncounter>();
        }
    }
}
