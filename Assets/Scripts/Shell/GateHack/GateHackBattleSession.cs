using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NeonRecall.IndieForge;
using NeonRecall.Shell.Framework;

namespace NeonRecall.Shell.GateHack
{
    public enum GateHackPhase
    {
        Boot,
        Establish,
        VsIntro,
        Watch,
        YourTurn,
        Hit,
        Miss,
        Finisher,
        Defeat,
        Results
    }

    /// <summary>
    /// Adventure-only Gate Drone lock-hack battle driven by a strict phase timeline.
    /// Only the current phase's elements are visible.
    /// </summary>
    public class GateHackBattleSession : MonoBehaviour, IBattleSession
    {
        public static GateHackBattleSession Active { get; private set; }

        private ShellBattleHost _host;
        private ShellHud _hud;
        private ForgeExportLoader _loader;
        private GateHackTuning _tuning;
        private StoryboardPlayer _player;
        private GatePadView _pad;
        private LockStripView _locks;
        private RectTransform _uiRoot;
        private ShellMusicService _music;
        private CuePlayer _cues;

        private int _heroHp;
        private int _locksOpened;
        private int _inputIndex;
        private List<int> _currentPattern = new List<int>();
        private bool _acceptingInput;
        private bool _missed;
        private bool _running;
        private bool _forceMissOnce;
        private Coroutine _flow;

        public GateHackPhase Phase { get; private set; } = GateHackPhase.Boot;
        public int LocksOpened => _locksOpened;
        public int HeroHp => _heroHp;
        public IReadOnlyList<int> CurrentPattern => _currentPattern;

        public static GateHackBattleSession Create(ShellBattleHost host)
        {
            var go = new GameObject("GateHackBattleSession");
            go.transform.SetParent(host.transform, false);
            var session = go.AddComponent<GateHackBattleSession>();
            session._host = host;
            return session;
        }

        public void Begin()
        {
            Active = this;
            Time.timeScale = 1f;
            _loader = ForgeExportLoader.LoadOrThrow();
            _tuning = GateHackTuning.CreateDefault();
            _hud = _host.Hud;
            _music = ShellMusicService.Ensure();
            _music.SilenceForeignAudio();
            _heroHp = _tuning.heroMaxHp;
            _locksOpened = 0;
            _running = true;

            EnsureUiRoot();
            _player = StoryboardPlayer.Create(_uiRoot, _loader);
            _cues = CuePlayer.Create(_uiRoot);
            _locks = LockStripView.Create(_uiRoot, _loader);
            _pad = GatePadView.Create(_uiRoot, _loader);
            _pad.OnButtonPressed += OnPadButton;
            _pad.SetInputEnabled(false);
            _pad.SetVisible(false);
            _locks.SetVisible(false);
            _hud.SetVisible(false, immediate: true);
            _player.SetFightersVisible(false);

            SyncHud();
            _flow = StartCoroutine(RunBattle());
        }

        public void Tick() { }

        public void OnPadPressed(int buttonNumber)
        {
            if (!_acceptingInput || !_running) return;
            _pad.HandlePress(buttonNumber);
        }

        /// <summary>Test helper: next YourTurn intentionally misses the first press.</summary>
        public void DebugForceMissOnce() => _forceMissOnce = true;

        /// <summary>Test helper: inject the next expected pad digit.</summary>
        public void DebugPressExpected()
        {
            if (!_acceptingInput || _inputIndex >= _currentPattern.Count) return;
            OnPadPressed(_currentPattern[_inputIndex]);
        }

        /// <summary>Test helper: inject a wrong pad digit.</summary>
        public void DebugPressWrong()
        {
            if (!_acceptingInput || _inputIndex >= _currentPattern.Count) return;
            int expected = _currentPattern[_inputIndex];
            int wrong = expected == 9 ? 1 : expected + 1;
            OnPadPressed(wrong);
        }

        public void End()
        {
            _running = false;
            _acceptingInput = false;
            if (_flow != null) StopCoroutine(_flow);
            _player?.StopAll();
            if (Active == this) Active = null;
        }

