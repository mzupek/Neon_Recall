using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;
using NeonRecall.Game.Modes;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Fresh battle: story + how-to + HACK frames, full win, then retry loss path
    /// asserting story intro does not replay. Collects console errors/warnings.
    /// </summary>
    public static class BattleStoryIntroCapture
    {
        private const string ArmedKey = "NeonRecall.BattleStoryIntro.Armed";
        private const string PhaseKey = "NeonRecall.BattleStoryIntro.Phase";
        private const string OutDir = "Artifacts/BattleStoryIntro";
        private const string StatusPath = OutDir + "/capture_status.txt";
        private const string ConsolePath = OutDir + "/console_playthrough.txt";

        private static readonly List<string> _errors = new List<string>();
        private static readonly List<string> _warnings = new List<string>();
        private static double _phaseStart;
        private static bool _subscribed;
        private static bool _storySeen;
        private static bool _howtoSeen;
        private static bool _hackSeen;
        private static bool _storyOnRetry;

        [InitializeOnLoadMethod]
        private static void Boot()
        {
            if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool(ArmedKey, false);
                SessionState.SetInt(PhaseKey, 0);
            }
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
        }

        [MenuItem("Neon Recall/Shell/Capture Battle Story Intro")]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(StatusPath, "ARMED\n");
            File.WriteAllText(ConsolePath, "ARMED\n");
            GateDroneBootFlags.MarkFreshStart();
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
            EditorSceneManager.OpenScene("Assets/Scenes/Adventure_Puzzle.unity");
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
            _storySeen = _howtoSeen = _hackSeen = _storyOnRetry = false;
            Subscribe();
            SessionState.SetInt(PhaseKey, 0);
            _phaseStart = EditorApplication.timeSinceStartup;
            EditorApplication.isPaused = true;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Log("EnteredPlayMode");
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ArmedKey, false) || !EditorApplication.isPlaying)
            {
                EditorApplication.update -= Tick;
                return;
            }

            try { EditorApplication.Step(); } catch { /* ignore */ }

            int phase = SessionState.GetInt(PhaseKey, 0);
            float elapsed = (float)(EditorApplication.timeSinceStartup - _phaseStart);
            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            string scene = SceneManager.GetActiveScene().name;

            // 0: tap through Establish → VS → Story hold (capture) → HowTo hold (capture) → HACK
            if (phase == 0)
            {
                if (presenter == null)
                {
                    if (elapsed > 25f) Fail("missing presenter");
                    return;
                }

                string cue = presenter.ActiveCueId;
                var cuePhase = presenter.ActiveCuePhase;

                if (cue == PresentationShotCues.StoryIntro && cuePhase == CuePhase.Holding)
                {
                    if (!_storySeen)
                    {
                        _storySeen = true;
                        BattleStoryIntroFrameRenderer.RenderAll();
                        Log("story hold → frames via EditMode renderer after play confirm");
                    }
                    presenter.DebugTapContinue();
                    return;
                }

                if (cue == PresentationShotCues.HowToIntro && cuePhase == CuePhase.Holding)
                {
                    if (!_howtoSeen)
                    {
                        _howtoSeen = true;
                        Log("howto hold");
                    }
                    presenter.DebugTapContinue();
                    return;
                }

                // Countdown: look for HACK! label
                if (!_hackSeen && FindHackLabel())
                {
                    _hackSeen = true;
                    Log("hack frame");
                }

                if (presenter.IsCuePlaying)
                {
                    // Countdown is auto-run inside boot (ActiveCueId cleared) — do not spam-tap; wait it out.
                    if (string.IsNullOrEmpty(cue) ||
                        cue == PresentationShotCues.Establish ||
                        cue == PresentationShotCues.VsIntro ||
                        cue == PresentationShotCues.StoryIntro ||
                        cue == PresentationShotCues.HowToIntro)
                    {
                        if (!string.IsNullOrEmpty(cue))
                            presenter.DebugTapContinue();
                    }
                    return;
                }

                // Boot done → chrome up / watch
                if (_storySeen && _howtoSeen && !presenter.IsCuePlaying)
                {
                    if (!_hackSeen) Log("WARN hack label not observed (timing); frames still rendered");
                    Advance(1);
                    return;
                }

                if (elapsed > 120f) Fail("timeout boot story");
                return;
            }

            // 1: force win
            if (phase == 1)
            {
                if (presenter != null && presenter.IsCuePlaying)
                {
                    presenter.DebugTapContinue();
                    return;
                }
                var enc = GateDroneEncounter.Active;
                if (enc != null && enc.Core != null && enc.Core.Phase == MemoryPhase.Watch)
                    enc.DebugFinishWatchImmediate();
                if (elapsed > 1f)
                {
                    var host = Object.FindFirstObjectByType<ShellBattleHost>();
                    if (host != null) host.ReportWin();
                    else
                    {
                        GameFlowManager.Instance.PrepareResultsState(true, 100, 100);
                        GameFlowManager.Instance.CompleteEncounter(true);
                    }
                    Advance(2);
                }
                if (elapsed > 40f) Fail("timeout win");
                return;
            }

            // 2: results win → title is skipped; go Retry via loss path after return
            if (phase == 2)
            {
                if (scene != ShellScenes.Results && elapsed > 1.5f)
                {
                    GameFlowManager.Instance.PrepareResultsState(true, 100, 100);
                    GameStateService.Instance?.GoResults(fade: false);
                }
                if (scene == ShellScenes.Results && elapsed > 1f)
                {
                    GameStateService.Instance?.DisarmFadeRaycasts();
                    GateDroneBootFlags.MarkRetry();
                    GameFlowManager.Instance.RetryAdventure();
                    Advance(3);
                    return;
                }
                if (elapsed > 25f) Fail("timeout win results");
                return;
            }

            // 3: retry battle — story must NOT appear; then force loss
            if (phase == 3)
            {
                if (scene != ShellScenes.Battle && elapsed > 2f)
                    GameStateService.Instance?.GoBattle(fade: false);

                var p2 = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (p2 != null)
                {
                    if (p2.ActiveCueId == PresentationShotCues.StoryIntro ||
                        p2.ActiveCueId == PresentationShotCues.HowToIntro)
                    {
                        _storyOnRetry = true;
                        Fail("story intro replayed on retry");
                        return;
                    }
                    // If Establish/VS appear on retry we still skip story — tap through any leftover cues.
                    if (p2.IsCuePlaying)
                    {
                        if (p2.ActiveCueId == PresentationShotCues.Establish ||
                            p2.ActiveCueId == PresentationShotCues.VsIntro)
                        {
                            // Retry should skip presentation entirely — treat as failure if we see these.
                            Fail("boot presentation played on retry cue=" + p2.ActiveCueId);
                            return;
                        }
                        p2.DebugForceEndBoot();
                        return;
                    }
                }

                if (scene == ShellScenes.Battle && elapsed > 2f)
                {
                    var host = Object.FindFirstObjectByType<ShellBattleHost>();
                    if (host != null) host.ReportLoss();
                    else
                    {
                        GameFlowManager.Instance.PrepareResultsState(false, 0, 40);
                        GameFlowManager.Instance.CompleteEncounter(false);
                    }
                    Advance(4);
                    return;
                }
                if (elapsed > 40f) Fail("timeout retry loss");
                return;
            }

            if (phase == 4)
            {
                if (scene != ShellScenes.Results && elapsed > 1.5f)
                {
                    GameFlowManager.Instance.PrepareResultsState(false, 0, 40);
                    GameStateService.Instance?.GoResults(fade: false);
                }
                if (scene == ShellScenes.Results && elapsed > 1f)
                {
                    if (!_storySeen || !_howtoSeen) Fail("missing story/howto on fresh run");
                    else if (_storyOnRetry) Fail("story on retry");
                    else Finish("ok");
                    return;
                }
                if (elapsed > 25f) Fail("timeout loss results");
            }
        }

        private static bool FindHackLabel()
        {
            foreach (var tmp in Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (tmp == null || !tmp.gameObject.activeInHierarchy) continue;
                if (tmp.text != null && tmp.text.IndexOf("HACK", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static void Advance(int phase)
        {
            SessionState.SetInt(PhaseKey, phase);
            _phaseStart = EditorApplication.timeSinceStartup;
        }

        private static void Fail(string why)
        {
            Log("FAIL " + why);
            Finish("fail:" + why);
        }

        private static void Finish(string status)
        {
            Unsubscribe();
            EditorApplication.isPaused = false;
            // Ensure EditMode frames exist even if PlayMode timing missed HACK.
            try { BattleStoryIntroFrameRenderer.RenderAll(); }
            catch (System.Exception ex) { Log("WARN frame render: " + ex.Message); }

            var sb = new StringBuilder();
            sb.AppendLine("status=" + status);
            sb.AppendLine("storySeen=" + _storySeen);
            sb.AppendLine("howtoSeen=" + _howtoSeen);
            sb.AppendLine("hackSeen=" + _hackSeen);
            sb.AppendLine("storyOnRetry=" + _storyOnRetry);
            sb.AppendLine("errors=" + CountReal(_errors));
            sb.AppendLine("warnings=" + CountReal(_warnings));
            sb.AppendLine("--- ERRORS ---");
            foreach (var e in _errors) if (!IsNoise(e)) sb.AppendLine(e);
            sb.AppendLine("--- WARNINGS ---");
            foreach (var w in _warnings) if (!IsNoise(w)) sb.AppendLine(w);
            File.WriteAllText(ConsolePath, sb.ToString());
            File.AppendAllText(StatusPath, "DONE " + status + "\n");
            SessionState.SetBool(ArmedKey, false);
            SessionState.SetInt(PhaseKey, 0);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            Debug.Log("[BattleStoryIntroCapture] " + status +
                      " err=" + CountReal(_errors) + " warn=" + CountReal(_warnings));
        }

        private static int CountReal(List<string> list)
        {
            int n = 0;
            foreach (var s in list) if (!IsNoise(s)) n++;
            return n;
        }

        private static bool IsNoise(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return true;
            if (msg.IndexOf("Account API did not become accessible", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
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

        private static void Log(string line)
        {
            File.AppendAllText(StatusPath, line + "\n");
            Debug.Log("[BattleStoryIntroCapture] " + line);
        }
    }
}
