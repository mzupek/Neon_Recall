using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NeonRecall.IndieForge;
using NeonRecall.Shell.GateHack;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Gate Drone presentation: persistent fighters + storyboard shot cues.
    /// Cutscene cues advance only via CuePlayer tap-to-continue — never on timers.
    /// </summary>
    public sealed class StoryboardBattlePresenter : MonoBehaviour, IEncounterPresenter
    {
        private ForgeExportLoader _loader;
        private StoryboardPlayer _player;
        private ShellMusicService _music;
        private CuePlayer _cues;
        private BattleStoryIntroPlayer _storyIntro;
        private Coroutine _queuedCue;
        private bool _cuePlaying;
        private bool _bootDone;
        private bool _lockMusicStarted;
        private bool _vsMusicStarted;

        public bool IsCuePlaying => _cuePlaying || (_cues != null && _cues.IsCueActive);
        public string ActiveCueId => _cues != null && _cues.IsCueActive ? _cues.Id : null;
        public CuePhase ActiveCuePhase => _cues != null ? _cues.Phase : CuePhase.Idle;
        public CuePlayer CuePlayer => _cues;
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
            presenter._cues = CuePlayer.Create(go.transform);
            presenter._storyIntro = BattleStoryIntroPlayer.Create(go.transform, presenter._player);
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
            _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
            Debug.Log("[StoryboardBattlePresenter] Boot — fighters visible, wide camera");
        }

        public void OnWatchStart(IReadOnlyList<int> pattern, int lockIndex)
        {
            ApplyWatchStyling();
            SetIdlePoses();
            // World 3 starts at first WATCH (after VS World 2), single bus.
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
            QueueCue(PresentationShotCues.Miss, PlayMissContent());
        }

        public void OnLockOpened(int opened, int total)
        {
            if (opened >= total) return;
            QueueCue(PresentationShotCues.Hit, PlayHitContent());
        }

        public void OnWin()
        {
            QueueCue(PresentationShotCues.FinisherKo, PlayWinContent());
        }

        public void OnLose()
        {
            QueueCue(PresentationShotCues.Defeat, PlayLoseContent());
        }

        public void OnPausedChanged(bool paused) { }

        public void PlayStoryboard(string refId)
        {
            if (string.IsNullOrEmpty(refId)) return;
            try
            {
                var shot = _loader.GetShotByNameOrThrow(refId);
                QueueCue(refId, PlayShotContent(shot, versusLayout: false));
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

            // Retry reloads Battle — skip Establish/VS/story and go straight to the pattern.
            bool skipPresentation = GateDroneBootFlags.ConsumeSkipPresentation();

            try
            {
                _music.SilenceForeignAudio();
                if (skipPresentation)
                {
                    Debug.Log("[StoryboardBattlePresenter] Boot presentation skipped (retry)");
                    yield break;
                }

                // Establish → VS → story → how-to → countdown. Cards are tap-gated; countdown auto-runs.
                yield return _cues.PlayAndHold(
                    PresentationShotCues.Establish,
                    PlayEstablishContent(),
                    CuePlayer.DefaultInputDebounceSec,
                    onEnterHold: () => _player.FreezeVideoAtCurrentFrame(),
                    onDismiss: () => DismissCueAudio());

                StartVsMusic();

                yield return _cues.PlayAndHold(
                    PresentationShotCues.VsIntro,
                    PlayVsContent(),
                    CuePlayer.DefaultInputDebounceSec,
                    onEnterHold: () =>
                    {
                        _player.SnapVersusCardToHold();
                        _player.FreezeVideoAtCurrentFrame();
                    },
                    onDismiss: () => DismissCueAudio());

                // Lock-1 story intro only (locks 2/3 never re-enter boot).
                yield return _cues.PlayAndHold(
                    PresentationShotCues.StoryIntro,
                    PlayStoryIntroContent(),
                    CuePlayer.DefaultInputDebounceSec,
                    onEnterHold: () => _storyIntro.SnapStoryOrHowToHold(),
                    onDismiss: () => DismissCueAudio());

                yield return _cues.PlayAndHold(
                    PresentationShotCues.HowToIntro,
                    PlayHowToIntroContent(),
                    CuePlayer.DefaultInputDebounceSec,
                    onEnterHold: () => _storyIntro.SnapStoryOrHowToHold(),
                    onDismiss: () => DismissCueAudio());

                // Pre-gameplay beat (Matt-approved auto-run — not a cutscene).
                CuePlayer.NotifyFullscreen(true);
                try
                {
                    yield return _storyIntro.PlayCountdown();
                }
                finally
                {
                    CuePlayer.NotifyFullscreen(false);
                }
            }
            finally
            {
                _storyIntro?.ClearOverlay();
                RestageBattleAfterBoot();
                // World 3 waits for first OnWatchStart — do not swap music here.
                _cuePlaying = false;
            }
        }

        private IEnumerator PlayStoryIntroContent()
        {
            // Tap during typewriter → CuePlayer skip-to-hold; onEnterHold snaps full text.
            yield return _storyIntro.PlayStoryTypewriter();
        }

        private IEnumerator PlayHowToIntroContent()
        {
            yield return _storyIntro.PlayHowToTypewriter();
        }

        public IEnumerator CoAwaitPendingCue()
        {
            while (IsCuePlaying) yield return null;
        }

        /// <summary>Test/automation: tap continue (Playing→Hold, Holding→complete).</summary>
        public void DebugRequestSkip() => _cues?.DebugTapContinue();

        public void DebugTapContinue() => _cues?.DebugTapContinue();

        public void DebugForceEndBoot()
        {
            _bootDone = true;
            _cues?.ForceComplete();
            if (_queuedCue != null)
            {
                StopCoroutine(_queuedCue);
                _queuedCue = null;
            }
            StopAllCoroutines();
            _storyIntro?.ClearOverlay();
            _player?.StopAll();
            RestageBattleAfterBoot();
            EnsureLockMusic();
            _cuePlaying = false;
        }

        public BattleStoryIntroPlayer StoryIntro => _storyIntro;

        public bool DebugFightersVisible()
        {
            return _player != null &&
                   _player.HeroImage != null && _player.HeroImage.gameObject.activeInHierarchy &&
                   _player.DroneImage != null && _player.DroneImage.gameObject.activeInHierarchy &&
                   _player.HeroImage.color.a > 0.9f;
        }

        private void QueueCue(string cueId, IEnumerator content)
        {
            if (_queuedCue != null) StopCoroutine(_queuedCue);
            _queuedCue = StartCoroutine(RunQueuedCue(cueId, content));
        }

        private IEnumerator RunQueuedCue(string cueId, IEnumerator content)
        {
            _cuePlaying = true;
            // Stop prior cue audio / foreign beds before the next cue starts.
            _music.StopSfxImmediate();
            _music.SilenceForeignAudio();
            yield return _cues.PlayAndHold(
                cueId,
                content,
                CuePlayer.DefaultInputDebounceSec,
                onEnterHold: () =>
                {
                    // Freeze last video frame; do not StopAll (that would wipe the hold image).
                    _player.StopTimelinesKeepFrame();
                    _player.FreezeVideoAtCurrentFrame();
                },
                onDismiss: () =>
                {
                    DismissCueAudio();
                    // Clear cue media only after tap — never on clip end.
                    LayoutBattleStaging();
                });
            _cuePlaying = false;
            _queuedCue = null;
        }

        private IEnumerator PlayEstablishContent()
        {
            var shot = TryGetShot(PresentationShotCues.Establish);
            // Logo + title plate only — fighters reserved for the VS card.
            _player.SetFightersVisible(false);
            if (shot != null)
            {
                yield return _player.PlayCueContent(shot, ignoreAuthoredCamera: true);
            }
            else
            {
                _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
                yield return new WaitForSecondsRealtime(0.15f);
            }
        }

        private IEnumerator PlayVsContent()
        {
            var shot = TryGetShot(PresentationShotCues.VsIntro);
            SetIdlePoses();
            _player.SetFightersVisible(true);
            // Fighting-game VS card (TMP glow VS — Forge has no VS emblem assets).
            // No PlayCueContent / versus preset here: that would spawn a second plain "VS" text.
            yield return _player.PlayVersusCard(shot, StoryboardPlayer.VersusCardDurationSec);
        }

        private IEnumerator PlayHitContent()
        {
            ApplyPosePair(heroSlot: "success", droneSlot: "hurt");
            _player.LayoutBattleFighters();

            var shot = TryGetShot(PresentationShotCues.Hit);
            if (shot != null)
            {
                StoryboardPlayer.EnsureEffect(shot, _loader.FindPresetByType("flash"), 0.08f);
                StartCoroutine(_player.PlayZoomPunch(
                    PresentationCameraTuning.HitPunchScale,
                    PresentationCameraTuning.HitPunchDurationSec));
                yield return _player.PlayCueContent(shot, ignoreAuthoredCamera: true);
            }
            else
            {
                yield return _player.PlayFlash(0.15f, 0.7f);
                yield return _player.PlayZoomPunch(
                    PresentationCameraTuning.HitPunchScale,
                    PresentationCameraTuning.HitPunchDurationSec);
                yield return new WaitForSecondsRealtime(0.15f);
            }
        }

        private IEnumerator PlayMissContent()
        {
            ApplyPosePair(heroSlot: "hurt", droneSlot: "success");
            _player.LayoutBattleFighters();

            var shot = TryGetShot(PresentationShotCues.Miss);
            if (shot != null)
            {
                StartCoroutine(_player.PlayShake(
                    PresentationCameraTuning.MissShakeIntensity,
                    PresentationCameraTuning.MissShakeDurationSec));
                yield return _player.PlayCueContent(shot, ignoreAuthoredCamera: true);
            }
            else
            {
                yield return _player.PlayShake(
                    PresentationCameraTuning.MissShakeIntensity,
                    PresentationCameraTuning.MissShakeDurationSec);
                yield return new WaitForSecondsRealtime(0.15f);
            }
        }

        private IEnumerator PlayWinContent()
        {
            ApplyPosePair(heroSlot: "win", droneSlot: "defeat");
            _player.LayoutBattleFighters();

            var shot = TryGetShot(PresentationShotCues.FinisherKo);
            if (shot != null)
            {
                StoryboardPlayer.EnsureEffect(shot, _loader.FindPresetByType("freeze"), 0.05f);
                StoryboardPlayer.EnsureEffect(shot, _loader.FindPresetByType("shake"), 0.1f);
                yield return _player.PlayCueContent(shot, ignoreAuthoredCamera: true);
            }
            else
            {
                yield return new WaitForSecondsRealtime(0.15f);
            }
        }

        private IEnumerator PlayLoseContent()
        {
            ApplyPosePair(heroSlot: "defeat", droneSlot: "win");
            _player.LayoutBattleFighters();

            var shot = TryGetShot(PresentationShotCues.Defeat);
            if (shot != null)
            {
                yield return _player.PlayCueContent(shot, ignoreAuthoredCamera: true);
            }
            else
            {
                yield return new WaitForSecondsRealtime(0.15f);
            }
        }

        private IEnumerator PlayShotContent(StoryboardShot shot, bool versusLayout)
        {
            if (versusLayout)
            {
                _player.LayoutVersusFighters();
                SetIdlePoses();
            }
            yield return _player.PlayCueContent(shot, ignoreAuthoredCamera: true);
        }

        private void DismissCueAudio()
        {
            // Short fade then hard stop so the next cue never stacks stingers.
            if (_music != null)
            {
                StartCoroutine(_music.StopSfxFade(0.12f));
            }
        }

        private void RestageBattleAfterBoot()
        {
            _player.StopAll();
            _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
            _player.LayoutBattleFighters();
            SetIdlePoses();
            _player.SetFightersVisible(true);
            _player.ResetCameraWide();
        }

        private void LayoutBattleStaging()
        {
            _player.StopAll();
            _player.SetStillBackground("backgrounds/1793895282747-01_establish.png");
            _player.LayoutBattleFighters();
            SetIdlePoses();
            _player.SetFightersVisible(true);
            _player.ResetCameraWide();
        }

        private void ApplyWatchStyling()
        {
            var shot = TryGetShot(PresentationShotCues.WatchPattern);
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

        private void StartVsMusic()
        {
            if (_vsMusicStarted) return;
            _vsMusicStarted = true;
            _music.ApplyVolumes();
            var battle = ResolveBattleMusic();
            if (battle != null)
            {
                Debug.Log($"[StoryboardBattlePresenter] Music bus → battle ({battle.name})");
                _music.PlayMusicImmediate(battle, loop: true);
            }
            else
            {
                Debug.LogWarning("[StoryboardBattlePresenter] Neon_Circuitry_World_1_loop music clip missing");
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
            // One battle bed only — keep World 1 looping; do not swap to World 2/3.
            _music.ApplyVolumes();
            if (_music.IsBattleMusicPlaying)
            {
                yield break;
            }
            var battle = ResolveBattleMusic();
            if (battle != null)
            {
                Debug.Log($"[StoryboardBattlePresenter] Music bus → battle ({battle.name})");
                _music.PlayMusicImmediate(battle, loop: true);
            }
            else
            {
                Debug.LogWarning("[StoryboardBattlePresenter] Neon_Circuitry_World_1_loop music clip missing");
            }
            yield break;
        }

        private AudioClip ResolveBattleMusic()
        {
            // Prefer Forge library asset Neon_Circuitry_World_1_loop (bb983f0c…).
            var clip = _loader.FindAudioByNameContains("Neon_Circuitry_World_1");
            if (clip == null) clip = _loader.FindAudioByNameContains("Circuitry");
            if (clip == null) clip = _loader.LoadProjectAudio("Audio/Music/Neon_Circuitry_World_1_loop");
            if (clip == null)
            {
                clip = _loader.LoadProjectAudio("Assets/Audio/Music/Worlds/Neon_Circuitry_World_1_loop.mp3");
            }
            return clip;
        }

        private static void FixWideWorldCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.orthographic = true;
            if (cam.orthographicSize < 5.5f) cam.orthographicSize = 5.5f;
        }

        private void OnDestroy()
        {
            if (_queuedCue != null) StopCoroutine(_queuedCue);
            _cues?.ForceComplete();
            _player?.StopAll();
        }
    }
}