        private IEnumerator RunBattle()
        {
            // 1) Establish — cinematic only.
            SetPhase(GateHackPhase.Establish);
            ShowPhaseUi(showStory: true, showPad: false, showLocks: false, showHud: false, showFighters: false);
            Debug.Log("[GateHack] Establish begin");
            yield return PlayNamedShot("Establish", durationOverride: 2.2f);
            Debug.Log("[GateHack] Establish end");

            // 2) VS Intro — hero + drone + bg, ~2–3s, World 2 music.
            SetPhase(GateHackPhase.VsIntro);
            ShowPhaseUi(showStory: true, showPad: false, showLocks: false, showHud: false, showFighters: true);
            _player.SetCharacterPose(_loader.HeroCharacterId, "ready", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "ready", false);
            _player.LayoutVersusFighters();
            yield return StartCoroutine(StartVsMusic());
            yield return PlayVsIntro();

            // Reveal battle chrome, switch to World 3 for lock phase.
            // Use Establish plate (no painted fighters) so pose sprites read clearly.
            _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
            ShowPhaseUi(showStory: true, showPad: true, showLocks: true, showHud: true, showFighters: true);
            _player.LayoutBattleFighters();
            _player.SetCharacterPose(_loader.HeroCharacterId, "ready", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "ready", false);
            yield return StartCoroutine(StartLockMusic());

            while (_locksOpened < _tuning.lockCount && _heroHp > 0)
            {
                BuildPatternForLock(_locksOpened);
                _hud.SetRound(_locksOpened + 1, _tuning.lockCount);

                SetPhase(GateHackPhase.Watch);
                ShowPhaseUi(showStory: true, showPad: true, showLocks: true, showHud: true, showFighters: true);
                _hud.ShowCallout("WATCH");
                yield return PlayWatch();

                SetPhase(GateHackPhase.YourTurn);
                _hud.ShowCallout("YOUR TURN");
                yield return PlayInput();

                if (!_running) yield break;

                if (!_missed && _inputIndex >= _currentPattern.Count)
                {
                    SetPhase(GateHackPhase.Hit);
                    yield return PlayHitUnlock();
                }
                else
                {
                    SetPhase(GateHackPhase.Miss);
                    yield return PlayMiss();
                    if (_heroHp <= 0)
                    {
                        SetPhase(GateHackPhase.Defeat);
                        yield return PlayDefeat();
                        SetPhase(GateHackPhase.Results);
                        _host.ReportLoss();
                        yield break;
                    }
                }
            }

            SetPhase(GateHackPhase.Finisher);
            yield return PlayFinisher();
            SetPhase(GateHackPhase.Results);
            _host.ReportWin();
        }

        private void SetPhase(GateHackPhase phase)
        {
            Phase = phase;
            Debug.Log($"[GateHack] Phase → {phase} locks={_locksOpened} hp={_heroHp}");
        }

        private void ShowPhaseUi(bool showStory, bool showPad, bool showLocks, bool showHud, bool showFighters)
        {
            if (_player != null && _player.RootGroup != null)
            {
                _player.RootGroup.alpha = showStory ? 1f : 0f;
            }
            _pad?.SetVisible(showPad);
            _locks?.SetVisible(showLocks);
            _hud?.SetVisible(showHud, immediate: true);
            _player?.SetFightersVisible(showFighters);
        }

        private IEnumerator StartVsMusic()
        {
            var battle = ResolveBattleMusic();
            if (battle != null)
            {
                _music.PlayMusicImmediate(battle, loop: true);
            }
            yield break;
        }

        private IEnumerator StartLockMusic()
        {
            // Keep the single World 1 battle bed — no second track.
            if (_music.IsBattleMusicPlaying)
            {
                yield break;
            }
            var battle = ResolveBattleMusic();
            if (battle != null)
            {
                _music.PlayMusicImmediate(battle, loop: true);
            }
            yield break;
        }

