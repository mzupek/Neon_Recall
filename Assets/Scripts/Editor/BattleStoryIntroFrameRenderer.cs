using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using NeonRecall.IndieForge;
using NeonRecall.Shell;

namespace NeonRecall.Editor
{
    /// <summary>
    /// EditMode frames for story hold / how-to hold / HACK! slam.
    /// </summary>
    public static class BattleStoryIntroFrameRenderer
    {
        private const string OutDir = "Artifacts/BattleStoryIntro";
        private static readonly Color CyanText = new Color(0.45f, 1f, 1f, 1f);
        private static readonly Color MagentaAccent = new Color(1f, 0.15f, 0.85f, 1f);

        [MenuItem("Neon Recall/Shell/Render Battle Story Intro Frames")]
        public static void RenderAll()
        {
            Directory.CreateDirectory(OutDir);
            var old = GameObject.Find("__BattleStoryPreviewRoot");
            if (old != null) Object.DestroyImmediate(old);

            var cfg = BattleStoryIntroConfig.LoadOrDefault();
            var loader = ForgeExportLoader.LoadOrThrow();
            var root = new GameObject("__BattleStoryPreviewRoot");
            try
            {
                var camGo = new GameObject("PreviewCam");
                camGo.transform.SetParent(root.transform, false);
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.orthographic = true;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 50f;
                cam.transform.position = new Vector3(0f, 0f, -10f);

                var canvasGo = new GameObject("PreviewCanvas");
                canvasGo.transform.SetParent(root.transform, false);
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                var scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                canvasGo.AddComponent<GraphicRaycaster>();

                var stage = new GameObject("Stage").AddComponent<RectTransform>();
                stage.SetParent(canvas.transform, false);
                Stretch(stage);

                BuildStoryHold(stage, loader, cfg);
                Save(cam, Path.Combine(OutDir, "story_hold_16x9.png"), 1920, 1080);
                Save(cam, Path.Combine(OutDir, "story_hold_iphone_tall.png"), 1170, 2532);

                Clear(stage);
                BuildHowToHold(stage, loader, cfg);
                Save(cam, Path.Combine(OutDir, "howto_hold_16x9.png"), 1920, 1080);
                Save(cam, Path.Combine(OutDir, "howto_hold_iphone_tall.png"), 1170, 2532);

                Clear(stage);
                BuildHackFrame(stage, loader, cfg);
                Save(cam, Path.Combine(OutDir, "hack_16x9.png"), 1920, 1080);
                Save(cam, Path.Combine(OutDir, "hack_iphone_tall.png"), 1170, 2532);

                File.WriteAllText(Path.Combine(OutDir, "capture_status.txt"),
                    "EDITMODE_FRAMES\nstory+howto+hack\nDONE\n");
                Debug.Log("[BattleStoryIntroFrameRenderer] Wrote Artifacts/BattleStoryIntro");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void BuildPlate(RectTransform stage, ForgeExportLoader loader, BattleStoryIntroConfig cfg)
        {
            var bg = NewImage("BG", stage);
            Stretch(bg.rectTransform);
            var tex = loader.LoadRelativeTexture(cfg.backgroundImage);
            bg.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.one * 0.5f);
            bg.color = new Color(0.72f, 0.72f, 0.72f, 1f);

            var dim = NewImage("Dim", stage);
            Stretch(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.2f);
        }

        private static void BuildStoryHold(RectTransform stage, ForgeExportLoader loader, BattleStoryIntroConfig cfg)
        {
            BuildPlate(stage, loader, cfg);
            var body = NewBody(stage);
            body.text = string.Join("\n", cfg.storyLines);
            AddPrompt(stage);
        }

        private static void BuildHowToHold(RectTransform stage, ForgeExportLoader loader, BattleStoryIntroConfig cfg)
        {
            BuildPlate(stage, loader, cfg);
            var body = NewBody(stage);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < cfg.howTo.lines.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                string line = cfg.howTo.lines[i];
                foreach (var token in cfg.howTo.emphasize ?? System.Array.Empty<string>())
                {
                    string rich =
                        $"<color=#{ColorUtility.ToHtmlStringRGB(MagentaAccent)}><b>{token}</b></color>";
                    int idx = line.IndexOf(token, System.StringComparison.Ordinal);
                    if (idx >= 0)
                        line = line.Substring(0, idx) + rich + line.Substring(idx + token.Length);
                }
                sb.Append(line);
            }
            body.text = sb.ToString();
            AddPrompt(stage);
        }

        private static void BuildHackFrame(RectTransform stage, ForgeExportLoader loader, BattleStoryIntroConfig cfg)
        {
            BuildPlate(stage, loader, cfg);
            var go = new GameObject("HACK");
            go.transform.SetParent(stage, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(900f, 220f);
            rt.localScale = Vector3.one * 1.15f;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = cfg.countdownSlamBeat;
            tmp.fontSize = 128;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = MagentaAccent;
            tmp.outlineWidth = 0.45f;
            tmp.outlineColor = new Color(MagentaAccent.r, MagentaAccent.g, MagentaAccent.b, 0.95f);
            var font = Resources.Load<TMP_FontAsset>("Fonts/LegacyRuntime SDF");
            if (font != null) tmp.font = font;
        }

        private static TextMeshProUGUI NewBody(RectTransform stage)
        {
            var go = new GameObject("Body");
            go.transform.SetParent(stage, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.08f, 0.22f);
            rt.anchorMax = new Vector2(0.92f, 0.78f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = 42;
            tmp.color = CyanText;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.enableWordWrapping = true;
            tmp.richText = true;
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color(0f, 0.7f, 1f, 0.75f);
            var font = Resources.Load<TMP_FontAsset>("Fonts/LegacyRuntime SDF");
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static void AddPrompt(RectTransform stage)
        {
            var go = new GameObject("Prompt");
            go.transform.SetParent(stage, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(0f, 80f);
            rt.offsetMin = new Vector2(0f, 72f);
            rt.offsetMax = new Vector2(0f, 152f);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = "Tap to continue";
            tmp.fontSize = 36;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            var font = Resources.Load<TMP_FontAsset>("Fonts/LegacyRuntime SDF");
            if (font != null) tmp.font = font;
        }

        private static Image NewImage(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        private static void Save(Camera cam, string path, int width, int height)
        {
            float aspect = width / (float)height;
            cam.aspect = aspect;
            cam.orthographicSize = aspect >= 1f ? 5f : 5f / aspect;
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            cam.targetTexture = null;
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
        }

        private static void Clear(RectTransform stage)
        {
            for (int i = stage.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(stage.GetChild(i).gameObject);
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
