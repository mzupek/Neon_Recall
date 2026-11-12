using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NeonRecall.IndieForge;

namespace NeonRecall.Shell.GateHack
{
    /// <summary>
    /// Adventure-only Gate Drone lock-hack battle.
    /// Intro → for each lock: Watch → Input → Hit/Miss → Finisher/Defeat → Results.
    /// Moments prefer Forge storyboard/export assets; code only fills true gaps.
    /// </summary>
    public class GateHackBattleSession : MonoBehaviour, IBattleSession
    {
        private ShellBattleHost _host;
        private ShellHud _hud;
        private ForgeExportLoader _loader;
        private GateHackTuning _tuning;
        private StoryboardPlayer _player;
        private GatePadView _pad;
        private LockStripView _locks;
        private RectTransform _uiRoot;

        private int _heroHp;
        private int _locksOpened;
        private int _inputIndex;
        private List<int> _currentPattern = new List<int>();
        private bool _acceptingInput;
        private bool _missed;
        private bool _running;
        private Coroutine _flow;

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
            _loader = ForgeExportLoader.LoadOrThrow();
            _tuning = GateHackTuning.CreateDefault();
            _hud = _host.Hud;
            _heroHp = _tuning.heroMaxHp;
            _locksOpened = 0;
            _running = true;

            EnsureUiRoot();
            _player = StoryboardPlayer.Create(_uiRoot, _loader);
            _locks = LockStripView.Create(_uiRoot, _loader);
            _pad = GatePadView.Create(_uiRoot, _loader);
            _pad.OnButtonPressed += OnPadButton;
            _pad.SetInputEnabled(false);

            SyncHud();
            _flow = StartCoroutine(RunBattle());
        }

        public void Tick() { }

        public void OnPadPressed(int buttonNumber)
        {
            if (!_acceptingInput || !_running) return;
            _pad.HandlePress(buttonNumber);
        }

        public void End()
        {
            _running = false;
            _acceptingInput = false;
            if (_flow != null) StopCoroutine(_flow);
            _player?.StopAll();
        }

        private IEnumerator RunBattle()
        {
            _hud.ShowCallout("BATTLE AT THE GATE");
            yield return PlayNamedShot("Establish");
            yield return PlayVsIntro();

            // World 3 loop for the lock-hack phase (Resources mirror for device-safe load).
            var world3 = _loader.LoadProjectAudio("Audio/Music/Synth_Sunset_World_3_loop");
            if (world3 == null)
            {
                world3 = _loader.LoadProjectAudio("Assets/Audio/Music/Worlds/Synth Sunset_World_3_loop.mp3");
            }
            if (world3 != null) _player.PlayMusic(world3, true);

            while (_locksOpened < _tuning.lockCount && _heroHp > 0)
            {
                BuildPatternForLock(_locksOpened);
                _hud.SetRound(_locksOpened + 1, _tuning.lockCount);
                _hud.ShowCallout("WATCH");
                yield return PlayWatch();

                _hud.ShowCallout("YOUR TURN");
                yield return PlayInput();

                if (!_running) yield break;

                if (!_missed && _inputIndex >= _currentPattern.Count)
                {
                    yield return PlayHitUnlock();
                }
                else
                {
                    yield return PlayMiss();
                    if (_heroHp <= 0)
                    {
                        yield return PlayDefeat();
                        _host.ReportLoss();
                        yield break;
                    }
                }
            }

            yield return PlayFinisher();
            _host.ReportWin();
        }

        private IEnumerator PlayNamedShot(string name, bool preserveFighters = false)
        {
            var shot = _loader.GetShotByNameOrThrow(name);
            yield return _player.PlayShot(shot, honorDuration: true, preserveFighters: preserveFighters);
        }