        private AudioClip ResolveBattleMusic()
        {
            var clip = _loader.FindAudioByNameContains("Neon_Circuitry_World_1");
            if (clip == null) clip = _loader.FindAudioByNameContains("Circuitry");
            if (clip == null) clip = _loader.LoadProjectAudio("Audio/Music/Neon_Circuitry_World_1_loop");
            if (clip == null)
            {
                clip = _loader.LoadProjectAudio("Assets/Audio/Music/Worlds/Neon_Circuitry_World_1_loop.mp3");
            }
            return clip;
        }

        private IEnumerator PlayNamedShot(string name, float? durationOverride = null)
        {
            // durationOverride ignored — cues never auto-advance on timers/clip end.
            var shot = _loader.GetShotByNameOrThrow(name);
            _music.StopSfxImmediate();
            yield return _cues.PlayAndHold(
                name,
                _player.PlayCueContent(shot, ignoreAuthoredCamera: true),
                CuePlayer.DefaultInputDebounceSec,
                onEnterHold: () =>
                {
                    _player.StopTimelinesKeepFrame();
                    _player.FreezeVideoAtCurrentFrame();
                },
                onDismiss: () =>
                {
                    StartCoroutine(_music.StopSfxFade(0.12f));
                });
        }

        private IEnumerator PlayVsIntro()
        {
            var vs = _loader.GetShotByNameOrThrow("VS Intro");
            StoryboardPlayer.EnsureEffect(vs, _loader.FindPresetByType("versus"), 0.05f);
            yield return PlayNamedShot("VS Intro");
        }

        private void BuildPatternForLock(int lockIndex)
        {
            int length = _tuning.PatternLengthForLock(lockIndex);
            _currentPattern.Clear();
            for (int i = 0; i < length; i++)
            {
                if (i < _tuning.authoredPatternSeed.Length)
                {
                    _currentPattern.Add(_tuning.authoredPatternSeed[i]);
                }
                else
                {
                    int[] extras = { 3, 9, 2, 8, 4 };
                    _currentPattern.Add(extras[(i - _tuning.authoredPatternSeed.Length) % extras.Length]);
                }
            }
            _inputIndex = 0;
            Debug.Log($"[GateHack] Lock {lockIndex + 1} pattern: {string.Join("-", _currentPattern)}");
        }

        private IEnumerator PlayWatch()
        {
            _pad.SetInputEnabled(false);
            _pad.ResetAllIdle();
            _acceptingInput = false;
            _player.SetCharacterPose(_loader.HeroCharacterId, "ready", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "ready", false);
            _player.LayoutBattleFighters();

            // Keep fighters; do not wipe the battle layout with Watch Pattern character layers.
            foreach (var step in _currentPattern)
            {
                _pad.FlashLit(step, _tuning.watchStepDelay * 0.8f);
                _pad.PlayButtonAudio(step);
                yield return new WaitForSecondsRealtime(_tuning.watchStepDelay);
            }
            yield return new WaitForSecondsRealtime(0.25f);
        }

        private IEnumerator PlayInput()
        {
            _pad.ResetAllIdle();
            _inputIndex = 0;
            _missed = false;
            _acceptingInput = true;
            _pad.SetInputEnabled(true);
            _pad.SetVisible(true);

            while (_running && _acceptingInput && !_missed && _inputIndex < _currentPattern.Count && _heroHp > 0)
            {
                if (_forceMissOnce)
                {
                    _forceMissOnce = false;
                    DebugPressWrong();
                }
                yield return null;
            }

            _pad.SetInputEnabled(false);
            _acceptingInput = false;
        }

        private void OnPadButton(int button)
        {
            if (!_acceptingInput || _missed) return;
            if (_inputIndex < 0 || _inputIndex >= _currentPattern.Count) return;

            int expected = _currentPattern[_inputIndex];
            if (button == expected)
            {
                _inputIndex++;
                if (_inputIndex >= _currentPattern.Count)
                {
                    _acceptingInput = false;
                }
            }
            else
            {
                _missed = true;
                _acceptingInput = false;
            }
        }

