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
    /// Plays a Forge storyboard shot: layers, poses/states, audio, camera zoom,
    /// effect presets (shake/flash/freeze/versus/zoom_punch), backgrounds/clips, and cues.
    /// </summary>
    public class StoryboardPlayer : MonoBehaviour
    {
        private ForgeExportLoader _loader;
        private RectTransform _stage;
        private RectTransform _cameraRig;
        private Image _background;
        private VideoPlayer _video;
        private RawImage _videoImage;
        private CanvasGroup _flash;
        private AudioSource _music;
        private AudioSource _sfx;
        private readonly Dictionary<string, Image> _layerImages = new Dictionary<string, Image>();
        private readonly List<GameObject> _spawned = new List<GameObject>();

        public Image HeroImage { get; private set; }
        public Image DroneImage { get; private set; }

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

            _cameraRig = new GameObject("CameraRig").AddComponent<RectTransform>();
            _cameraRig.SetParent(transform, false);
            StretchFull(_cameraRig);

            _stage = new GameObject("Stage").AddComponent<RectTransform>();
            _stage.SetParent(_cameraRig, false);
            StretchFull(_stage);

            _background = CreateImage("Background", _stage, null);
            StretchFull(_background.rectTransform);
            _background.color = Color.black;

            var videoGo = new GameObject("Video");
            videoGo.transform.SetParent(_stage, false);
            _videoImage = videoGo.AddComponent<RawImage>();
            StretchFull(_videoImage.rectTransform);
            _videoImage.enabled = false;
            _video = videoGo.AddComponent<VideoPlayer>();
            _video.playOnAwake = false;
            _video.renderMode = VideoRenderMode.APIOnly;
            _video.audioOutputMode = VideoAudioOutputMode.None;

            var flashGo = new GameObject("Flash");
            flashGo.transform.SetParent(transform, false);
            _flash = flashGo.AddComponent<CanvasGroup>();
            var flashImg = flashGo.AddComponent<Image>();
            flashImg.color = Color.white;
            StretchFull(flashGo.GetComponent<RectTransform>());
            _flash.alpha = 0f;
            _flash.blocksRaycasts = false;

            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true;
            _music.playOnAwake = false;
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
        }

        public IEnumerator PlayShot(StoryboardShot shot, bool honorDuration = true, bool preserveFighters = false)
        {
            Sprite heroSprite = preserveFighters && HeroImage != null ? HeroImage.sprite : null;
            Sprite droneSprite = preserveFighters && DroneImage != null ? DroneImage.sprite : null;

            ClearLayers();
            ApplyBackground(shot);
            BuildLayers(shot);

            if (preserveFighters)
            {
                if (HeroImage == null && heroSprite != null)
                {
                    HeroImage = CreateFighter("Hero", true);
                    HeroImage.sprite = heroSprite;
                }
                if (DroneImage == null && droneSprite != null)
                {
                    DroneImage = CreateFighter("Drone", false);
                    DroneImage.sprite = droneSprite;
                }
            }

            ApplyCamera(shot, 0f);
            StartCoroutine(RunAudio(shot));
            StartCoroutine(RunEffects(shot));
            StartCoroutine(RunCues(shot));
            StartCoroutine(RunLayerKeys(shot));

            if (honorDuration)
            {
                yield return new WaitForSeconds(Mathf.Max(0.1f, shot.durationSec));
            }
        }

        /// <summary>
        /// Inject an authored effect preset onto a shot at runtime without rewriting sidecar JSON.
        /// </summary>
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

        public void StopAll()
        {
            StopAllCoroutines();
            if (_music != null) _music.Stop();
            if (_video != null) _video.Stop();
            ClearLayers();
        }

        public void SetCharacterPose(string characterId, string slot, bool isHero)
        {
            var tex = _loader.LoadCharacterSlotTexture(characterId, slot);
            var img = isHero ? HeroImage : DroneImage;
            if (img == null)
            {
                img = CreateFighter(isHero ? "Hero" : "Drone", isHero);
                if (isHero) HeroImage = img;
                else DroneImage = img;
            }
            img.sprite = SpriteFromTexture(tex);
            img.enabled = true;
        }

        public IEnumerator PlayZoomPunch(float amount = 1.15f, float duration = 0.18f)
        {
            Vector3 start = _cameraRig.localScale;
            Vector3 punch = Vector3.one * amount;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float u = t / duration;
                _cameraRig.localScale = Vector3.Lerp(start, punch, u);
                yield return null;
            }
            t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float u = t / duration;
                _cameraRig.localScale = Vector3.Lerp(punch, Vector3.one, u);
                yield return null;
            }
            _cameraRig.localScale = Vector3.one;
        }

        public IEnumerator PlayShake(float intensity = 20f, float duration = 0.5f)
        {
            Vector2 origin = _cameraRig.anchoredPosition;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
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

        public IEnumerator PlayVersusIntro(float duration = 1.2f)
        {
            if (HeroImage != null)
            {
                var h = HeroImage.rectTransform;
                h.anchoredPosition = new Vector2(-900, h.anchoredPosition.y);
            }
            if (DroneImage != null)
            {
                var d = DroneImage.rectTransform;
                d.anchoredPosition = new Vector2(900, d.anchoredPosition.y);
            }

            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / duration);
                if (HeroImage != null)
                {
                    var h = HeroImage.rectTransform;
                    h.anchoredPosition = Vector2.Lerp(new Vector2(-900, h.anchoredPosition.y), new Vector2(-520, h.anchoredPosition.y), u);
                }
                if (DroneImage != null)
                {
                    var d = DroneImage.rectTransform;
                    d.anchoredPosition = Vector2.Lerp(new Vector2(900, d.anchoredPosition.y), new Vector2(520, d.anchoredPosition.y), u);
                }
                yield return null;
            }
            yield return PlayFlash(0.15f, 0.9f);
        }

        public void PlayMusic(AudioClip clip, bool loop = true)
        {
            if (clip == null) return;
            _music.clip = clip;
            _music.loop = loop;
            _music.volume = AudioVolumeService.MusicVolume;
            _music.Play();
        }

        public void PlaySfx(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;
            _sfx.PlayOneShot(clip, volume * AudioVolumeService.SfxVolume);
        }

        private void ApplyBackground(StoryboardShot shot)
        {
            _video.Stop();
            _videoImage.enabled = false;
            _background.enabled = true;

            if (shot.background == null) return;

            if (!string.IsNullOrEmpty(shot.background.clipId))
            {
                string path = _loader.GetClipAbsolutePath(shot.background.clipId);
                _video.url = path;
                _video.isLooping = true;
                _video.Prepare();
                _video.prepareCompleted += vp =>
                {
                    _videoImage.texture = vp.texture;
                    _videoImage.enabled = true;
                    _background.enabled = false;
                    vp.Play();
                };
                return;
            }

            if (!string.IsNullOrEmpty(shot.background.image))
            {
                var tex = _loader.LoadRelativeTexture(shot.background.image);
                _background.sprite = SpriteFromTexture(tex);
                _background.color = Color.white;
            }
            else if (!string.IsNullOrEmpty(shot.background.visualAssetId))
            {
                var tex = _loader.LoadAssetImage(shot.background.visualAssetId);
                _background.sprite = SpriteFromTexture(tex);
                _background.color = Color.white;
            }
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

                var img = CreateImage(layer.id, _stage, tex);
                PlaceNormalized(img.rectTransform, layer.x, layer.y, layer.scale * 220f);
                img.color = new Color(1f, 1f, 1f, layer.opacity);
                img.gameObject.SetActive(layer.visible);
                _layerImages[layer.id] = img;

                bool isHero = layer.characterId == _loader.HeroCharacterId;
                bool isDrone = layer.characterId == _loader.DroneCharacterId;
                if (isHero)
                {
                    HeroImage = img;
                    EnlargeFighter(img.rectTransform, true);
                }
                else if (isDrone)
                {
                    DroneImage = img;
                    EnlargeFighter(img.rectTransform, false);
                }
            }
        }

        private Image CreateFighter(string name, bool hero)
        {
            var img = CreateImage(name, _stage, Texture2D.whiteTexture);
            EnlargeFighter(img.rectTransform, hero);
            return img;
        }

        private static void EnlargeFighter(RectTransform rt, bool hero)
        {
            rt.sizeDelta = new Vector2(420, 420); // ~1.5–2x storyboard pad scale
            rt.anchoredPosition = new Vector2(hero ? -520f : 520f, -40f);
        }

        private IEnumerator RunAudio(StoryboardShot shot)
        {
            foreach (var block in shot.audioBlocks)
            {
                if (block.t > 0f) yield return new WaitForSeconds(block.t);
                try
                {
                    var clip = _loader.LoadAudio(block.audioId);
                    if (block.role == "music") PlayMusic(clip, block.loop);
                    else PlaySfx(clip, block.volume);
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[StoryboardPlayer] audio skip: {ex.Message}");
                }
            }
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
                        yield return PlayVersusIntro();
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
                // Prefer Tone 05 for button_touch_2 (Matt override vs authored Tone 02).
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
            else if (binding.action.type == "setState" && !string.IsNullOrEmpty(binding.targetLayerId) &&
                     _layerImages.TryGetValue(binding.targetLayerId, out var img))
            {
                // state applied if we know asset from layer id naming — skip soft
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
            foreach (var go in _spawned)
            {
                if (go != null) Destroy(go);
            }
            _spawned.Clear();
            _layerImages.Clear();
            HeroImage = null;
            DroneImage = null;
        }

        private Image CreateImage(string name, Transform parent, Texture2D tex)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            if (tex != null) img.sprite = SpriteFromTexture(tex);
            img.preserveAspect = true;
            img.raycastTarget = false;
            _spawned.Add(go);
            return img;
        }

        private void CreateTextLayer(StoryboardLayer layer)
        {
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
            _spawned.Add(go);
        }

        private static void PlaceNormalized(RectTransform rt, float x, float y, float size)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            // Storyboard x/y are 0..1 with origin top-left-ish; convert to canvas center space.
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