        private IEnumerator PlayVsIntro()
        {
            // Authored: vs_intro.png bg, hero/drone ready poses, VS text, World_2 music, shake.
            // Gap fill: versus preset exists in sidecar but is not keyed on the shot — inject at runtime.
            var vs = _loader.GetShotByNameOrThrow("VS Intro");
            StoryboardPlayer.EnsureEffect(vs, _loader.FindPresetByType("versus"), 0.05f);
            yield return _player.PlayShot(vs, honorDuration: true);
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

            if (_loader.ShotsByName.TryGetValue("Watch Pattern", out var watch) && watch != null)
            {
                yield return _player.PlayShot(watch, honorDuration: false);
            }

            foreach (var step in _currentPattern)
            {
                _pad.FlashLit(step, _tuning.watchStepDelay * 0.8f);
                _pad.PlayButtonAudio(step);
                yield return new WaitForSeconds(_tuning.watchStepDelay);
            }
            yield return new WaitForSeconds(0.25f);
        }

        private IEnumerator PlayInput()
        {
            _pad.ResetAllIdle();
            _inputIndex = 0;
            _missed = false;
            _acceptingInput = true;
            _pad.SetInputEnabled(true);

            while (_running && _acceptingInput && !_missed && _inputIndex < _currentPattern.Count && _heroHp > 0)
            {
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
            // Authored Hit shot already carries hit clip + Arcade_Pulse SFX. Do not reassign clip.
            // Gap: Hit has no character layers / FX keys — apply export poses + authored presets.
            _locks.SetUnlocking(_locksOpened);
            _player.SetCharacterPose(_loader.HeroCharacterId, "success", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "hurt", false);
            StoryboardPlayer.EnsureEffect(
                _loader.GetShotByNameOrThrow("Hit"),
                _loader.FindPresetByType("zoom_punch"),
                0.05f);
            StoryboardPlayer.EnsureEffect(
                _loader.GetShotByNameOrThrow("Hit"),
                _loader.FindPresetByType("flash"),
                0.08f);

            yield return PlayNamedShot("Hit", preserveFighters: true);

            _locksOpened++;
            _locks.SetOpened(_locksOpened);
            _hud.SetLocksOpened(_locksOpened);
            SyncHud();
            yield return new WaitForSeconds(_tuning.betweenLockDelay);
        }

        private IEnumerator PlayMiss()
        {
            // Authored Miss shot: intro-tagged clip, shake preset, Ethereal audio.
            _hud.ShowCallout("MISS");
            _heroHp = Mathf.Max(0, _heroHp - _tuning.missDamage);
            SyncHud();
            _locks.ShowFault(true);
            _player.SetCharacterPose(_loader.HeroCharacterId, "hurt", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "success", false);

            yield return PlayNamedShot("Miss", preserveFighters: true);

            _inputIndex = 0;
            _pad.ResetAllIdle();
            yield return new WaitForSeconds(0.4f);
            _locks.ShowFault(_heroHp <= _tuning.heroMaxHp * 0.3f);
        }

        private IEnumerator PlayFinisher()
        {
            // Authored: finisher_ko.png, freeze+shake presets, Arcade_Pulse, victory text.
            _player.SetCharacterPose(_loader.HeroCharacterId, "win", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "defeat", false);
            _hud.ShowCallout("GATE OPEN");
            yield return PlayNamedShot("Finisher KO", preserveFighters: true);
        }

        private IEnumerator PlayDefeat()
        {
            // Authored: defeat.png, shake, Ethereal audio, "Mission Failed" text.
            _player.SetCharacterPose(_loader.HeroCharacterId, "defeat", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "win", false);
            _hud.ShowCallout("MISSION FAILED");
            yield return PlayNamedShot("Defeat", preserveFighters: true);
        }

        private void SyncHud()
        {
            _hud.SetHeroHp(_heroHp, _tuning.heroMaxHp);
            _hud.SetLocksOpened(_locksOpened);
            _hud.SetRound(Mathf.Min(_locksOpened + 1, _tuning.lockCount), _tuning.lockCount);
            Game.Modes.GameFlowManager.Instance.SetPlayerHp(_heroHp);
        }

        private void EnsureUiRoot()
        {
            var canvas = GameObject.Find("BattleCanvas");
            if (canvas == null)
            {
                canvas = new GameObject("BattleCanvas");
                var c = canvas.AddComponent<Canvas>();
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                c.sortingOrder = 50;
                canvas.AddComponent<UnityEngine.UI.CanvasScaler>();
                canvas.AddComponent<UnityEngine.UI.GraphicRaycaster>();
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