        private IEnumerator PlayHitUnlock()
        {
            _locks.SetUnlocking(_locksOpened);
            _player.SetCharacterPose(_loader.HeroCharacterId, "success", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "hurt", false);
            _player.LayoutBattleFighters();

            var hit = _loader.GetShotByNameOrThrow("Hit");
            StoryboardPlayer.EnsureEffect(hit, _loader.FindPresetByType("zoom_punch"), 0.05f);
            StoryboardPlayer.EnsureEffect(hit, _loader.FindPresetByType("flash"), 0.08f);
            yield return PlayNamedShot("Hit");
            _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");

            _locksOpened++;
            _locks.SetOpened(_locksOpened);
            _hud.SetLocksOpened(_locksOpened);
            SyncHud();
            _player.SetCharacterPose(_loader.HeroCharacterId, "ready", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "ready", false);
            _player.LayoutBattleFighters();
            yield return new WaitForSecondsRealtime(_tuning.betweenLockDelay);
        }

        private IEnumerator PlayMiss()
        {
            _hud.ShowCallout("MISS");
            _heroHp = Mathf.Max(0, _heroHp - _tuning.missDamage);
            SyncHud();
            _locks.ShowFault(true);
            _player.SetCharacterPose(_loader.HeroCharacterId, "hurt", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "success", false);
            _player.LayoutBattleFighters();

            yield return PlayNamedShot("Miss");
            _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");

            _inputIndex = 0;
            _pad.ResetAllIdle();
            _player.SetCharacterPose(_loader.HeroCharacterId, "ready", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "ready", false);
            _player.LayoutBattleFighters();
            yield return new WaitForSecondsRealtime(0.4f);
            _locks.ShowFault(_heroHp <= _tuning.heroMaxHp * 0.3f);
        }

        private IEnumerator PlayFinisher()
        {
            _player.SetCharacterPose(_loader.HeroCharacterId, "win", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "defeat", false);
            _player.LayoutVersusFighters();
            _hud.ShowCallout("GATE OPEN");
            _pad.SetVisible(false);
            yield return PlayNamedShot("Finisher KO");
        }

        private IEnumerator PlayDefeat()
        {
            _player.SetCharacterPose(_loader.HeroCharacterId, "defeat", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "win", false);
            _player.LayoutVersusFighters();
            _hud.ShowCallout("MISSION FAILED");
            _pad.SetVisible(false);
            yield return PlayNamedShot("Defeat");
        }

        private void SyncHud()
        {
            _hud.SetHeroHp(_heroHp, _tuning.heroMaxHp);
            _hud.SetLocksOpened(_locksOpened);
            _hud.SetRound(Mathf.Min(_locksOpened + 1, _tuning.lockCount), _tuning.lockCount);
            if (Game.Modes.GameFlowManager.Instance != null)
            {
                Game.Modes.GameFlowManager.Instance.SetPlayerHp(_heroHp);
            }
        }

        private void EnsureUiRoot()
        {
            var canvas = GameObject.Find("BattleCanvas");
            if (canvas == null)
            {
                canvas = new GameObject("BattleCanvas");
                var c = canvas.AddComponent<Canvas>();
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                c.sortingOrder = 200;
                var scaler = canvas.AddComponent<UnityEngine.UI.CanvasScaler>();
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                canvas.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            }
            else
            {
                var c = canvas.GetComponent<Canvas>();
                if (c != null) c.sortingOrder = Mathf.Max(c.sortingOrder, 200);
            }

            var root = new GameObject("GateHackUI");
            root.transform.SetParent(canvas.transform, false);
            _uiRoot = root.AddComponent<RectTransform>();
            _uiRoot.anchorMin = Vector2.zero;
            _uiRoot.anchorMax = Vector2.one;
            _uiRoot.offsetMin = Vector2.zero;
            _uiRoot.offsetMax = Vector2.zero;
        }
    }
}
