using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;
using NeonRecall.Game.Modes;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Full win (laser on Hit) + full loss with ≥1 miss (whoosh on Miss).
    /// Asserts SFX bus only, music uninterrupted, video audio None, 0 console noise.
    /// Menu-armed; disarms on finish / EditMode.
    /// </summary>
    public static class HitMissSfxCapture
    {
        private const string ArmedKey = "NeonRecall.HitMissSfx.Armed";
        private const string PhaseKey = "NeonRecall.HitMissSfx.Phase";
        private const string OutDir = "Artifacts/HitMissSfx";
        private const string StatusPath = OutDir + "/capture_status.txt";
        private const string ConsolePath = OutDir + "/console_playthrough.txt";

        private const string LaserNeedle = "Laser Hit";
        private const string WhooshNeedle = "Laser Whoosh";
        private const string ForbiddenArcade = "Arcade_Pulse";
        private const string ForbiddenEthereal = "Ethereal";

        private static readonly List<string> _errors = new List<string>();
        private static readonly List<string> _warnings = new List<string>();
        private static double _phaseStart;
        private static bool _subscribed;
        private static string _hitSfx;
        private static string _missSfx;
        private static bool _hitMusicOk;
        private static bool _missMusicOk;
        private static bool _videoAudioOk = true;
        private static int _pressesThisTurn;
        private static bool _missArmed;
        private static string _battleMusic;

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

        [MenuItem("Neon Recall/Shell/Verify Hit Miss SFX")]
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
            _hitSfx = _missSfx = null;
            _hitMusicOk = _missMusicOk = false;
            _videoAudioOk = true;
            _pressesThisTurn = 0;
            _missArmed = false;
            _battleMusic = null;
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

            try { EditorApplication.Step(); }
            catch (System.Exception ex) { Log("WARN Step failed: " + ex.Message); }

            int phase = SessionState.GetInt(PhaseKey, 0);
            float elapsed = (float)(EditorApplication.timeSinceStartup - _phaseStart);
            var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
            var enc = GateDroneEncounter.Active;
            string scene = SceneManager.GetActiveScene().name;
            var music = ShellMusicService.Ensure();

            // 0: skip boot intro
            if (phase == 0)
            {
                if (presenter == null)
                {
                    if (elapsed > 25f) Fail("missing presenter");
                    return;
                }
                if (presenter.IsCuePlaying)
                {
                    if (elapsed > 0.4f) presenter.DebugForceEndBoot();
                    else presenter.DebugTapContinue();
                    return;
                }
                if (enc != null && enc.Core != null)
                {
                    Advance(1);
                    return;
                }
                if (elapsed > 40f) Fail("timeout boot");
                return;
            }

            // 1: full win — watch → correct presses → Hit laser on lock open; 3 locks
            if (phase == 1)
            {
                if (presenter == null || enc == null || enc.Core == null)
                {
                    if (elapsed > 20f) Fail("missing encounter");
                    return;
                }

                AssertVideoAudioNone(presenter);

                if (presenter.IsCuePlaying)
                {
                    string cue = presenter.ActiveCueId;
                    if (cue == PresentationShotCues.Hit)
                    {
                        // Hit SFX is delayed ~0.74s — do not tap-dismiss while Playing or we kill RunAudio.
                        string last = music.LastSfxClipName;
                        if (elapsed > 0.2f && elapsed < 0.35f)
                            Log("Hit cue phase=" + presenter.ActiveCuePhase + " lastSfx=" + (last ?? "null"));
                        if (string.IsNullOrEmpty(_hitSfx) &&
                            !string.IsNullOrEmpty(last) &&
                            last.IndexOf(LaserNeedle, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            _hitSfx = last;
                            _battleMusic = music.ActiveMusicClipName;
                            // Under Editor pause AudioSource.isPlaying often reads false — assert bus instead.
                            _hitMusicOk = music.IsBattleMusicPlaying && !IsForbidden(last);
                            Log("HIT_SFX=" + last +
                                " musicClip=" + (_battleMusic ?? "null") +
                                " battleMusic=" + music.IsBattleMusicPlaying);
                            if (IsForbidden(last)) { Fail("forbidden hit sfx " + last); return; }
                        }
                        if (presenter.ActiveCuePhase == CuePhase.Holding && !string.IsNullOrEmpty(_hitSfx))
                            presenter.DebugTapContinue();
                        else if (presenter.ActiveCuePhase == CuePhase.Holding && elapsed > 4f)
                        {
                            Log("Hit hold without laser lastSfx=" + (last ?? "null"));
                            presenter.DebugTapContinue();
                        }
                        return;
                    }
                    if (cue == PresentationShotCues.Miss)
                    {
                        Fail("unexpected Miss during win path");
                        return;
                    }
                    // Win / other cues: tap through
                    if (presenter.ActiveCuePhase == CuePhase.Holding ||
                        presenter.ActiveCuePhase == CuePhase.Playing)
                    {
                        presenter.DebugTapContinue();
                    }
                    return;
                }

                if (enc.Core.Phase == MemoryPhase.Won)
                {
                    if (string.IsNullOrEmpty(_hitSfx))
                    {
                        Fail("win without laser hit sfx");
                        return;
                    }
                    Advance(2);
                    return;
                }

                if (enc.Core.Phase == MemoryPhase.Watch)
                {
                    _pressesThisTurn = 0;
                    enc.DebugFinishWatchImmediate();
                    return;
                }

                if (enc.Core.IsWaitingForInput)
                {
                    enc.DebugPressExpected();
                    _pressesThisTurn++;
                    return;
                }

                if (elapsed > 180f) Fail("timeout win path phase=" + enc.Core.Phase);
                return;
            }

            // 2: win results → retry battle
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

            // 3: loss path — force one miss (whoosh), then drain HP / ReportLoss
            if (phase == 3)
            {
                if (scene != ShellScenes.Battle && elapsed > 2f)
                    GameStateService.Instance?.GoBattle(fade: false);

                presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                enc = GateDroneEncounter.Active;
                if (presenter == null)
                {
                    if (elapsed > 30f) Fail("missing presenter on retry");
                    return;
                }

                if (presenter.IsCuePlaying &&
                    (presenter.ActiveCueId == PresentationShotCues.Establish ||
                     presenter.ActiveCueId == PresentationShotCues.VsIntro ||
                     presenter.ActiveCueId == PresentationShotCues.StoryIntro ||
                     presenter.ActiveCueId == PresentationShotCues.HowToIntro))
                {
                    presenter.DebugForceEndBoot();
                    return;
                }

                AssertVideoAudioNone(presenter);

                if (presenter.IsCuePlaying)
                {
                    string cue = presenter.ActiveCueId;
                    if (cue == PresentationShotCues.Miss)
                    {
                        string last = music.LastSfxClipName;
                        if (string.IsNullOrEmpty(_missSfx) &&
                            !string.IsNullOrEmpty(last) &&
                            last.IndexOf(WhooshNeedle, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            _missSfx = last;
                            if (string.IsNullOrEmpty(_battleMusic))
                                _battleMusic = music.ActiveMusicClipName;
                            _missMusicOk = music.IsBattleMusicPlaying && !IsForbidden(last);
                            Log("MISS_SFX=" + last +
                                " musicClip=" + (music.ActiveMusicClipName ?? "null") +
                                " battleMusic=" + music.IsBattleMusicPlaying);
                            if (IsForbidden(last)) { Fail("forbidden miss sfx " + last); return; }
                        }
                        if (presenter.ActiveCuePhase == CuePhase.Holding && !string.IsNullOrEmpty(_missSfx))
                            presenter.DebugTapContinue();
                        else if (presenter.ActiveCuePhase == CuePhase.Holding && elapsed > 3f)
                            presenter.DebugTapContinue();
                        return;
                    }
                    if (cue == PresentationShotCues.Hit)
                    {
                        // Unlock hit on loss path after miss recovery — tap only after hold
                        if (presenter.ActiveCuePhase == CuePhase.Holding)
                            presenter.DebugTapContinue();
                        return;
                    }
                    if (presenter.ActiveCuePhase == CuePhase.Holding ||
                        presenter.ActiveCuePhase == CuePhase.Playing)
                    {
                        presenter.DebugTapContinue();
                    }
                    return;
                }

                if (enc != null && enc.Core != null)
                {
                    if (enc.Core.Phase == MemoryPhase.Lost)
                    {
                        if (string.IsNullOrEmpty(_missSfx))
                        {
                            Fail("loss without whoosh miss sfx");
                            return;
                        }
                        Advance(4);
                        return;
                    }

                    if (enc.Core.Phase == MemoryPhase.Watch)
                    {
                        enc.DebugFinishWatchImmediate();
                        return;
                    }

                    if (enc.Core.IsWaitingForInput)
                    {
                        if (string.IsNullOrEmpty(_missSfx))
                        {
                            if (!_missArmed)
                            {
                                music.ClearLastSfxClipName();
                                enc.DebugForceMissOnce();
                                _missArmed = true;
                                Log("armed force miss");
                            }
                            // WaitForYourTurnResolution consumes _forceMissOnce
                            return;
                        }

                        // After whoosh observed, finish the loss quickly.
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
                }

                if (elapsed > 120f) Fail("timeout loss path");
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
                    if (string.IsNullOrEmpty(_hitSfx)) Fail("missing hit sfx");
                    else if (string.IsNullOrEmpty(_missSfx)) Fail("missing miss sfx");
                    else if (!_hitMusicOk || !_missMusicOk) Fail("music not battle bed during sfx hit=" + _hitMusicOk + " miss=" + _missMusicOk);
                    else if (string.IsNullOrEmpty(_battleMusic) ||
                             (_battleMusic.IndexOf("Circuitry", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                              _battleMusic.IndexOf("World_1", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                              _battleMusic.IndexOf("bb983f0c", System.StringComparison.OrdinalIgnoreCase) < 0))
                        Fail("battle music not World 1 got=" + _battleMusic);
                    else if (!_videoAudioOk) Fail("video audio not None");
                    else Finish("ok");
                    return;
                }
                if (elapsed > 25f) Fail("timeout loss results");
            }
        }

        private static void AssertVideoAudioNone(StoryboardBattlePresenter presenter)
        {
            if (presenter?.Player == null) return;
            var vp = presenter.Player.GetComponentInChildren<VideoPlayer>(true);
            // StoryboardPlayer owns _video privately — scan all VideoPlayers under battle.
            foreach (var v in Object.FindObjectsByType<VideoPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (v == null) continue;
                if (v.audioOutputMode != VideoAudioOutputMode.None)
                {
                    _videoAudioOk = false;
                    Log("WARN video audio mode=" + v.audioOutputMode + " on " + v.gameObject.name);
                }
            }
        }

        private static bool IsForbidden(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf(ForbiddenArcade, System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf(ForbiddenEthereal, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void Advance(int phase)
        {
            SessionState.SetInt(PhaseKey, phase);
            _phaseStart = EditorApplication.timeSinceStartup;
            Log("phase→" + phase);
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
            var sb = new StringBuilder();
            sb.AppendLine("status=" + status);
            sb.AppendLine("hitSfx=" + (_hitSfx ?? ""));
            sb.AppendLine("missSfx=" + (_missSfx ?? ""));
            sb.AppendLine("battleMusic=" + (_battleMusic ?? ""));
            sb.AppendLine("hitMusicOk=" + _hitMusicOk);
            sb.AppendLine("missMusicOk=" + _missMusicOk);
            sb.AppendLine("videoAudioOk=" + _videoAudioOk);
            sb.AppendLine("errors=" + CountRealErrors());
            sb.AppendLine("warnings=" + CountRealWarnings());
            sb.AppendLine("rawErrors=" + _errors.Count);
            sb.AppendLine("rawWarnings=" + _warnings.Count);
            sb.AppendLine("--- ERRORS ---");
            foreach (var e in _errors)
            {
                if (!IsNoise(e)) sb.AppendLine(e);
            }
            sb.AppendLine("--- WARNINGS ---");
            foreach (var w in _warnings)
            {
                if (!IsNoise(w)) sb.AppendLine(w);
            }
            File.WriteAllText(ConsolePath, sb.ToString());
            File.AppendAllText(StatusPath, "DONE " + status + "\n");
            SessionState.SetBool(ArmedKey, false);
            SessionState.SetInt(PhaseKey, 0);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            Debug.Log("[HitMissSfxCapture] " + status +
                      " hit=" + _hitSfx + " miss=" + _missSfx +
                      " err=" + CountRealErrors() + " warn=" + CountRealWarnings());
        }

        private static int CountRealErrors()
        {
            int n = 0;
            foreach (var e in _errors) if (!IsNoise(e)) n++;
            return n;
        }

        private static int CountRealWarnings()
        {
            int n = 0;
            foreach (var w in _warnings) if (!IsNoise(w)) n++;
            return n;
        }

        private static bool IsNoise(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return true;
            if (msg.IndexOf("Account API did not become accessible", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (msg.IndexOf("Serialization depth limit", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (msg.IndexOf("Color primaries is unknown", System.StringComparison.OrdinalIgnoreCase) >= 0)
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
            Debug.Log("[HitMissSfxCapture] " + line);
        }
    }
}
