using System.IO;
using NeonRecall.IndieForge;
using NeonRecall.Shell;
using NeonRecall.Shell.GateHack;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.EditorTools
{
    /// <summary>
    /// EditMode renderer that builds each GateHack phase frame and saves PNGs.
    /// Used when PlayMode entry is unavailable to MCP.
    /// </summary>
    public static class GateHackFrameRenderer
    {
        public const string ShotDir = "/Users/mzupek/Documents/Agencies/1182/Neon_Recall/Artifacts/GateHackPhases";

        [MenuItem("Neon Recall/Shell/Render GateHack Phase Frames")]
        public static void RenderAll()
        {
            Directory.CreateDirectory(ShotDir);
            var old = GameObject.Find("__GateHackPreviewRoot");
            if (old != null) Object.DestroyImmediate(old);

            var root = new GameObject("__GateHackPreviewRoot");
            var camGo = new GameObject("PreviewCam");
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.02f, 0.05f, 1f);
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.transform.position = new Vector3(0, 0, -10);

            var canvasGo = new GameObject("PreviewCanvas");
            canvasGo.transform.SetParent(root.transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasGo.AddComponent<GraphicRaycaster>();

            AudioVolumeService.EnsureLoaded();
            var music = ShellMusicService.Ensure();
            music.SilenceForeignAudio();
            var loader = ForgeExportLoader.LoadOrThrow();

            var stage = new GameObject("Stage").AddComponent<RectTransform>();
            stage.SetParent(canvas.transform, false);
            Stretch(stage);

            Render(dir: ShotDir, file: "01_vs", loader, stage, cam, FrameKind.Vs);
            Render(dir: ShotDir, file: "02_watch", loader, stage, cam, FrameKind.Watch);
            Render(dir: ShotDir, file: "03_your_turn", loader, stage, cam, FrameKind.YourTurn);
            Render(dir: ShotDir, file: "04_hit", loader, stage, cam, FrameKind.Hit);
            Render(dir: ShotDir, file: "05_lock2_watch", loader, stage, cam, FrameKind.Lock2);
            Render(dir: ShotDir, file: "06_miss", loader, stage, cam, FrameKind.Miss);
            Render(dir: ShotDir, file: "07_finisher", loader, stage, cam, FrameKind.Finisher);

            Clear(stage);
            var label = NewLabel(stage, "RESULTS", new Vector2(0, 0), new Vector2(800, 160), 96);
            label.color = Color.white;
            Save(cam, Path.Combine(ShotDir, "08_results.png"));

            int musicCount = music.CountPlayingMusicSources();
            File.WriteAllText("/tmp/gatehack_phase_capture.txt",
                $"EDITMODE_FRAMES musicCount={musicCount} music={music.DescribePlayingMusic()}\nDONE\n");

            Object.DestroyImmediate(root);
            Debug.Log($"[GateHackFrameRenderer] Wrote frames to {ShotDir}, musicCount={musicCount}");
        }

        private enum FrameKind { Vs, Watch, YourTurn, Hit, Miss, Lock2, Finisher }

        private static void Render(string dir, string file, ForgeExportLoader loader, RectTransform stage, Camera cam, FrameKind kind)
        {
            Clear(stage);

            string bgRel = kind == FrameKind.Finisher
                ? "backgrounds/1793895282784-07_finisher_ko.png"
                : kind == FrameKind.Vs
                    ? "backgrounds/1793895282754-02_vs_intro.png"
                    : "backgrounds/1793895282747-01_establish.png";

            var bg = NewImage("BG", stage);
            Stretch(bg.rectTransform);
            var bgTex = loader.LoadRelativeTexture(bgRel);
            bg.sprite = Sprite.Create(bgTex, new Rect(0, 0, bgTex.width, bgTex.height), new Vector2(0.5f, 0.5f));
            bg.color = Color.white;

            string heroSlot = kind == FrameKind.Hit ? "success" : kind == FrameKind.Miss ? "hurt" : kind == FrameKind.Finisher ? "win" : "ready";
            string droneSlot = kind == FrameKind.Hit ? "hurt" : kind == FrameKind.Miss ? "success" : kind == FrameKind.Finisher ? "defeat" : "ready";
            var heroTex = loader.LoadCharacterSlotTexture(loader.HeroCharacterId, heroSlot);
            var droneTex = loader.LoadCharacterSlotTexture(loader.DroneCharacterId, droneSlot);

            var hero = NewImage("Hero", stage);
            hero.sprite = Sprite.Create(heroTex, new Rect(0, 0, heroTex.width, heroTex.height), Vector2.one * 0.5f);
            hero.preserveAspect = true;
            var drone = NewImage("Drone", stage);
            drone.sprite = Sprite.Create(droneTex, new Rect(0, 0, droneTex.width, droneTex.height), Vector2.one * 0.5f);
            drone.preserveAspect = true;

            if (kind == FrameKind.Vs || kind == FrameKind.Finisher)
            {
                PlaceCenter(hero.rectTransform, new Vector2(-520, -40), new Vector2(420, 420));
                PlaceCenter(drone.rectTransform, new Vector2(520, -40), new Vector2(420, 420));
                if (kind == FrameKind.Vs) NewLabel(stage, "VS", Vector2.zero, new Vector2(400, 120), 72);
            }
            else
            {
                hero.rectTransform.anchorMin = hero.rectTransform.anchorMax = new Vector2(0, 1);
                hero.rectTransform.pivot = new Vector2(0, 1);
                hero.rectTransform.anchoredPosition = new Vector2(40, -100);
                hero.rectTransform.sizeDelta = new Vector2(220, 220);
                PlaceCenter(drone.rectTransform, new Vector2(0, 250), new Vector2(380, 380));
            }

            bool battleChrome = kind == FrameKind.Watch || kind == FrameKind.YourTurn || kind == FrameKind.Hit ||
                                kind == FrameKind.Miss || kind == FrameKind.Lock2;
            if (battleChrome)
            {
                var locks = LockStripView.Create(stage, loader);
                locks.SetVisible(true);
                if (kind == FrameKind.Lock2) locks.SetOpened(1);
                if (kind == FrameKind.Hit) locks.SetUnlocking(0);

                var pad = GatePadView.Create(stage, loader);
                pad.SetVisible(true);
                pad.SetInputEnabled(kind == FrameKind.YourTurn);

                var hp = NewLabel(stage, kind == FrameKind.Miss ? "HP 90/100" : "HP 100/100", new Vector2(-700, 460), new Vector2(280, 40), 28);
                hp.rectTransform.anchorMin = hp.rectTransform.anchorMax = new Vector2(0, 1);
                hp.rectTransform.pivot = new Vector2(0, 1);
                hp.rectTransform.anchoredPosition = new Vector2(220, -40);

                var round = NewLabel(stage, kind == FrameKind.Lock2 ? "LOCK 2/3" : "LOCK 1/3", new Vector2(0, -24), new Vector2(300, 40), 28);
                round.rectTransform.anchorMin = round.rectTransform.anchorMax = new Vector2(0.5f, 1);
                round.rectTransform.pivot = new Vector2(0.5f, 1);

                if (kind == FrameKind.Watch || kind == FrameKind.Lock2) NewLabel(stage, "WATCH", new Vector2(0, 180), new Vector2(700, 90), 64);
                if (kind == FrameKind.YourTurn) NewLabel(stage, "YOUR TURN", new Vector2(0, 180), new Vector2(700, 90), 64);
                if (kind == FrameKind.Miss) NewLabel(stage, "MISS", new Vector2(0, 180), new Vector2(700, 90), 64);

                var pause = NewImage("Pause", stage);
                pause.color = new Color(0f, 0.85f, 0.95f, 0.55f);
                pause.rectTransform.anchorMin = pause.rectTransform.anchorMax = new Vector2(1, 1);
                pause.rectTransform.pivot = new Vector2(1, 1);
                pause.rectTransform.anchoredPosition = new Vector2(-24, -24);
                pause.rectTransform.sizeDelta = new Vector2(64, 64);
                var pauseLabel = NewLabel(pause.rectTransform, "||", Vector2.zero, new Vector2(64, 64), 28);
                pauseLabel.color = Color.white;
                Stretch(pauseLabel.rectTransform);
            }

            Save(cam, Path.Combine(dir, file + ".png"));
            Debug.Log($"[GateHackFrameRenderer] {file} hero={heroSlot} drone={droneSlot} chrome={battleChrome}");
        }

        private static void Save(Camera cam, string path)
        {
            const int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        private static UnityEngine.UI.Image NewImage(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.raycastTarget = false;
            return img;
        }

        private static Text NewLabel(Transform parent, string msg, Vector2 pos, Vector2 size, int fontSize)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.text = msg;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.cyan;
            t.fontSize = fontSize;
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.raycastTarget = false;
            return t;
        }

        private static void PlaceCenter(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(t.GetChild(i).gameObject);
        }
    }
}
