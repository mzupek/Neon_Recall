using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NeonRecall.IndieForge;
using NeonRecall.Shell.GateHack;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Gate Drone presentation: persistent fighters + storyboard shot cues.
    /// Does not own win/loss or pattern rules — only reacts to seam events.
    /// </summary>
    public sealed class StoryboardBattlePresenter : MonoBehaviour, IEncounterPresenter
    {
        private const float HitCueDuration = 1.25f;
        private const float MissCueDuration = 1.25f;
        private const float FinisherDuration = 2.0f;
        private const float DefeatDuration = 2.0f;
        private const float PoseFlashHold = 0.85f;

        private ForgeExportLoader _loader;
        private StoryboardPlayer _player;
        private ShellMusicService _music;
        private Coroutine _cueRoutine;
        private Coroutine _poseRestore;
        private bool _cuePlaying;
        private bool _skipRequested;
        private bool _bootDone;
        private bool _lockMusicStarted;

        public bool IsCuePlaying => _cuePlaying;
        public StoryboardPlayer Player => _player;

        public static StoryboardBattlePresenter Create(Transform parent, ForgeExportLoader loader)
        {
            var go = new GameObject("StoryboardBattlePresenter");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var presenter = go.AddComponent<StoryboardBattlePresenter>();
            presenter._loader = loader;
            presenter._player = StoryboardPlayer.Create(go.transform, loader);
            presenter._music = ShellMusicService.Ensure();
            presenter._music.SilenceForeignAudio();
            return presenter;
        }

        public void OnEncounterBoot(EncounterConfig config)
        {
            FixWideWorldCamera();
            _player.ResetCameraWide();
            _player.EnsurePersistentFighters();
            _player.SetCharacterPose(_loader.HeroCharacterId, "ready", true);
            _player.SetCharacterPose(_loader.DroneCharacterId, "ready", false);
            _player.LayoutBattleFighters();
            _player.SetFightersVisible(true);
            // Establish plate so fighters read clearly (no painted crowd).
            _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
            Debug.Log("[StoryboardBattlePresenter] Boot — fighters visible, wide camera");
        }

        public void OnWatchStart(IReadOnlyList<int> pattern, int lockIndex)
        {
            ApplyWatchStyling();
            SetIdlePoses();
            EnsureLockMusic();
        }

        public void OnTilePlayed(int tile, int index) { }

        public void OnInputExpected()
        {
            ApplyInputStyling();
            SetIdlePoses();
        }

        public void OnCorrect(int tile, int index) { }

        public void OnMiss(int expected, int actual, int heroHpAfter)
        {
            QueueCue(PlayMissCue());
        }

        public void OnLockOpened(int opened, int total)
        {
            // Final lock is owned by OnWin (Finisher KO) — skip Hit so cues don't stack.
            if (opened >= total) return;
            QueueCue(PlayHitCue());
        }

        public void OnWin()
        {
            QueueCue(PlayWinCue());
        }

        public void OnLose()
        {
            QueueCue(PlayLoseCue());
        }

        public void OnPausedChanged(bool paused) { }

        public void PlayStoryboard(string refId)
        {
            if (string.IsNullOrEmpty(refId)) return;
            try
            {
                var shot = _loader.GetShotByNameOrThrow(refId);
                QueueCue(_player.PlayShot(shot, honorDuration: true, ignoreAuthoredCamera: true));
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[StoryboardBattlePresenter] PlayStoryboard({refId}): {ex.Message}");
            }
        }

        public void PlayCutscene(string clipRef) { }

        public void SetCamera(string presetRef) { }

        public IEnumerator CoPlayBootIntro()
        {
            if (_bootDone) yield break;
            _bootDone = true;
            _cuePlaying = true;
            _skipRequested = false;

            try
            {
                // Cues from storyboard d43c1c66 — skippable; logic starts after hand-off to WATCH.
                yield return PlaySkippableShot(PresentationShotCues.Establish, 2.2f, showVersusLayout: false);
                if (!_skipRequested)
                {
                    yield return StartCoroutine(StartVsMusicSkippable());
                }
                if (!_skipRequested)
                {
                    yield return PlaySkippableShot(PresentationShotCues.VsIntro, 2.6f, showVersusLayout: true);
                }
            }
            finally
            {
                // Hand off to battle staging — fighters stay visible.
                _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
                _player.LayoutBattleFighters();
                SetIdlePoses();
                _player.SetFightersVisible(true);
                _player.ResetCameraWide();
                EnsureLockMusic();
                _cuePlaying = false;
            }
        }

        public IEnumerator CoAwaitPendingCue()
        {
            while (_cuePlaying) yield return null;
        }

        /// <summary>Test/automation: request skip of the current boot shot.</summary>
        public void DebugRequestSkip() => _skipRequested = true;

        /// <summary>
        /// Test/automation: hard-stop boot/cues and restore battle staging.
        /// Used when a PlayMode harness cannot rely on soft skip alone.
        /// </summary>
        public void DebugForceEndBoot()
        {
            _skipRequested = true;
            _bootDone = true;
            if (_cueRoutine != null)
            {
                StopCoroutine(_cueRoutine);
                _cueRoutine = null;
            }
            StopAllCoroutines();
            _player?.StopAll();
            _player?.SetStillBackground("backgrounds/1793895282747-01_establish.png");
            _player?.LayoutBattleFighters();
            SetIdlePoses();
            _player?.SetFightersVisible(true);
            _player?.ResetCameraWide();
            EnsureLockMusic();
            _cuePlaying = false;
        }

        public bool DebugFightersVisible()
        {
            return _player != null &&
                   _player.HeroImage != null && _player.HeroImage.gameObject.activeInHierarchy &&
                   _player.DroneImage != null && _player.DroneImage.gameObject.activeInHierarchy &&
                   _player.HeroImage.color.a > 0.9f;
        }

        private void QueueCue(IEnumerator routine)
        {
            if (_cueRoutine != null) StopCoroutine(_cueRoutine);
            _cueRoutine = StartCoroutine(RunCue(routine));
        }

        private IEnumerator RunCue(IEnumerator routine)
        {
            _cuePlaying = true;
            yield return routine;
            _cuePlaying = false;
            _cueRoutine = null;
        }

        private IEnumerator PlaySkippableShot(string shotName, float duration, bool showVersusLayout)
        {
            StoryboardShot shot = null;
            try { shot = _loader.GetShotByNameOrThrow(shotName); }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[StoryboardBattlePresenter] missing shot {shotName}: {ex.Message}");
                yield break;
            }

            if (showVersusLayout)
            {
                _player.LayoutVersusFighters();
                SetIdlePoses();
                _player.SetFightersVisible(true);
                StoryboardPlayer.EnsureEffect(shot, _loader.FindPresetByType("versus"), 0.05f);
            }
            else
            {
                _player.SetFightersVisible(true);
                SetIdlePoses();
            }

            _skipRequested = false;
            var play = StartCoroutine(_player.PlayShot(shot, honorDuration: true, durationOverride: duration, ignoreAuthoredCamera: true));
            float t = 0f;
            while (t < duration)
            {
                if (_skipRequested || WasSkipPressed())
                {
                    _skipRequested = true;
                    _player.StopAll();
                    break;
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            if (play != null) StopCoroutine(play);
            _player.ResetCameraWide();
        }

        private IEnumerator PlayHitCue()
        {
            ApplyPosePair(heroSlot: "success", droneSlot: "hurt");
            _player.LayoutBattleFighters();

            StoryboardShot shot = TryGetShot(PresentationShotCues.Hit);
            if (shot != null)
            {
                StoryboardPlayer.EnsureEffect(shot, _loader.FindPresetByType("flash"), 0.08f);
                bool hasClip = shot.background != null && !string.IsNullOrEmpty(shot.background.clipId);
                if (!hasClip)
                {
                    Debug.LogWarning("[StoryboardBattlePresenter] Hit shot has no clip — pose+flash fallback");
                }
                else if (shot.background.clipId != PresentationShotCues.HitClipId)
                {
                    Debug.Log($"[StoryboardBattlePresenter] Hit clip {shot.background.clipId} (Forge re-export)");
                }

                // Cap punch at 1.1x / 0.3s (ignore authored zoom keys).
                yield return StartCoroutine(PlayShotWithCameraFx(shot, HitCueDuration, punch: true, shake: false));
            }
            else
            {
                yield return _player.PlayFlash(0.15f, 0.7f);
                yield return _player.PlayZoomPunch(
                    PresentationCameraTuning.HitPunchScale,
                    PresentationCameraTuning.HitPunchDurationSec);
                yield return new WaitForSecondsRealtime(PoseFlashHold);
            }

            _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
            SetIdlePoses();
            _player.LayoutBattleFighters();
            _player.ResetCameraWide();
        }

        private IEnumerator PlayMissCue()
        {
            ApplyPosePair(heroSlot: "hurt", droneSlot: "success");
            _player.LayoutBattleFighters();

            StoryboardShot shot = TryGetShot(PresentationShotCues.Miss);
            if (shot != null)
            {
                bool hasClip = shot.background != null && !string.IsNullOrEmpty(shot.background.clipId);
                if (!hasClip)
                {
                    Debug.LogWarning("[StoryboardBattlePresenter] Miss shot has no clip — pose+shake fallback");
                }
                else if (shot.background.clipId == PresentationShotCues.MissUsesIntroClipId)
                {
                    Debug.Log("[StoryboardBattlePresenter] Miss currently uses intro clip e98b0a86 (Forge authoring)");
                }

                // Light shake driven here so intensity stays within Matt's cap.
                yield return StartCoroutine(PlayShotWithCameraFx(shot, MissCueDuration, punch: false, shake: true));
            }
            else
            {
                yield return _player.PlayShake(
                    PresentationCameraTuning.MissShakeIntensity,
                    PresentationCameraTuning.MissShakeDurationSec);
                yield return new WaitForSecondsRealtime(PoseFlashHold);
            }

            _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
            SetIdlePoses();
            _player.LayoutBattleFighters();
            _player.ResetCameraWide();
        }

        private IEnumerator PlayWinCue()
        {
            ApplyPosePair(heroSlot: "win", droneSlot: "defeat");
            _player.LayoutBattleFighters();

            StoryboardShot shot = TryGetShot(PresentationShotCues.FinisherKo);
            if (shot != null)
            {
                bool hasClip = shot.background != null && !string.IsNullOrEmpty(shot.background.clipId);
                if (!hasClip)
                {
                    Debug.LogWarning("[StoryboardBattlePresenter] Finisher KO has no clip in Forge — using still + poses until re-export");
                }

                StoryboardPlayer.EnsureEffect(shot, _loader.FindPresetByType("freeze"), 0.05f);
                StoryboardPlayer.EnsureEffect(shot, _loader.FindPresetByType("shake"), 0.1f);
                yield return _player.PlayShot(shot, honorDuration: true, durationOverride: FinisherDuration, ignoreAuthoredCamera: true);
            }
            else
            {
                yield return new WaitForSecondsRealtime(FinisherDuration);
            }

            SetIdlePoses();
        }

        private IEnumerator PlayLoseCue()
        {
            ApplyPosePair(heroSlot: "defeat", droneSlot: "win");
            _player.LayoutBattleFighters();

            StoryboardShot shot = TryGetShot(PresentationShotCues.Defeat);
            if (shot != null)
            {
                bool hasClip = shot.background != null && !string.IsNullOrEmpty(shot.background.clipId);
                if (!hasClip)
                {
                    Debug.LogWarning("[StoryboardBattlePresenter] Defeat has no clip in Forge — using still + poses until re-export");
                }

                yield return _player.PlayShot(shot, honorDuration: true, durationOverride: DefeatDuration, ignoreAuthoredCamera: true);
            }
            else
            {
                yield return new WaitForSecondsRealtime(DefeatDuration);
            }
        }

        private IEnumerator PlayShotWithCameraFx(StoryboardShot shot, float duration, bool punch, bool shake)
        {
            // Play shot layers/clip/sfx; drive camera ourselves to Matt's caps.
            // honorDuration false — we own the wall-clock; StopAll clears orphaned RunAudio children.
            var shotPlay = StartCoroutine(_player.PlayShot(shot, honorDuration: false, ignoreAuthoredCamera: true));
            if (punch)
            {
                StartCoroutine(_player.PlayZoomPunch(
                    PresentationCameraTuning.HitPunchScale,
                    PresentationCameraTuning.HitPunchDurationSec));
            }
            if (shake)
            {
                StartCoroutine(_player.PlayShake(
                    PresentationCameraTuning.MissShakeIntensity,
                    PresentationCameraTuning.MissShakeDurationSec));
            }
            yield return new WaitForSecondsRealtime(duration);
            if (shotPlay != null) StopCoroutine(shotPlay);
            _player.StopAll();
            // StopAll clears transient layers/video; restore persistent fighters + wide cam.
            LayoutBattleStaging();
        }

        private void LayoutBattleStaging()
        {
            _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
            _player.LayoutBattleFighters();
            SetIdlePoses();
            _player.SetFightersVisible(true);
            _player.ResetCameraWide();
        }

        private void ApplyWatchStyling()
        {
            // Background / layer styling only — never blocks input or advances the core.
            var shot = TryGetShot(PresentationShotCues.WatchPattern);
            if (shot?.background != null)
            {
                if (!string.IsNullOrEmpty(shot.background.image))
                {
                    _player.SetStillBackground(shot.background.image);
                }
                else if (!string.IsNullOrEmpty(shot.background.visualAssetId))
                {
                    try
                    {
                        // Fall back to establish plate; Watch asset is pad-ish and already shown in GatePadView.
                        _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
                    }
                    catch { /* keep current */ }
                }
            }
            else
            {
                _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
            }

            _player.LayoutBattleFighters();
            _player.SetFightersVisible(true);
            _player.ResetCameraWide();
        }

        private void ApplyInputStyling()
        {
            var shot = TryGetShot(PresentationShotCues.PlayerInput);
            if (shot?.background != null && !string.IsNullOrEmpty(shot.background.image))
            {
                _player.SetStillBackground(shot.background.image);
            }
            else
            {
                _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
            }

            _player.LayoutBattleFighters();
            _player.SetFightersVisible(true);
        }

        private void ApplyPosePair(string heroSlot, string droneSlot)
        {
            try { _player.SetCharacterPose(_loader.HeroCharacterId, heroSlot, true); }
            catch (System.Exception ex) { Debug.LogWarning($"[StoryboardBattlePresenter] hero pose {heroSlot}: {ex.Message}"); }
            try { _player.SetCharacterPose(_loader.DroneCharacterId, droneSlot, false); }
            catch (System.Exception ex) { Debug.LogWarning($"[StoryboardBattlePresenter] drone pose {droneSlot}: {ex.Message}"); }
            _player.SetFightersVisible(true);
        }

        private void SetIdlePoses() => ApplyPosePair("ready", "ready");

        private StoryboardShot TryGetShot(string name)
        {
            try { return _loader.GetShotByNameOrThrow(name); }
            catch { return null; }
        }

        private IEnumerator StartVsMusicSkippable()
        {
            // One music bus: World 2 for VS intro. Stingers stay on SFX via StoryboardPlayer.
            _music.ApplyVolumes();
            var world2 = _loader.LoadProjectAudio("Audio/Music/Cyberpunk_World_2_loop");
            if (world2 == null) world2 = _loader.FindAudioByNameContains("World_2");
            if (world2 == null) world2 = _loader.FindAudioByNameContains("Cyberpunk");
            if (world2 != null)
            {
                Debug.Log($"[StoryboardBattlePresenter] Music bus → World 2 ({world2.name})");
                // Immediate swap keeps a single loud bus; skip must not leave a dangling crossfade.
                _music.PlayMusicImmediate(world2, true);
            }
            else
            {
                Debug.LogWarning("[StoryboardBattlePresenter] World 2 music clip missing");
            }

            float t = 0f;
            while (t < 0.15f && !_skipRequested && !WasSkipPressed())
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private void EnsureLockMusic()
        {
            if (_lockMusicStarted) return;
            _lockMusicStarted = true;
            StartCoroutine(StartLockMusic());
        }

        private IEnumerator StartLockMusic()
        {
            // One music bus: World 3 for the lock / pad phase.
            _music.ApplyVolumes();
            var world3 = _loader.LoadProjectAudio("Audio/Music/Synth_Sunset_World_3_loop");
            if (world3 == null)
            {
                world3 = _loader.LoadProjectAudio("Assets/Audio/Music/Worlds/Synth Sunset_World_3_loop.mp3");
            }
            if (world3 == null) world3 = _loader.FindAudioByNameContains("World_3");
            if (world3 == null) world3 = _loader.FindAudioByNameContains("Sunset");
            if (world3 != null)
            {
                Debug.Log($"[StoryboardBattlePresenter] Music bus → World 3 ({world3.name})");
                // Immediate bus swap — avoids overlapping World 2 crossfade remnants.
                _music.PlayMusicImmediate(world3, true);
            }
            else
            {
                Debug.LogWarning("[StoryboardBattlePresenter] World 3 music clip missing");
            }
            yield break;
        }

        private static void FixWideWorldCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.orthographic = true;
            if (cam.orthographicSize < 5.5f) cam.orthographicSize = 5.5f;
        }

        private static bool WasSkipPressed()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return false;
#else
            if (Input.GetMouseButtonDown(0)) return true;
            if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) return true;
            if (Input.anyKeyDown && !Input.GetKeyDown(KeyCode.Escape) && !Input.GetKeyDown(KeyCode.P)) return true;
            return false;
#endif
        }

        private void OnDestroy()
        {
            if (_cueRoutine != null) StopCoroutine(_cueRoutine);
            if (_poseRestore != null) StopCoroutine(_poseRestore);
            _player?.StopAll();
        }
    }
}
