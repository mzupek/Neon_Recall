using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using NeonRecall.IndieForge;
using NeonRecall.Shell;
using NeonRecall.Shell.GateHack;

namespace NeonRecall.Editor
{
    /// <summary>
    /// EditMode VS-card frame renderer for Artifacts/BattleIntro.
    /// Avoids PlayMode ScreenCapture (often grabs Scene view when Game view is unfocused).
    /// </summary>
    public static class BattleIntroFrameRenderer
    {
        private const string OutDir = "Artifacts/BattleIntro";
        private static readonly Color CyanText = new Color(0.45f, 1f, 1f, 1f);
        private static readonly Color HeroRim = new Color(1f, 0.15f, 0.85f, 0.85f);
        private static readonly Color DroneRim = new Color(0.2f, 1f, 1f, 0.85f);

        [MenuItem("Neon Recall/Shell/Render Battle Intro VS Frames")]
        public static void RenderAll()
        {
            Directory.CreateDirectory(OutDir);
            var old = GameObject.Find("__BattleIntroPreviewRoot");
            if (old != null) Object.DestroyImmediate(old);

            var root = new GameObject("__BattleIntroPreviewRoot");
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

                var loader = ForgeExportLoader.LoadOrThrow();
                BuildCard(stage, loader, progress: 0.35f, showPrompt: false);
                Save(cam, Path.Combine(OutDir, "vs_mid_anim.png"), 1920, 1080);

                Clear(stage);
                BuildCard(stage, loader, progress: 1f, showPrompt: true);
                Save(cam, Path.Combine(OutDir, "vs_hold_16x9.png"), 1920, 1080);
                File.Copy(Path.Combine(OutDir, "vs_hold_16x9.png"),
                    Path.Combine(OutDir, "vs_hold_gameview.png"), true);
                Save(cam, Path.Combine(OutDir, "vs_hold_iphone_tall.png"), 1170, 2532);

                File.WriteAllText(Path.Combine(OutDir, "capture_status.txt"),
                    "EDITMODE_FRAMES\nmid+hold_16x9+hold_tall\nDONE\n");
                Debug.Log("[BattleIntroFrameRenderer] Wrote Artifacts/BattleIntro frames");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void BuildCard(RectTransform stage, ForgeExportLoader loader, float progress, bool showPrompt)
        {
            // Background plate ~25% dim.
            var bg = NewImage("BG", stage);
            Stretch(bg.rectTransform);
            var bgTex = loader.LoadRelativeTexture("backgrounds/1793895282754-02_vs_intro.png");
            bg.sprite = Sprite.Create(bgTex, new Rect(0, 0, bgTex.width, bgTex.height), Vector2.one * 0.5f);
            bg.color = new Color(0.75f, 0.75f, 0.75f, 1f);

            var dim = NewImage("Dim", stage);
            Stretch(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.08f);

            var vig = NewImage("Vignette", stage);
            Stretch(vig.rectTransform);
            vig.sprite = Sprite.Create(BuildVignette(128), new Rect(0, 0, 128, 128), Vector2.one * 0.5f);
            vig.color = new Color(0f, 0f, 0f, 0.7f);

            float hPx = BattleLayerStack.FighterPixelHeight() * StoryboardPlayer.VersusFighterScale;
            float push = Mathf.Lerp(1f, StoryboardPlayer.VersusPushInScale, Smooth(progress));
            stage.localScale = Vector3.one * push;

            float slide = Smooth(Mathf.Clamp01(progress / 0.72f));
            float slam = Mathf.Clamp01((progress - 0.28f) / 0.45f);
            slam = 1f - Mathf.Pow(1f - slam, 3f);

            Vector2 heroHold = new Vector2(-(hPx * 0.52f + 40f), 36f);
            Vector2 droneHold = new Vector2(hPx * 0.52f + 40f, 48f);
            Vector2 heroPos = Vector2.Lerp(heroHold + new Vector2(-720f, 0f), heroHold, slide);
            Vector2 dronePos = Vector2.Lerp(droneHold + new Vector2(720f, 0f), droneHold, slide);

            var heroTex = loader.LoadCharacterSlotTexture(loader.HeroCharacterId, "ready");
            var droneTex = loader.LoadCharacterSlotTexture(loader.DroneCharacterId, "ready");

            PlaceFighter(stage, "HeroRim", heroTex, heroPos, new Vector2(hPx + 36f, hPx + 36f), HeroRim);
            PlaceFighter(stage, "Hero", heroTex, heroPos, new Vector2(hPx, hPx), Color.white, HeroRim);
            PlaceFighter(stage, "DroneRim", droneTex, dronePos, new Vector2(hPx * 1.05f + 36f, hPx * 1.05f + 36f), DroneRim);
            PlaceFighter(stage, "Drone", droneTex, dronePos, new Vector2(hPx * 1.05f, hPx * 1.05f), Color.white, DroneRim);

            var title = NewTmp(stage, "BATTLE AT THE GATE", 58);
            title.color = CyanText;
            title.fontStyle = FontStyles.Bold;
            title.outlineWidth = 0.28f;
            title.outlineColor = new Color(0f, 0.75f, 1f, 0.85f);
            var titleRt = title.rectTransform;
            titleRt.anchorMin = titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.sizeDelta = new Vector2(1600f, 110f);
            titleRt.anchoredPosition = new Vector2(0f, -36f);

            float vsScale = progress >= 1f ? 1f : Mathf.Lerp(2.6f, 0.92f, slam);
            if (slam > 0.85f && progress < 1f)
                vsScale = Mathf.Lerp(0.92f, 1f, (slam - 0.85f) / 0.15f);
            var vs = NewTmp(stage, "VS", 180);
            vs.color = new Color(1f, 0.95f, 1f, 1f);
            vs.fontStyle = FontStyles.Bold;
            vs.outlineWidth = 0.55f;
            vs.outlineColor = new Color(1f, 0.1f, 0.75f, 1f);
            var vsRt = vs.rectTransform;
            vsRt.anchorMin = vsRt.anchorMax = new Vector2(0.5f, 0.5f);
            vsRt.pivot = new Vector2(0.5f, 0.5f);
            vsRt.sizeDelta = new Vector2(420f, 220f);
            vsRt.anchoredPosition = new Vector2(0f, 40f);
            vsRt.localScale = Vector3.one * vsScale;
            var vsCg = vs.gameObject.AddComponent<CanvasGroup>();
            vsCg.alpha = Mathf.Clamp01(slam * 1.35f);

            if (showPrompt)
            {
                var prompt = NewTmp(stage, "Tap to continue", 36);
                prompt.color = Color.white;
                var pRt = prompt.rectTransform;
                pRt.anchorMin = new Vector2(0f, 0f);
                pRt.anchorMax = new Vector2(1f, 0f);
                pRt.pivot = new Vector2(0.5f, 0f);
                pRt.sizeDelta = new Vector2(0f, 80f);
                pRt.offsetMin = new Vector2(0f, 72f);
                pRt.offsetMax = new Vector2(0f, 152f);
            }
        }

        private static void PlaceFighter(
            RectTransform stage, string name, Texture2D tex, Vector2 pos, Vector2 size, Color tint,
            Color? outline = null)
        {
            var img = NewImage(name, stage);
            img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.one * 0.5f);
            img.preserveAspect = true;
            img.color = tint;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            if (outline.HasValue && name is "Hero" or "Drone")
            {
                var o = img.gameObject.AddComponent<Outline>();
                o.effectColor = outline.Value;
                o.effectDistance = new Vector2(5f, -5f);
            }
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

        private static TextMeshProUGUI NewTmp(Transform parent, string text, float size)
        {
            var go = new GameObject("TMP_" + text);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            var font = Resources.Load<TMP_FontAsset>("Fonts/LegacyRuntime SDF");
            if (font != null) tmp.font = font;
            return tmp;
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
            stage.localScale = Vector3.one;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private static Texture2D BuildVignette(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - cx) / cx;
                float dy = (y - cy) / cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((d - 0.35f) / 0.75f);
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, a * a));
            }
            tex.Apply(false, true);
            return tex;
        }
    }
}
