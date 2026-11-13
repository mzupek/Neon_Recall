using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace NeonRecall.IndieForge
{
    /// <summary>
    /// Data-driven Title / Main Menu Start Page theme (ids from Forge Main Menu storyboard).
    /// Loaded from main-menu-theme.json; theme slot "Title Screen" points here.
    /// </summary>
    [Serializable]
    public sealed class MainMenuThemeConfig
    {
        public const string ThemeSlotName = "Title Screen";
        public const string ThemeFileName = "main-menu-theme.json";

        public int schemaVersion = 1;
        public string name;
        public string sceneId;
        public string storyboardId;
        public string storyboardFile = "main-menu-storyboard.json";
        public bool coverCrop = true;
        public float fadeInSeconds = 0.35f;
        public string musicPath = "Assets/Audio/Music/Worlds/Neon_Circuitry_World_1_loop.mp3";
        public string musicResourcesFallback = "Audio/Music/Cyberpunk_World_2_loop";
        public MainMenuThemeAssets assets = new MainMenuThemeAssets();
        public MainMenuLayout layout = new MainMenuLayout();
        public MainMenuFlourish flourish = new MainMenuFlourish();
        public string notes;

        [Serializable]
        public sealed class MainMenuThemeAssets
        {
            public string background;
            public string logo;
            public string logoEnergizedState;
            public string logoGlitchState;
            public string startButton;
            public string startIdleState;
            public string startHoverState;
            public string startPressedState;
            public string startDisabledState;
            public string continueButton;
            public string continueIdleState;
            public string continueHoverState;
            public string continuePressedState;
            public string continueDisabledState;
            public string quitButton;
            public string quitIdleState;
            public string quitHoverState;
            public string quitPressedState;
            public string quitDisabledState;
            public string settingsIcon;
            public string settingsIdleState;
            public string settingsHoverState;
            public string settingsPressedState;
            public string helpIcon;
            public string helpIdleState;
            public string shortCircuitSfx;
        }

        [Serializable]
        public sealed class NormPose
        {
            public float x = 0.5f;
            public float y = 0.5f;
            public float scale = 1f;
        }

        [Serializable]
        public sealed class MainMenuLayout
        {
            public NormPose logo = new NormPose { x = 0.499f, y = 0.236f, scale = 2.4f };
            public NormPose start = new NormPose { x = 0.504f, y = 0.521f, scale = 1f };
            public NormPose @continue = new NormPose { x = 0.505f, y = 0.629f, scale = 1f };
            public NormPose quit = new NormPose { x = 0.506f, y = 0.755f, scale = 1f };
            public NormPose help = new NormPose { x = 0.934f, y = 0.115f, scale = 0.4f };
            public NormPose settings = new NormPose { x = 0.055f, y = 0.110f, scale = 0.4f };
            public NormPose footer = new NormPose { x = 0.506f, y = 0.941f, scale = 0.4f };
        }

        [Serializable]
        public sealed class MainMenuFlourish
        {
            public float sfxAtSec = 1f;
            public float energizedAtSec = 1.05f;
            public float glitchAtSec = 1.69f;
            public float restoreAtSec = 2.41f;
            public float shakeIntensity = 10f;
            public float shakeDurationSec = 0.5f;
        }

        public static MainMenuThemeConfig LoadOrDefault(string exportRoot = null)
        {
            string root = string.IsNullOrEmpty(exportRoot)
                ? ForgeExportLoader.DefaultExportRoot
                : Path.GetFullPath(exportRoot);
            string path = Path.Combine(root, ThemeFileName);
            if (File.Exists(path))
            {
                var cfg = JsonConvert.DeserializeObject<MainMenuThemeConfig>(File.ReadAllText(path));
                if (cfg != null) return cfg;
            }

            Debug.LogWarning($"[MainMenuThemeConfig] Missing {path}; using embedded Forge ids.");
            return CreateEmbeddedDefaults();
        }

        public static MainMenuThemeConfig ResolveFromDefinition(GameDefinitionLoader defLoader = null, string exportRoot = null)
        {
            try
            {
                defLoader ??= GameDefinitionLoader.LoadOrThrow();
                var slot = defLoader.FindThemeSlot("Title");
                if (slot == null)
                {
                    Debug.LogWarning("[MainMenuThemeConfig] Theme slot 'Title' missing from definition — using main-menu-theme.json only.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MainMenuThemeConfig] Definition load failed: {ex.Message}");
            }

            return LoadOrDefault(exportRoot);
        }

        public static MainMenuThemeConfig CreateEmbeddedDefaults()
        {
            return new MainMenuThemeConfig
            {
                name = ThemeSlotName,
                sceneId = "523752e5-fb79-4451-82a8-04cdfeea4745",
                storyboardId = "4899757c-031d-4128-8bc2-c689cb8f71c5",
                assets = new MainMenuThemeAssets
                {
                    background = "56783b6c-8f02-46a4-bd19-27e8ed61d885",
                    logo = "66194a46-a264-468c-a400-220f1c5bb5cc",
                    logoEnergizedState = "b140b27e-f116-498e-a4c4-1df52fbc4644",
                    logoGlitchState = "eea90cbd-0d18-44d3-9b19-c50bd4618c2e",
                    startButton = "b7b5d209-d222-4b42-9da8-80aacb291207",
                    startIdleState = "f63607fb-72ed-4d0a-a6b8-a462e32b1e86",
                    continueButton = "f98cffbd-56e9-4be4-ac54-462fe6e45948",
                    continueIdleState = "c4c57ac1-a27c-437c-a52e-d2e89402785a",
                    continueDisabledState = "f1e08a11-5eb1-4462-bdb0-1a9fac0842c3",
                    quitButton = "43331007-913c-48dd-8533-eb22bc1c3162",
                    quitIdleState = "75fb6988-041e-406f-b50e-8ce26b3dd436",
                    settingsIcon = "555415cb-ad8a-42a1-86d0-395b442c67e2",
                    settingsIdleState = "76ed2041-48de-4d96-9d6c-4a3ab7885659",
                    helpIcon = "bc159c87-35b4-4add-bfab-264b981464e6",
                    helpIdleState = "462da857-223b-4b21-aec4-3bba557436f0",
                    shortCircuitSfx = "fe3cafb6-1784-4252-92f4-5cae1002fad2"
                }
            };
        }
    }

    /// <summary>Loads Main Menu PNGs / WAV from the IndieForge export folder.</summary>
    public sealed class MainMenuAssetLoader
    {
        public string Root { get; }
        private readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>();
        private readonly Dictionary<string, AudioClip> _audioCache = new Dictionary<string, AudioClip>();
        private readonly ResultsAssetLoader _images;

        public MainMenuAssetLoader(string root = null)
        {
            Root = string.IsNullOrEmpty(root)
                ? ForgeExportLoader.DefaultExportRoot
                : Path.GetFullPath(root);
            _images = new ResultsAssetLoader(Root);
        }

        public Texture2D LoadImage(string assetId) => _images.LoadImage(assetId);

        public Texture2D LoadState(string assetId, string stateId) => _images.LoadState(assetId, stateId);

        public AudioClip LoadAudio(string audioId)
        {
            if (string.IsNullOrEmpty(audioId)) return null;
            string abs = Path.Combine(Root, "audio", audioId, "audio.wav");
            if (_audioCache.TryGetValue(abs, out var cached) && cached != null) return cached;
            if (!File.Exists(abs))
            {
                Debug.LogError($"[MainMenuAssetLoader] Missing audio: {abs}");
                return null;
            }

            var bytes = File.ReadAllBytes(abs);
            // Prefer Unity's WAV importer path via AssetDatabase when available; else decode PCM WAV.
            var fromDb = LoadClipViaAssetDatabase(abs);
            if (fromDb != null)
            {
                _audioCache[abs] = fromDb;
                return fromDb;
            }

            var clip = DecodeWav(bytes, Path.GetFileNameWithoutExtension(abs));
            _audioCache[abs] = clip;
            return clip;
        }

        private static AudioClip LoadClipViaAssetDatabase(string absolutePath)
        {
            try
            {
                string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                string full = Path.GetFullPath(absolutePath);
                if (!full.StartsWith(project, StringComparison.OrdinalIgnoreCase)) return null;
                string assetPath = full.Substring(project.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Replace('\\', '/');
                var asm = System.Reflection.Assembly.Load("UnityEditor");
                var adb = asm?.GetType("UnityEditor.AssetDatabase");
                var load = adb?.GetMethod("LoadAssetAtPath", new[] { typeof(string), typeof(Type) });
                return load?.Invoke(null, new object[] { assetPath, typeof(AudioClip) }) as AudioClip;
            }
            catch
            {
                return null;
            }
        }

        private static AudioClip DecodeWav(byte[] bytes, string name)
        {
            // Minimal PCM WAV reader (16-bit mono/stereo).
            if (bytes == null || bytes.Length < 44) return null;
            int channels = BitConverter.ToInt16(bytes, 22);
            int sampleRate = BitConverter.ToInt32(bytes, 24);
            int bits = BitConverter.ToInt16(bytes, 34);
            int dataOffset = 44;
            for (int i = 12; i < bytes.Length - 8; i++)
            {
                if (bytes[i] == (byte)'d' && bytes[i + 1] == (byte)'a' && bytes[i + 2] == (byte)'t' && bytes[i + 3] == (byte)'a')
                {
                    dataOffset = i + 8;
                    break;
                }
            }
            if (bits != 16 || channels < 1) return null;
            int sampleCount = (bytes.Length - dataOffset) / 2;
            int frames = sampleCount / channels;
            float[] samples = new float[sampleCount];
            int si = 0;
            for (int i = dataOffset; i + 1 < bytes.Length && si < sampleCount; i += 2)
            {
                short s = (short)(bytes[i] | (bytes[i + 1] << 8));
                samples[si++] = s / 32768f;
            }
            var clip = AudioClip.Create(name, frames, channels, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
