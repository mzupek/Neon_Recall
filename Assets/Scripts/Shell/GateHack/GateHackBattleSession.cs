using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NeonRecall.IndieForge;

namespace NeonRecall.Shell.GateHack
{
    /// <summary>
    /// Adventure-only Gate Drone lock-hack battle.
    /// Intro → for each lock: Watch → Input → Hit/Miss → Finisher/Defeat → Results.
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
            var keypadPress = ResolveKeypadPress();
            _pad = GatePadView.Create(_uiRoot, _loader, keypadPress);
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
            // Intro: Establish then VS (with filled gaps).
            _hud.ShowCallout("BATTLE AT THE GATE");
            yield return PlayNamedShot("Establish");

            yield return PlayVsIntroFilled();

            // World 3 loop for the lock-hack phase (not packed in Forge export).
            var world3 = _loader.LoadProjectAudio("Assets/Audio/Music/Worlds/Synth Sunset_World_3_loop.mp3");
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

        private IEnumerator PlayNamedShot(string name)
        {
            var shot = _loader.GetShotByNameOrThrow(name);
            yield return _player.PlayShot(shot, honorDuration: true);
        }

        private IEnumerator PlayVsIntroFilled()
        {
            // Fill storyboard gap: intro clip + versus slide-in/flash + fighter poses.
            if (!_loader.ShotsByName.TryGetValue("VS Intro", out var vs) || vs == null)
            {
                Debug.LogWarning("[GateHack] VS Intro missing");
                yield return new WaitForSeconds(1f);
                yield break;
            }

            foreach (var clip in _loader.Clips.Values)
            {
                if (clip.moment == "intro")
                {
                    vs.background = vs.background ?? new StoryboardBackground();
                    vs.background.clipId = clip.id;
                    break;
                }
            }

            _player.SetCharacterPose(_loader.HeroCharacterId, "ready", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "ready", false);
            StartCoroutine(_player.PlayVersusIntro(1.0f));
            var world2 = _loader.FindAudioByNameContains("World_2");
            if (world2 != null) _player.PlayMusic(world2, true);
            yield return _player.PlayShot(vs, honorDuration: true);
            _player.SetCharacterPose(_loader.HeroCharacterId, "success", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "success", false);
            yield return _player.PlayShake(12f, 0.35f);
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
                    // Grow beyond seed with deterministic extras for lock 2/3.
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

            // Live pattern playback with correct tones (button 5 = Tone 05).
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
            _locks.SetUnlocking(_locksOpened);
            _player.SetCharacterPose(_loader.HeroCharacterId, "success", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "hurt", false);
            StartCoroutine(_player.PlayZoomPunch(1.15f, 0.18f));
            StartCoroutine(_player.PlayFlash(0.18f, 0.75f));

            if (_loader.ShotsByName.TryGetValue("Hit", out var hit) && hit != null)
            {
                foreach (var clip in _loader.Clips.Values)
                {
                    if (clip.moment == "hit")
                    {
                        hit.background = hit.background ?? new StoryboardBackground();
                        hit.background.clipId = clip.id;
                        break;
                    }
                }
                yield return _player.PlayShot(hit, honorDuration: true);
            }
            else
            {
                yield return new WaitForSeconds(0.8f);
            }

            _locksOpened++;
            _locks.SetOpened(_locksOpened);
            _hud.SetLocksOpened(_locksOpened);
            SyncHud();
            yield return new WaitForSeconds(_tuning.betweenLockDelay);
        }

        private IEnumerator PlayMiss()
        {
            _hud.ShowCallout("MISS");
            _heroHp = Mathf.Max(0, _heroHp - _tuning.missDamage);
            SyncHud();
            _locks.ShowFault(true);
            _player.SetCharacterPose(_loader.HeroCharacterId, "hurt", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "success", false);
            yield return _player.PlayShake(18f, 0.45f);

            // Opened locks stay open; only current lock input resets.
            _inputIndex = 0;
            _pad.ResetAllIdle();
            yield return new WaitForSeconds(0.4f);
            _locks.ShowFault(_heroHp <= _tuning.heroMaxHp * 0.3f);
        }

        private IEnumerator PlayFinisher()
        {
            _player.SetCharacterPose(_loader.HeroCharacterId, "win", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "defeat", false);
            _hud.ShowCallout("GATE OPEN");
            if (_loader.ShotsByName.TryGetValue("Finisher KO", out var finisher) && finisher != null)
            {
                yield return _player.PlayShot(finisher, true);
            }
            else
            {
                yield return _player.PlayShake(28f, 0.5f);
                yield return new WaitForSeconds(1f);
            }
        }

        private IEnumerator PlayDefeat()
        {
            _player.SetCharacterPose(_loader.HeroCharacterId, "defeat", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "win", false);
            _hud.ShowCallout("MISSION FAILED");
            if (_loader.ShotsByName.TryGetValue("Defeat", out var defeat) && defeat != null)
            {
                yield return _player.PlayShot(defeat, true);
            }
            else
            {
                yield return _player.PlayShake(16f, 0.5f);
                yield return new WaitForSeconds(1f);
            }
        }

        private void SyncHud()
        {
            _hud.SetHeroHp(_heroHp, _tuning.heroMaxHp);
            _hud.SetLocksOpened(_locksOpened);
            _hud.SetRound(Mathf.Min(_locksOpened + 1, _tuning.lockCount), _tuning.lockCount);
            Game.Modes.GameFlowManager.Instance.SetPlayerHp(_heroHp);
        }

        private AudioClip ResolveKeypadPress()
        {
            // Not packed in Forge export — use project SFX.
            var clip = _loader.LoadProjectAudio("Assets/Audio/SFX/PowerUps/SFX_UnlockNotification.mp3");
            if (clip == null) clip = _loader.LoadProjectAudio("Assets/Audio/SFX/PowerUps/SFX_ThemeTransition.mp3");
            return clip;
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
