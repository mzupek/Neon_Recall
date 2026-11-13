using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace NeonRecall.IndieForge
{
    /// <summary>
    /// Data-driven Results wrist-tablet theme (ids from Forge Results storyboard).
    /// Loaded from results-theme.json; theme slot "Results Screen" points here.
    /// </summary>
    [Serializable]
    public sealed class ResultsThemeConfig
    {
        public const string ThemeSlotName = "Results Screen";
        public const string ThemeFileName = "results-theme.json";

        public int schemaVersion = 1;
        public string name;
        public string sceneId;
        public string storyboardId;
        public string storyboardFile = "results-storyboard.json";
        public bool coverCrop = true;
        public bool liveScoreHp = true;
        public float fadeInSeconds = 0.45f;
        public string victoryShotName = "Battle Results Win";
        public string defeatShotName = "Battle Results";
        public ResultsThemeAssets assets = new ResultsThemeAssets();
        public string notes;

        [Serializable]
        public sealed class ResultsThemeAssets
        {
            public string wristTablet;
            public string victoryTitle;
            public string missionFailedTitle;
            public string nextButton;
            public string retryButton;
            public string titleButton;
            public string nextButtonIdleState;
            public string retryButtonIdleState;
            public string titleButtonIdleState;
        }

        public static ResultsThemeConfig LoadOrDefault(string exportRoot = null)
        {
            string root = string.IsNullOrEmpty(exportRoot)
                ? ForgeExportLoader.DefaultExportRoot
                : Path.GetFullPath(exportRoot);
            string path = Path.Combine(root, ThemeFileName);
            if (File.Exists(path))
            {
                var cfg = JsonConvert.DeserializeObject<ResultsThemeConfig>(File.ReadAllText(path));
                if (cfg != null) return cfg;
            }

            Debug.LogWarning($"[ResultsThemeConfig] Missing {path}; using embedded Forge ids.");
            return CreateEmbeddedDefaults();
        }

        /// <summary>
        /// Prefer definition theme slot presence, then results-theme.json asset ids.
        /// </summary>
        public static ResultsThemeConfig ResolveFromDefinition(GameDefinitionLoader defLoader = null, string exportRoot = null)
        {
            try
            {
                defLoader ??= GameDefinitionLoader.LoadOrThrow();
                var slot = defLoader.FindThemeSlot("Results");
                if (slot == null)
                {
                    Debug.LogWarning("[ResultsThemeConfig] Theme slot 'Results' missing from definition — using results-theme.json only.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ResultsThemeConfig] Definition load failed: {ex.Message}");
            }

            return LoadOrDefault(exportRoot);
        }

        public static ResultsThemeConfig CreateEmbeddedDefaults()
        {
            return new ResultsThemeConfig
            {
                name = ThemeSlotName,
                sceneId = "15e769ad-468f-4d56-b310-762f09273dea",
                storyboardId = "9108d042-5ed3-4f60-b350-73e0fef6927f",
                assets = new ResultsThemeAssets
                {
                    wristTablet = "e9c68a86-7a87-4cb6-8a0a-2b3d9bd93551",
                    victoryTitle = "5172c537-a3f5-4898-922e-52e7a10c219f",
                    missionFailedTitle = "84569fed-d3ff-4f4d-8fce-2aa1a5efc493",
                    nextButton = "6e69d418-0039-4092-a54b-41b94c254b92",
                    retryButton = "b7d58c4d-2ff5-4a10-8ca6-84aca8480295",
                    titleButton = "30f56b04-9c2d-44d8-9768-0ef90721a085",
                    nextButtonIdleState = "e3ecddf8-433e-46de-9a51-9617ba2c4d57",
                    retryButtonIdleState = "5778b9a3-87f6-41c3-8520-0e4e9f38372d",
                    titleButtonIdleState = "b5d04d37-bcc7-434e-adce-38baf18be79e"
                }
            };
        }
    }

    /// <summary>
    /// Loads Results PNGs from the IndieForge export folder without requiring the Gate Drone storyboard.
    /// </summary>
    public sealed class ResultsAssetLoader
    {
        public string Root { get; }
        private readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>();

        public ResultsAssetLoader(string root = null)
        {
            Root = string.IsNullOrEmpty(root)
                ? ForgeExportLoader.DefaultExportRoot
                : Path.GetFullPath(root);
        }

        public Texture2D LoadImage(string assetId)
        {
            if (string.IsNullOrEmpty(assetId)) return null;
            string rel = Path.Combine("assets", assetId, "image.png");
            return LoadRelative(rel);
        }

        public Texture2D LoadState(string assetId, string stateId)
        {
            if (string.IsNullOrEmpty(assetId) || string.IsNullOrEmpty(stateId)) return LoadImage(assetId);
            string rel = Path.Combine("assets", assetId, $"state_{stateId}.png");
            string abs = Path.Combine(Root, rel);
            if (File.Exists(abs)) return LoadRelative(rel);
            return LoadImage(assetId);
        }

        public Texture2D LoadRelative(string relative)
        {
            string abs = Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));
            if (_cache.TryGetValue(abs, out var cached) && cached != null) return cached;
            if (!File.Exists(abs))
            {
                Debug.LogError($"[ResultsAssetLoader] Missing texture: {abs}");
                return null;
            }

            var bytes = File.ReadAllBytes(abs);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes))
            {
                Debug.LogError($"[ResultsAssetLoader] LoadImage failed: {abs}");
                return null;
            }
            tex.name = Path.GetFileNameWithoutExtension(abs);
            _cache[abs] = tex;
            return tex;
        }
    }
}
