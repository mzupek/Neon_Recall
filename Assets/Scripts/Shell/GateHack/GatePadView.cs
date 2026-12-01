using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using NeonRecall.IndieForge;

namespace NeonRecall.Shell.GateHack
{
    /// <summary>
    /// Builds the Gate Security 3x3 pad from the Forge export and handles Lit/Idle states.
    /// </summary>
    public class GatePadView : MonoBehaviour
    {
        public event Action<int> OnButtonPressed;

        private ForgeExportLoader _loader;
        private readonly Dictionary<int, Image> _images = new Dictionary<int, Image>();
        private readonly Dictionary<int, string> _assetIds = new Dictionary<int, string>();
        private readonly Dictionary<int, AudioClip> _tones = new Dictionary<int, AudioClip>();
        private AudioSource _sfx;
        private AudioClip _keypadPress;
        private bool _inputEnabled;
        private CanvasGroup _group;
        private readonly Dictionary<int, Button> _buttons = new Dictionary<int, Button>();

        /// <summary>The on-screen keypad buttons (1-9), for tests and layout checks.</summary>
        public IReadOnlyDictionary<int, Button> Buttons => _buttons;

        /// <summary>The phone-first layout the pad was built with.</summary>
        public NeonRecall.Shell.PhoneLayout.GatePadLayout Layout { get; private set; }

        public bool IsInputEnabled => _inputEnabled;

        public static GatePadView Create(Transform parent, ForgeExportLoader loader, AudioClip keypadPress = null)
        {
            var go = new GameObject("GatePadView");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<GatePadView>();
            view._loader = loader;
            view._keypadPress = keypadPress != null ? keypadPress : ResolvePress();
            view.Build();
            return view;
        }

        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (_group != null && _group.alpha > 0.01f)
            {
                _group.interactable = enabled;
                _group.blocksRaycasts = true;
            }
        }

        public void SetVisible(bool visible, bool immediate = true)
        {
            if (_group == null) return;
            _group.alpha = visible ? 1f : 0f;
            _group.interactable = visible && _inputEnabled;
            _group.blocksRaycasts = visible;
            if (!immediate && visible) _group.alpha = 1f;
        }

        private void Build()
        {
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _group = gameObject.AddComponent<CanvasGroup>();

            var rt = gameObject.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            // Phone-first: grows with the safe area (was a fixed 520 with 110-unit buttons).
            var layout = NeonRecall.Shell.PhoneLayout.GatePad(NeonRecall.Shell.PhoneLayout.CurrentSafeRefSize());
            Layout = layout;
            rt.sizeDelta = new Vector2(layout.Size, layout.Size);
            rt.anchoredPosition = new Vector2(0, NeonRecall.Shell.PhoneLayout.GatePadCenterY);

            var housing = _loader.FindAssetByNameContains("Keypad Housing");
            if (housing != null)
            {
                var housingImg = CreateImage("Housing", transform, _loader.LoadAssetImage(housing.id));
                Stretch(housingImg.rectTransform);
                housingImg.raycastTarget = false;
            }

            for (int n = 1; n <= 9; n++)
            {
                var asset = _loader.FindAssetByNameContains($"Button {n}");
                if (asset == null) throw new Exception($"Gate pad missing Button {n} in export");
                _assetIds[n] = asset.id;

                int row = 2 - ((n - 1) / 3);
                int col = (n - 1) % 3;
                var img = CreateImage($"Button_{n}", transform, _loader.LoadAssetStateTexture(asset.id, "Idle"));
                var brt = img.rectTransform;
                brt.anchorMin = new Vector2(0.5f, 0.5f);
                brt.anchorMax = new Vector2(0.5f, 0.5f);
                brt.sizeDelta = new Vector2(layout.ButtonSize, layout.ButtonSize);
                brt.anchoredPosition = new Vector2((col - 1) * layout.Pitch, (row - 1) * layout.Pitch);
                // Wider touch area than the art: grows into the gap, never into the next button.
                img.raycastPadding = new Vector4(-layout.HitPadding, -layout.HitPadding, -layout.HitPadding, -layout.HitPadding);
                _images[n] = img;

                var btn = img.gameObject.AddComponent<Button>();
                _buttons[n] = btn;
                btn.targetGraphic = img;
                int captured = n;
                btn.onClick.AddListener(() => HandlePress(captured));

                _tones[n] = ResolveTone(n);
            }

            SetVisible(false);
        }

        private AudioClip ResolveTone(int buttonNumber)
        {
            // Button N → Tone 0N (button 5 = Tone 05 / A5). Resources first (device-safe),
            // then Forge export sidecar names if present.
            // Step 3: the tone comes from the baked Forge manifest (audioAssets), via Resources/Audio/Forge/{id}.
            var fromManifest = NeonRecall.Title.NeonRecallContent.LoadKeypadTone(buttonNumber);
            if (fromManifest != null) return fromManifest;
            Debug.LogWarning($"[GatePadView] Forge Tone 0{buttonNumber} not in baked content; using Resources/{GateKeypadAudio.ResourcesFolder}.");
            var clip = GateKeypadAudio.LoadToneOrThrow(buttonNumber);
            return clip;
        }

        private static AudioClip ResolvePress()
        {
            var fromManifest = NeonRecall.Title.NeonRecallContent.LoadKeypadPress();
            if (fromManifest != null) return fromManifest;
            Debug.LogWarning($"[GatePadView] Forge Keypad Press not in baked content; using Resources/{GateKeypadAudio.ResourcesFolder}.");
            return GateKeypadAudio.LoadPressOrThrow();
        }

        public void HandlePress(int buttonNumber)
        {
            if (!_inputEnabled) return;
            FlashLit(buttonNumber);
            PlayButtonAudio(buttonNumber);
            OnButtonPressed?.Invoke(buttonNumber);
        }

        public void FlashLit(int buttonNumber, float seconds = 0.2f)
        {
            if (!_images.ContainsKey(buttonNumber)) return;
            SetState(buttonNumber, "Lit");
            StartCoroutine(RestoreIdle(buttonNumber, seconds));
        }

        public void SetState(int buttonNumber, string stateName)
        {
            if (!_assetIds.TryGetValue(buttonNumber, out var assetId)) return;
            if (!_images.TryGetValue(buttonNumber, out var img)) return;
            img.sprite = SpriteFromTexture(_loader.LoadAssetStateTexture(assetId, stateName));
        }

        public void ResetAllIdle()
        {
            for (int n = 1; n <= 9; n++) SetState(n, "Idle");
        }

        public void PlayButtonAudio(int buttonNumber)
        {
            float sfxVol = AudioVolumeService.SfxVolume;
            if (_keypadPress != null) _sfx.PlayOneShot(_keypadPress, sfxVol);
            if (_tones.TryGetValue(buttonNumber, out var tone) && tone != null)
            {
                _sfx.PlayOneShot(tone, sfxVol);
            }
        }

        private System.Collections.IEnumerator RestoreIdle(int buttonNumber, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            SetState(buttonNumber, "Idle");
        }

        private static Image CreateImage(string name, Transform parent, Texture2D tex)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            img.sprite = SpriteFromTexture(tex);
            img.preserveAspect = true;
            return img;
        }

        private static Sprite SpriteFromTexture(Texture2D tex)
        {
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
