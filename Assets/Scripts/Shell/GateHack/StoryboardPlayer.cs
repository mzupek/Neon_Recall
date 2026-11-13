using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using NeonRecall.IndieForge;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.Shell.GateHack
{
    /// <summary>
    /// Plays a Forge storyboard shot: backgrounds/clips, layers, FX presets, SFX.
    /// Persistent fighters live outside ClearLayers. Music is owned by ShellMusicService.
    /// </summary>
    public class StoryboardPlayer : MonoBehaviour
    {
        private ForgeExportLoader _loader;
        private RectTransform _stage;
        private RectTransform _cameraRig;
        private RectTransform _fighterRoot;
        private Image _background;
        private VideoPlayer _video;
        private RawImage _videoImage;
        private CanvasGroup _flash;
        private CanvasGroup _rootGroup;
        private readonly Dictionary<string, Image> _layerImages = new Dictionary<string, Image>();
        private readonly List<GameObject> _spawnedLayers = new List<GameObject>();

        // Fighting-game VS card overlays (built at runtime — Forge has text "VS" only, no emblem art).
        private RectTransform _versusFxRoot;      // dim + vignette behind fighters
        private RectTransform _versusTextRoot;    // title + VS above fighters
        private Image _versusDim;
        private Image _versusVignette;
        private RectTransform _versusTitleRt;
        private RectTransform _versusEmblemRt;
        private CanvasGroup _versusEmblemGroup;
        private Image _heroRim;
        private Image _droneRim;
        private bool _versusCardActive;

        public const float VersusFighterScale = 1.6f;
        public const float VersusPushInScale = 1.08f;
        public const float VersusCardDurationSec = 1.5f;
        private static readonly Color VersusCyan = new Color(0.45f, 1f, 1f, 1f);
        private static readonly Color HeroRimColor = new Color(1f, 0.15f, 0.85f, 0.85f);
        private static readonly Color DroneRimColor = new Color(0.2f, 1f, 1f, 0.85f);

        public Image HeroImage { get; private set; }
        public Image DroneImage { get; private set; }
        public CanvasGroup RootGroup => _rootGroup;
        public bool HasVideoBackground { get; private set; }
        public bool VideoReachedEnd { get; private set; }
        public bool VersusCardActive => _versusCardActive;
        public bool IsVideoPlaying =>
            _video != null && _video.isPlaying && !_video.isLooping;

        public static StoryboardPlayer Create(Transform parent, ForgeExportLoader loader)
        {
            var go = new GameObject("StoryboardPlayer");
            go.transform.SetParent(parent, false);
            var player = go.AddComponent<StoryboardPlayer>();
            player._loader = loader;
            player.Build();
            return player;
        }

        private void Build()
        {
            var rt = gameObject.AddComponent<RectTransform>();
            StretchFull(rt);
            _rootGroup = gameObject.AddComponent<CanvasGroup>();
            _rootGroup.alpha = 1f;

            _cameraRig = new GameObject("CameraRig").AddComponent<RectTransform>();
            _cameraRig.SetParent(transform, false);
            StretchFull(_cameraRig);

            // Background + transient shot layers (WorldFx). Explicit canvas order — not sibling luck.
            _stage = new GameObject("Stage").AddComponent<RectTransform>();
            _stage.SetParent(_cameraRig, false);
            StretchFull(_stage);
            BattleLayerStack.ApplyNestedCanvas(_stage.gameObject, BattleLayerStack.Background);

            var bgGo = new GameObject("Background");
            bgGo.transform.SetParent(_stage, false);
            _background = bgGo.AddComponent<Image>();
            StretchFull(_background.rectTransform);
            _background.color = Color.black;
            _background.raycastTarget = false;

            // Persistent fighters — never destroyed by ClearLayers; above background, below pad.
            _fighterRoot = new GameObject("Fighters").AddComponent<RectTransform>();
            _fighterRoot.SetParent(_cameraRig, false);
            StretchFull(_fighterRoot);
            BattleLayerStack.ApplyNestedCanvas(_fighterRoot.gameObject, BattleLayerStack.Fighters);

            // Cue overlays (Hit/Miss video + flash) above pad/HUD callouts? No — above pad, with HUD still readable.
            // Spec: cues above HUD? "pad → HUD → cue overlays → pause". So cues above HUD.
            var cueRoot = new GameObject("CueOverlay").AddComponent<RectTransform>();
            cueRoot.SetParent(transform, false);
            StretchFull(cueRoot);
            BattleLayerStack.ApplyNestedCanvas(cueRoot.gameObject, BattleLayerStack.Cues);

            var videoGo = new GameObject("Video");
            videoGo.transform.SetParent(cueRoot, false);
            _videoImage = videoGo.AddComponent<RawImage>();
            StretchFull(_videoImage.rectTransform);
            _videoImage.enabled = false;
            _videoImage.raycastTarget = false;
            _video = videoGo.AddComponent<VideoPlayer>();
            _video.playOnAwake = false;
            _video.renderMode = VideoRenderMode.APIOnly;
            _video.audioOutputMode = VideoAudioOutputMode.None;

            var flashGo = new GameObject("Flash");
            flashGo.transform.SetParent(cueRoot, false);
            var flashRt = flashGo.AddComponent<RectTransform>();
            StretchFull(flashRt);
            _flash = flashGo.AddComponent<CanvasGroup>();
            var flashImg = flashGo.AddComponent<Image>();
            flashImg.color = Color.white;
            flashImg.raycastTarget = false;
            _flash.alpha = 0f;
            _flash.blocksRaycasts = false;
        }

        public IEnumerator PlayShot(
            StoryboardShot shot,
            bool honorDuration = true,
            float? durationOverride = null,
            bool ignoreAuthoredCamera = true)
        {
            ClearLayers();
            ApplyBackground(shot, loopVideo: honorDuration);
            BuildLayers(shot);
            if (ignoreAuthoredCamera)
            {
                ResetCameraWide();
            }
            else
            {
                ApplyCamera(shot, 0f);
            }

            StartCoroutine(RunAudio(shot));
            StartCoroutine(RunEffects(shot));
            StartCoroutine(RunCues(shot));
            StartCoroutine(RunLayerKeys(shot));

            // honorDuration is legacy timed auto-advance — CuePlayer path uses honorDuration:false
            // and waits on video/settle separately. Do not add new duration waits for cues.
            if (honorDuration)
            {
                float dur = durationOverride ?? shot.durationSec;
                yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, dur));
            }
        }

        /// <summary>
        /// Start shot visuals/audio without any duration auto-end. Yields until video finishes
        /// (play-once) or a short settle for stills — then caller/CuePlayer holds for tap.
        /// Clip end never completes the cue; CuePlayer owns hold + tap.
        /// </summary>
        public IEnumerator PlayCueContent(StoryboardShot shot, bool ignoreAuthoredCamera = true)
        {
            ClearLayersKeepVideoShell();
            VideoReachedEnd = false;
            ApplyBackground(shot, loopVideo: false);
            BuildLayers(shot);
            if (ignoreAuthoredCamera) ResetCameraWide();
            else ApplyCamera(shot, 0f);

            // Stingers only — world beds skipped inside RunAudio. Stop prior cue SFX first.
            ShellMusicService.Ensure().StopSfxImmediate();
            StartCoroutine(RunAudio(shot));
            StartCoroutine(RunEffects(shot));
            StartCoroutine(RunCues(shot));
            StartCoroutine(RunLayerKeys(shot));

            if (HasVideoBackground)
            {
                float prepareGuard = 8f;
                while (prepareGuard > 0f && (_video == null || !_video.isPrepared))
                {
                    prepareGuard -= Time.unscaledDeltaTime;
                    yield return null;
                }

                // Wait until play-once ends → CuePlayer EnterHold (tap still required).
                // Soft cap guarantees we always reach HOLD even when VideoPlayer.length/time
                // stall in Editor — never auto-completes the cue.
                float authored = shot != null ? Mathf.Max(1.25f, shot.durationSec) : 2.5f;
                float playT = 0f;
                while (_video != null && !VideoReachedEnd && playT < 90f)
                {
                    if (_video.isLooping) _video.isLooping = false;
                    _video.audioOutputMode = VideoAudioOutputMode.None;

                    float len = _video.isPrepared ? (float)_video.length : 0f;
                    bool hasLength = !float.IsNaN(len) && !float.IsInfinity(len) && len > 0.05f;
                    bool atEndByTime = hasLength && _video.time >= (len - 0.08f);
                    bool atEndByFrame = _video.isPrepared && _video.frameCount > 0 &&
                                        (ulong)_video.frame + 1 >= _video.frameCount;
                    bool stoppedAfterPlay = _video.isPrepared && !_video.isPlaying && playT > 2f &&
                                           _video.time > 0.02;
                    // Always soft-cap so CuePlayer can EnterHold (tap still required).
                    float softCap = hasLength
                        ? Mathf.Clamp(len + 0.35f, 1.5f, 6f)
                        : Mathf.Clamp(authored + 0.35f, 1.5f, 6f);
                    bool softCapElapsed = playT >= softCap;

                    if (atEndByTime || atEndByFrame || stoppedAfterPlay || softCapElapsed || VideoReachedEnd)
                    {
                        VideoReachedEnd = true;
                        break;
                    }

                    if (!_video.isPrepared && prepareGuard <= 0f)
                        break;

                    playT += Time.unscaledDeltaTime;
                    yield return null;
                }
                FreezeVideoAtCurrentFrame();
            }
            else
            {
                // Stills: brief settle so audio/FX start; CuePlayer then holds (not an advance).
                yield return new WaitForSecondsRealtime(0.15f);
            }
        }

        public void FreezeVideoAtCurrentFrame()
        {
            if (_video == null) return;
            if (_video.isPlaying) _video.Pause();
            // Keep last frame visible for CuePlayer hold.
            if (_videoImage != null && _video.texture != null)
            {
                _videoImage.texture = _video.texture;
                _videoImage.enabled = true;
            }
        }

        public void StopVideoKeepFrame()
        {
            FreezeVideoAtCurrentFrame();
        }

        /// <summary>Stop timeline coroutines + video without wiping the held last frame.</summary>
        public void StopTimelinesKeepFrame()
        {
            StopAllCoroutines();
            FreezeVideoAtCurrentFrame();
        }

        public void ResetCameraWide()
        {
            if (_cameraRig != null)
            {
                _cameraRig.localScale = Vector3.one;
                _cameraRig.anchoredPosition = Vector2.zero;
            }
        }

        public void StopAll()
        {
            StopAllCoroutines();
            HasVideoBackground = false;
            if (_video != null)
            {
                _video.loopPointReached -= OnVideoLoopPoint;
                _video.Stop();
            }
            if (_videoImage != null) _videoImage.enabled = false;
            ClearLayers();
            ClearVersusCard();
            ResetCameraWide();
        }

        public void EnsurePersistentFighters()
        {
            if (HeroImage == null)
            {
                HeroImage = CreatePersistentFighter("HeroPortrait", true);
            }
            if (DroneImage == null)
            {
                DroneImage = CreatePersistentFighter("DronePortrait", false);
            }
            HeroImage.gameObject.SetActive(true);
            DroneImage.gameObject.SetActive(true);
        }

        public void SetCharacterPose(string characterId, string slot, bool isHero)
        {
            EnsurePersistentFighters();
            var tex = _loader.LoadCharacterSlotTexture(characterId, slot);
            var img = isHero ? HeroImage : DroneImage;
            // Replace sprite in place — never stack extra Images for pose swaps.
            img.sprite = SpriteFromTexture(tex);
            img.color = Color.white;
            img.enabled = true;
            img.gameObject.SetActive(true);
        }

        public void SetFightersVisible(bool visible)
        {
            if (HeroImage != null) HeroImage.gameObject.SetActive(visible);
            if (DroneImage != null) DroneImage.gameObject.SetActive(visible);
        }

        public void LayoutBattleFighters()
        {
            ClearVersusCard();
            EnsurePersistentFighters();
            float hPx = BattleLayerStack.FighterPixelHeight();
            // ~40% of 1080 reference height, bottom-left / bottom-right — clear of centered pad.
            var h = HeroImage.rectTransform;
            h.anchorMin = new Vector2(0f, 0f);
            h.anchorMax = new Vector2(0f, 0f);
            h.pivot = new Vector2(0f, 0f);
            h.sizeDelta = new Vector2(hPx, hPx);
            h.anchoredPosition = new Vector2(48f, 40f);
            HeroImage.color = Color.white;
            HeroImage.raycastTarget = false;
            HeroImage.preserveAspect = true;
            var heroOutline = HeroImage.GetComponent<Outline>();
            if (heroOutline != null) heroOutline.enabled = false;

            var d = DroneImage.rectTransform;
            d.anchorMin = new Vector2(1f, 0f);
            d.anchorMax = new Vector2(1f, 0f);
            d.pivot = new Vector2(1f, 0f);
            d.sizeDelta = new Vector2(hPx * 1.05f, hPx * 1.05f);
            d.anchoredPosition = new Vector2(-48f, 56f);
            DroneImage.color = Color.white;
            DroneImage.raycastTarget = false;
            DroneImage.preserveAspect = true;
            var droneOutline = DroneImage.GetComponent<Outline>();
            if (droneOutline != null) droneOutline.enabled = false;
        }

        public void SetStillBackground(string relativePath)
        {
            if (_video != null) _video.Stop();
            if (_videoImage != null) _videoImage.enabled = false;
            if (_background == null) return;
            if (string.IsNullOrEmpty(relativePath))
            {
                _background.sprite = null;
                _background.color = Color.black;
                _background.enabled = true;
                return;
            }
            var tex = _loader.LoadRelativeTexture(relativePath);
            _background.sprite = SpriteFromTexture(tex);
            _background.color = Color.white;
            _background.enabled = true;
        }

        /// <summary>Multiply plate brightness (1 = full, 0.75 ≈ 25% dim).</summary>
        public void SetBackgroundDim(float whiteScale)
        {
            if (_background == null) return;
            float s = Mathf.Clamp01(whiteScale);
            _background.color = new Color(s, s, s, 1f);
        }

        public void LayoutVersusFighters()
        {
            EnsurePersistentFighters();
            EnsureFighterRims();
            float hPx = BattleLayerStack.FighterPixelHeight() * VersusFighterScale;
            // Feet grounded on the bottom edge, framed inward around center VS.
            var h = HeroImage.rectTransform;
            h.anchorMin = h.anchorMax = new Vector2(0.5f, 0f);
            h.pivot = new Vector2(0.5f, 0f);
            h.sizeDelta = new Vector2(hPx, hPx);
            h.anchoredPosition = VersusHeroHoldPos(hPx);
            HeroImage.color = Color.white;
            HeroImage.preserveAspect = true;
            SyncRim(HeroImage, _heroRim, HeroRimColor);

            var d = DroneImage.rectTransform;
            d.anchorMin = d.anchorMax = new Vector2(0.5f, 0f);
            d.pivot = new Vector2(0.5f, 0f);
            d.sizeDelta = new Vector2(hPx * 1.05f, hPx * 1.05f);
            d.anchoredPosition = VersusDroneHoldPos(hPx);
            DroneImage.color = Color.white;
            DroneImage.preserveAspect = true;
            SyncRim(DroneImage, _droneRim, DroneRimColor);
        }

        public IEnumerator PlayZoomPunch(float amount = 1.1f, float duration = 0.3f)
        {
            amount = Mathf.Min(amount, 1.1f);
            Vector3 start = Vector3.one;
            _cameraRig.localScale = start;
            Vector3 punch = Vector3.one * amount;
            float t = 0f;
            float half = Mathf.Max(0.05f, duration * 0.5f);
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                _cameraRig.localScale = Vector3.Lerp(start, punch, t / half);
                yield return null;
            }
            t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                _cameraRig.localScale = Vector3.Lerp(punch, Vector3.one, t / half);
                yield return null;
            }
            _cameraRig.localScale = Vector3.one;
        }

        public IEnumerator PlayShake(float intensity = 12f, float duration = 0.35f)
        {
            Vector2 origin = Vector2.zero;
            _cameraRig.anchoredPosition = origin;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float damp = 1f - (t / duration);
                _cameraRig.anchoredPosition = origin + Random.insideUnitCircle * intensity * damp;
                yield return null;
            }
            _cameraRig.anchoredPosition = origin;
        }

        public IEnumerator PlayFlash(float duration = 0.2f, float opacity = 0.8f)
        {
            _flash.alpha = opacity;
            yield return new WaitForSeconds(duration);
            _flash.alpha = 0f;
        }

        /// <summary>
        /// Fighting-game VS card: dim+vignette BG, title, rim-glowed fighters slide in,
        /// styled TMP VS slam, ~8% camera push-in over ~1.5s. Call SnapVersusCardToHold on skip.
        /// Forge inventory has no VS emblem art — only a text "VS" layer — so we use TMP glow.
        /// </summary>
        public IEnumerator PlayVersusCard(StoryboardShot shot, float duration = VersusCardDurationSec)
        {
            ClearLayersKeepVideoShell();
            VideoReachedEnd = false;
            if (_video != null) _video.Stop();
            if (_videoImage != null) _videoImage.enabled = false;

            string bgPath = shot?.background != null && !string.IsNullOrEmpty(shot.background.image)
                ? shot.background.image
                : "backgrounds/1793895282754-02_vs_intro.png";
            SetStillBackground(bgPath);
            // ~25% dim on the plate (Forge stageTreatment is stronger; Matt asked ~25%).
            if (_background != null)
                _background.color = new Color(0.75f, 0.75f, 0.75f, 1f);

            EnsureVersusOverlay();
            LayoutVersusFighters();
            SetFightersVisible(true);
            PrepareVersusCardStart();
            _versusCardActive = true;

            duration = Mathf.Max(0.35f, duration);
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / duration);
                ApplyVersusCardProgress(u);
                yield return null;
            }

            SnapVersusCardToHold();
        }

        /// <summary>Legacy preset hook — routes to the VS card animation.</summary>
        public IEnumerator PlayVersusIntro(float duration = VersusCardDurationSec)
        {
            yield return PlayVersusCard(null, duration);
        }

        public void SnapVersusCardToHold()
        {
            EnsureVersusOverlay();
            LayoutVersusFighters();
            SetFightersVisible(true);
            ApplyVersusCardProgress(1f);
            _versusCardActive = true;
        }

        /// <summary>Test/capture: pose the VS card at a normalized animation progress.</summary>
        public void DebugSetVersusCardProgress(float u)
        {
            EnsureVersusOverlay();
            LayoutVersusFighters();
            SetFightersVisible(true);
            _versusCardActive = true;
            if (_background != null && _background.sprite != null)
                _background.color = new Color(0.75f, 0.75f, 0.75f, 1f);
            ApplyVersusCardProgress(u);
        }

        public void ClearVersusCard()
        {
            _versusCardActive = false;
            if (_versusFxRoot != null)
            {
                Destroy(_versusFxRoot.gameObject);
                _versusFxRoot = null;
                _versusDim = null;
                _versusVignette = null;
            }
            if (_versusTextRoot != null)
            {
                Destroy(_versusTextRoot.gameObject);
                _versusTextRoot = null;
                _versusTitleRt = null;
                _versusEmblemRt = null;
                _versusEmblemGroup = null;
            }
            if (_heroRim != null) { Destroy(_heroRim.gameObject); _heroRim = null; }
            if (_droneRim != null) { Destroy(_droneRim.gameObject); _droneRim = null; }
            if (_background != null && _background.sprite != null)
                _background.color = Color.white;
            ResetCameraWide();
        }

        public void PlaySfx(AudioClip clip, float volume = 1f)
        {
            ShellMusicService.Ensure().PlaySfx(clip, volume);
        }

        public static void EnsureEffect(StoryboardShot shot, StoryboardPreset preset, float t = 0.05f)
        {
            if (shot == null || preset == null) return;
            if (shot.effects == null) shot.effects = new List<StoryboardEffectKey>();
            foreach (var fx in shot.effects)
            {
                if (fx.presetId == preset.id) return;
            }
            shot.effects.Add(new StoryboardEffectKey { t = t, presetId = preset.id });
        }

        private void ApplyBackground(StoryboardShot shot, bool loopVideo = true)
        {
            HasVideoBackground = false;
            if (_video != null)
            {
                _video.loopPointReached -= OnVideoLoopPoint;
                _video.Stop();
            }
            if (_videoImage != null) _videoImage.enabled = false;
            if (_background != null)
            {
                _background.enabled = true;
                _background.color = Color.black;
            }

            if (shot == null || shot.background == null) return;

            if (!string.IsNullOrEmpty(shot.background.clipId))
            {
                string path = _loader.GetClipAbsolutePath(shot.background.clipId);
                _video.url = path;
                // Cue path: play once then hold last frame. Legacy timed shots may still loop.
                _video.isLooping = loopVideo;
                _video.audioOutputMode = VideoAudioOutputMode.None;
                try { _video.SetDirectAudioMute(0, true); } catch { /* */ }
                HasVideoBackground = true;
                VideoReachedEnd = false;
                _video.Prepare();
                _video.prepareCompleted -= OnVideoPrepared;
                _video.prepareCompleted += OnVideoPrepared;
                if (!loopVideo)
                {
                    _video.loopPointReached -= OnVideoLoopPoint;
                    _video.loopPointReached += OnVideoLoopPoint;
                }
                return;
            }

            if (!string.IsNullOrEmpty(shot.background.image))
            {
                var tex = _loader.LoadRelativeTexture(shot.background.image);
                _background.sprite = SpriteFromTexture(tex);
                _background.color = Color.white;
                _background.enabled = true;
            }
            else if (!string.IsNullOrEmpty(shot.background.visualAssetId))
            {
                var tex = _loader.LoadAssetImage(shot.background.visualAssetId);
                _background.sprite = SpriteFromTexture(tex);
                _background.color = Color.white;
                _background.enabled = true;
            }
        }

        private void OnVideoPrepared(VideoPlayer vp)
        {
            if (_videoImage == null) return;
            _videoImage.texture = vp.texture;
            _videoImage.enabled = true;
            if (_background != null) _background.enabled = false;
            // Never play embedded clip audio — it stacks a second music bed over ShellMusicService.
            vp.audioOutputMode = VideoAudioOutputMode.None;
            vp.SetDirectAudioMute(0, true);
            if (vp.audioTrackCount > 1) vp.SetDirectAudioMute(1, true);
            vp.Play();
        }

        private void OnVideoLoopPoint(VideoPlayer vp)
        {
            // Play-once cues: freeze on last frame. Does NOT complete the cue — CuePlayer holds.
            if (vp != null && !vp.isLooping)
            {
                VideoReachedEnd = true;
                vp.Pause();
                if (_videoImage != null && vp.texture != null)
                {
                    _videoImage.texture = vp.texture;
                    _videoImage.enabled = true;
                }
            }
        }

        private void ClearLayersKeepVideoShell()
        {
            foreach (var go in _spawnedLayers)
            {
                if (go != null) Destroy(go);
            }
            _spawnedLayers.Clear();
            _layerImages.Clear();
        }

        private void BuildLayers(StoryboardShot shot)
        {
            foreach (var layer in shot.layers)
            {
                if (!string.IsNullOrEmpty(layer.text))
                {
                    CreateTextLayer(layer);
                    continue;
                }

                // Character poses are owned by persistent fighters — skip duplicate layer images.
                bool isHero = layer.characterId == _loader.HeroCharacterId;
                bool isDrone = layer.characterId == _loader.DroneCharacterId;
                if (isHero || isDrone)
                {
                    if (!string.IsNullOrEmpty(layer.poseId))
                    {
                        try
                        {
                            // Prefer slot from pose if possible; fall back to ready.
                            string slot = GuessSlotFromPose(layer.poseId, isHero ? "ready" : "ready");
                            SetCharacterPose(layer.characterId, slot, isHero);
                        }
                        catch
                        {
                            SetCharacterPose(layer.characterId, "ready", isHero);
                        }
                    }
                    continue;
                }

                Texture2D tex = null;
                if (!string.IsNullOrEmpty(layer.poseId))
                {
                    tex = _loader.LoadPoseTexture(layer.poseId);
                }
                else if (!string.IsNullOrEmpty(layer.visualAssetId))
                {
                    tex = !string.IsNullOrEmpty(layer.assetStateId)
                        ? _loader.LoadAssetStateTexture(layer.visualAssetId, layer.assetStateId)
                        : _loader.LoadAssetImage(layer.visualAssetId);
                }

                if (tex == null) continue;

                var img = CreateLayerImage(layer.id, _stage, tex);
                PlaceNormalized(img.rectTransform, layer.x, layer.y, layer.scale * 220f);
                img.color = new Color(1f, 1f, 1f, layer.opacity);
                img.gameObject.SetActive(layer.visible);
                _layerImages[layer.id] = img;
            }
        }

        private string GuessSlotFromPose(string poseId, string fallback)
        {
            if (_loader.PoseFilesById.TryGetValue(poseId, out var file) && !string.IsNullOrEmpty(file))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                if (name.Contains("hurt")) return "hurt";
                if (name.Contains("success")) return "success";
                if (name.Contains("defeat")) return "defeat";
                if (name.Contains("win")) return "win";
                if (name.Contains("ready")) return "ready";
            }
            return fallback;
        }

        private Image CreatePersistentFighter(string name, bool hero)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_fighterRoot, false);
            var rt = go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = Color.white;
            if (hero)
            {
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(420, 420);
                rt.anchoredPosition = new Vector2(-520f, -40f);
            }
            else
            {
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(420, 420);
                rt.anchoredPosition = new Vector2(520f, -40f);
            }
            go.SetActive(false);
            return img;
        }

        private IEnumerator RunAudio(StoryboardShot shot)
        {
            foreach (var block in shot.audioBlocks)
            {
                if (block.t > 0f) yield return new WaitForSecondsRealtime(block.t);
                try
                {
                    string catalogName = null;
                    if (_loader.Audio.TryGetValue(block.audioId, out var catalog))
                    {
                        catalogName = catalog.name;
                    }

                    // World beds (role music / World_* names) belong on ShellMusicService only.
                    // Hit/Miss stingers (Arcade Pulse / Ethereal) may still be tagged music in Forge —
                    // route those to SFX; never start a second music bus.
                    bool worldBed = IsWorldLoop(catalogName) || IsWorldLoop(block.audioId);
                    bool stinger = IsStingerName(catalogName);
                    if (IsMusicRole(block) && !stinger)
                    {
                        continue;
                    }
                    if (worldBed && !stinger)
                    {
                        continue;
                    }

                    var clip = _loader.LoadAudio(block.audioId);
                    if (clip == null) continue;
                    if (IsWorldLoop(clip.name) && !stinger) continue;

                    ShellMusicService.Ensure().PlaySfx(clip, block.volume > 0f ? block.volume : 1f);
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[StoryboardPlayer] audio skip: {ex.Message}");
                }
            }
        }

        private static bool IsMusicRole(StoryboardAudioBlock block)
        {
            if (block == null) return false;
            if (string.IsNullOrEmpty(block.role)) return false;
            return string.Equals(block.role, "music", System.StringComparison.OrdinalIgnoreCase)
                   || string.Equals(block.role, "bgm", System.StringComparison.OrdinalIgnoreCase)
                   || string.Equals(block.role, "bed", System.StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsStingerName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("Arcade_Pulse", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Ethereal", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsWorldLoop(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("World_", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Circuitry", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Cyberpunk", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Sunset", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Neon_Circuitry", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Synth_Sunset", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private IEnumerator RunEffects(StoryboardShot shot)
        {
            foreach (var fx in shot.effects)
            {
                if (fx.t > 0f) yield return new WaitForSeconds(fx.t);
                if (!_loader.Presets.TryGetValue(fx.presetId, out var preset)) continue;
                switch (preset.type)
                {
                    case "shake":
                        yield return PlayShake(ReadFloat(preset, "intensity", 16f), ReadFloat(preset, "durationMs", 500f) / 1000f);
                        break;
                    case "flash":
                        yield return PlayFlash(ReadFloat(preset, "durationMs", 200f) / 1000f, ReadFloat(preset, "opacity", 0.8f));
                        break;
                    case "zoom_punch":
                        yield return PlayZoomPunch(ReadFloat(preset, "zoomAmount", 1.15f), ReadFloat(preset, "durationMs", 180f) / 1000f);
                        break;
                    case "freeze":
                        yield return new WaitForSeconds(ReadFloat(preset, "durationMs", 250f) / 1000f);
                        break;
                    case "versus":
                        // VS card is driven by PlayVersusCard from the presenter — avoid a second slam.
                        break;
                }
            }
        }

        private IEnumerator RunCues(StoryboardShot shot)
        {
            foreach (var cue in shot.eventCues)
            {
                if (cue.t > 0f) yield return new WaitForSeconds(cue.t);
                foreach (var binding in _loader.Bindings)
                {
                    if (binding.shotId != shot.id && !string.IsNullOrEmpty(binding.shotId)) continue;
                    if (binding.eventId != cue.eventId) continue;
                    ApplyBinding(binding);
                }
            }
        }

        private IEnumerator RunLayerKeys(StoryboardShot shot)
        {
            foreach (var layer in shot.layers)
            {
                foreach (var key in layer.keys)
                {
                    StartCoroutine(RunOneKey(layer, key));
                }
            }
            yield break;
        }

        private IEnumerator RunOneKey(StoryboardLayer layer, StoryboardLayerKey key)
        {
            if (key.t > 0f) yield return new WaitForSeconds(key.t);
            if (key.action == null) yield break;
            if (!_layerImages.TryGetValue(layer.id, out var img)) yield break;

            if (key.action.type == "setPose" && !string.IsNullOrEmpty(key.action.poseId))
            {
                img.sprite = SpriteFromTexture(_loader.LoadPoseTexture(key.action.poseId));
            }
            else if (key.action.type == "setState" && !string.IsNullOrEmpty(layer.visualAssetId) && !string.IsNullOrEmpty(key.action.stateId))
            {
                img.sprite = SpriteFromTexture(_loader.LoadAssetStateTexture(layer.visualAssetId, key.action.stateId));
            }
        }

        private void ApplyBinding(StoryboardBinding binding)
        {
            if (binding.action == null) return;
            if (binding.action.type == "playSfx" && !string.IsNullOrEmpty(binding.action.audioId))
            {
                if (_loader.Events.TryGetValue(binding.eventId, out var ev) && ev.name == "button_touch_2")
                {
                    var tone05 = _loader.FindAudioByNameContains("Tone 05");
                    if (tone05 != null)
                    {
                        PlaySfx(tone05, binding.action.volume);
                        return;
                    }
                }
                PlaySfx(_loader.LoadAudio(binding.action.audioId), binding.action.volume);
            }
        }

        private void ApplyCamera(StoryboardShot shot, float t)
        {
            float zoom = 1f;
            if (shot.camera != null && shot.camera.Count > 0)
            {
                zoom = shot.camera[0].zoom;
                foreach (var key in shot.camera)
                {
                    if (key.t <= t) zoom = key.zoom;
                }
            }
            _cameraRig.localScale = Vector3.one * Mathf.Max(0.1f, zoom);
        }

        private void ClearLayers()
        {
            foreach (var go in _spawnedLayers)
            {
                if (go != null) Destroy(go);
            }
            _spawnedLayers.Clear();
            _layerImages.Clear();
            // Persistent fighters / background / video intentionally kept.
        }

        private Image CreateLayerImage(string name, Transform parent, Texture2D tex)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            if (tex != null) img.sprite = SpriteFromTexture(tex);
            img.preserveAspect = true;
            img.raycastTarget = false;
            _spawnedLayers.Add(go);
            return img;
        }

        private void CreateTextLayer(StoryboardLayer layer)
        {
            // VS card owns a single styled TMP "VS" — skip Forge text layer to avoid duplicate VS.
            if (_versusCardActive &&
                !string.IsNullOrEmpty(layer.text) &&
                string.Equals(layer.text.Trim(), "VS", System.StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var go = new GameObject("Text_" + layer.id);
            go.transform.SetParent(_stage, false);
            var rt = go.AddComponent<RectTransform>();
            PlaceNormalized(rt, layer.x, layer.y, 800f);
            rt.sizeDelta = new Vector2(900, 120);
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = layer.text;
            tmp.fontSize = 64;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
#else
            var label = go.AddComponent<Text>();
            label.text = layer.text;
            label.fontSize = 48;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#endif
            _spawnedLayers.Add(go);
        }

        private void EnsureVersusOverlay()
        {
            if (_versusFxRoot == null)
            {
                var fxGo = new GameObject("VersusFx");
                fxGo.transform.SetParent(_cameraRig, false);
                _versusFxRoot = fxGo.AddComponent<RectTransform>();
                StretchFull(_versusFxRoot);
                BattleLayerStack.ApplyNestedCanvas(fxGo, BattleLayerStack.WorldFx);

                var dimGo = new GameObject("Dim");
                dimGo.transform.SetParent(_versusFxRoot, false);
                _versusDim = dimGo.AddComponent<Image>();
                StretchFull(_versusDim.rectTransform);
                // Light extra shade — plate already at 0.75 white (~25% dim).
                _versusDim.color = new Color(0f, 0f, 0f, 0.08f);
                _versusDim.raycastTarget = false;

                var vigGo = new GameObject("Vignette");
                vigGo.transform.SetParent(_versusFxRoot, false);
                _versusVignette = vigGo.AddComponent<Image>();
                StretchFull(_versusVignette.rectTransform);
                _versusVignette.sprite = SpriteFromTexture(BuildVignetteTexture(128));
                _versusVignette.type = Image.Type.Simple;
                _versusVignette.color = new Color(0f, 0f, 0f, 0.7f);
                _versusVignette.raycastTarget = false;
                _versusVignette.preserveAspect = false;
            }

            if (_versusTextRoot != null) return;

            var textGo = new GameObject("VersusText");
            textGo.transform.SetParent(_cameraRig, false);
            _versusTextRoot = textGo.AddComponent<RectTransform>();
            StretchFull(_versusTextRoot);
            // Above fighters so title / VS read over the portraits.
            BattleLayerStack.ApplyNestedCanvas(textGo, BattleLayerStack.Cues);

            var titleGo = new GameObject("BattleTitle");
            titleGo.transform.SetParent(_versusTextRoot, false);
            _versusTitleRt = titleGo.AddComponent<RectTransform>();
            _versusTitleRt.anchorMin = new Vector2(0.5f, 1f);
            _versusTitleRt.anchorMax = new Vector2(0.5f, 1f);
            _versusTitleRt.pivot = new Vector2(0.5f, 1f);
            _versusTitleRt.sizeDelta = new Vector2(1600f, 110f);
            _versusTitleRt.anchoredPosition = new Vector2(0f, -36f);
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var title = titleGo.AddComponent<TextMeshProUGUI>();
            title.text = "BATTLE AT THE GATE";
            title.fontSize = 58;
            title.fontStyle = FontStyles.Bold;
            title.alignment = TextAlignmentOptions.Center;
            title.color = VersusCyan;
            title.outlineWidth = 0.28f;
            title.outlineColor = new Color(0f, 0.75f, 1f, 0.85f);
            title.raycastTarget = false;
            var titleFont = Resources.Load<TMP_FontAsset>("Fonts/LegacyRuntime SDF");
            if (titleFont != null) title.font = titleFont;
#else
            var title = titleGo.AddComponent<Text>();
            title.text = "BATTLE AT THE GATE";
            title.fontSize = 42;
            title.fontStyle = FontStyle.Bold;
            title.alignment = TextAnchor.MiddleCenter;
            title.color = VersusCyan;
            title.raycastTarget = false;
            title.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#endif

            var vsGo = new GameObject("VsEmblem");
            vsGo.transform.SetParent(_versusTextRoot, false);
            _versusEmblemRt = vsGo.AddComponent<RectTransform>();
            _versusEmblemRt.anchorMin = _versusEmblemRt.anchorMax = new Vector2(0.5f, 0.5f);
            _versusEmblemRt.pivot = new Vector2(0.5f, 0.5f);
            _versusEmblemRt.sizeDelta = new Vector2(420f, 220f);
            _versusEmblemRt.anchoredPosition = new Vector2(0f, 40f);
            _versusEmblemGroup = vsGo.AddComponent<CanvasGroup>();
            _versusEmblemGroup.alpha = 0f;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var vs = vsGo.AddComponent<TextMeshProUGUI>();
            vs.text = "VS";
            vs.fontSize = 180;
            vs.fontStyle = FontStyles.Bold;
            vs.alignment = TextAlignmentOptions.Center;
            vs.color = new Color(1f, 0.95f, 1f, 1f);
            vs.outlineWidth = 0.55f;
            vs.outlineColor = new Color(1f, 0.1f, 0.75f, 1f);
            vs.raycastTarget = false;
            var vsFont = Resources.Load<TMP_FontAsset>("Fonts/LegacyRuntime SDF");
            if (vsFont != null) vs.font = vsFont;
#else
            var vs = vsGo.AddComponent<Text>();
            vs.text = "VS";
            vs.fontSize = 128;
            vs.fontStyle = FontStyle.Bold;
            vs.alignment = TextAnchor.MiddleCenter;
            vs.color = Color.white;
            vs.raycastTarget = false;
            vs.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#endif
        }

        private void EnsureFighterRims()
        {
            if (HeroImage != null && _heroRim == null)
                _heroRim = CreateRimBehind(HeroImage, "HeroRim");
            if (DroneImage != null && _droneRim == null)
                _droneRim = CreateRimBehind(DroneImage, "DroneRim");
        }

        private static Image CreateRimBehind(Image fighter, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(fighter.transform, false);
            go.transform.SetAsFirstSibling();
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-18f, -18f);
            rt.offsetMax = new Vector2(18f, 18f);
            var img = go.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.sprite = fighter.sprite;
            return img;
        }

        private static void SyncRim(Image fighter, Image rim, Color glow)
        {
            if (fighter == null || rim == null) return;
            rim.sprite = fighter.sprite;
            rim.color = glow;
            rim.enabled = fighter.enabled && fighter.gameObject.activeInHierarchy;
            var outline = fighter.GetComponent<Outline>();
            if (outline == null) outline = fighter.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(glow.r, glow.g, glow.b, 0.95f);
            outline.effectDistance = new Vector2(5f, -5f);
            outline.useGraphicAlpha = true;
        }

        private void PrepareVersusCardStart()
        {
            float hPx = BattleLayerStack.FighterPixelHeight() * VersusFighterScale;
            if (HeroImage != null)
                HeroImage.rectTransform.anchoredPosition = VersusHeroStartPos(hPx);
            if (DroneImage != null)
                DroneImage.rectTransform.anchoredPosition = VersusDroneStartPos(hPx);
            if (_versusEmblemRt != null)
                _versusEmblemRt.localScale = Vector3.one * 2.6f;
            if (_versusEmblemGroup != null)
                _versusEmblemGroup.alpha = 0f;
            if (_cameraRig != null)
                _cameraRig.localScale = Vector3.one;
        }

        private void ApplyVersusCardProgress(float u)
        {
            u = Mathf.Clamp01(u);
            float slide = SmoothStep(Mathf.Clamp01(u / 0.72f));
            float slam = Mathf.Clamp01((u - 0.28f) / 0.45f);
            slam = 1f - Mathf.Pow(1f - slam, 3f);
            float push = SmoothStep(u);

            float hPx = BattleLayerStack.FighterPixelHeight() * VersusFighterScale;
            if (HeroImage != null)
            {
                HeroImage.rectTransform.anchoredPosition = Vector2.Lerp(
                    VersusHeroStartPos(hPx), VersusHeroHoldPos(hPx), slide);
                SyncRim(HeroImage, _heroRim, HeroRimColor);
            }
            if (DroneImage != null)
            {
                DroneImage.rectTransform.anchoredPosition = Vector2.Lerp(
                    VersusDroneStartPos(hPx), VersusDroneHoldPos(hPx), slide);
                SyncRim(DroneImage, _droneRim, DroneRimColor);
            }

            if (_versusEmblemRt != null)
            {
                // Overshoot slam then settle at 1 — only one VS reads.
                float scale = Mathf.Lerp(2.6f, 0.92f, slam);
                if (slam >= 1f) scale = 1f;
                else if (slam > 0.85f) scale = Mathf.Lerp(0.92f, 1f, (slam - 0.85f) / 0.15f);
                _versusEmblemRt.localScale = Vector3.one * scale;
            }
            if (_versusEmblemGroup != null)
                _versusEmblemGroup.alpha = Mathf.Clamp01(slam * 1.35f);

            if (_cameraRig != null)
                _cameraRig.localScale = Vector3.one * Mathf.Lerp(1f, VersusPushInScale, push);
        }

        private static Vector2 VersusHeroHoldPos(float hPx) => new Vector2(-(hPx * 0.52f + 40f), 36f);
        private static Vector2 VersusDroneHoldPos(float hPx) => new Vector2(hPx * 0.52f + 40f, 48f);
        private static Vector2 VersusHeroStartPos(float hPx) =>
            new Vector2(VersusHeroHoldPos(hPx).x - 720f, VersusHeroHoldPos(hPx).y);
        private static Vector2 VersusDroneStartPos(float hPx) =>
            new Vector2(VersusDroneHoldPos(hPx).x + 720f, VersusDroneHoldPos(hPx).y);

        private static float SmoothStep(float t) => t * t * (3f - 2f * t);

        private static Texture2D BuildVignetteTexture(int size)
        {
            size = Mathf.Clamp(size, 32, 256);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - cx) / cx;
                    float dy = (y - cy) / cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((d - 0.35f) / 0.75f);
                    a = a * a;
                    tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        private static void PlaceNormalized(RectTransform rt, float x, float y, float size)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2((x - 0.5f) * 1600f, (0.5f - y) * 900f);
        }

        private static float ReadFloat(StoryboardPreset preset, string key, float fallback)
        {
            var p = preset.Params;
            if (p != null && p.TryGetValue(key, out var value) && value != null)
            {
                if (value is float f) return f;
                if (value is double d) return (float)d;
                if (value is int i) return i;
                if (float.TryParse(value.ToString(), out var parsed)) return parsed;
            }
            return fallback;
        }

        private static Sprite SpriteFromTexture(Texture2D tex)
        {
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
