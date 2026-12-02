using System;
using System.IO;
using AdventureLens.Core.Life;
using AdventureLens.Core.Puzzles;
using NeonRecall.Shell.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Batchmode (with graphics, no -nographics) capture of the hover 3/4 view mid-run.
    /// Unity -batchmode -executeMethod NeonRecall.Editor.HoverRunViewCapture.Capture
    /// Optional: -hoverOut /path/to/hover_after.png
    /// </summary>
    public static class HoverRunViewCapture
    {
        public const string DefaultOutput = "/tmp/NeonRecallTests/hover_after.png";

        public static void Capture()
        {
            var path = OutputPath();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                DoCapture(path);
                Debug.Log("[HoverRunViewCapture] wrote " + path + " bytes=" + new FileInfo(path).Length);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[HoverRunViewCapture] " + e);
                EditorApplication.Exit(1);
            }
        }

        private static string OutputPath()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-hoverOut") return args[i + 1];
            }

            return DefaultOutput;
        }

        private static void DoCapture(string path)
        {
            var prev = World1HoverConfig.UseTestTrack;
            World1HoverConfig.UseTestTrack = false;
            try
            {
                var canvasGo = new GameObject("HoverCaptureCanvas", typeof(Canvas), typeof(CanvasScaler));
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var safe = new GameObject("Safe", typeof(RectTransform)).GetComponent<RectTransform>();
                safe.SetParent(canvasGo.transform, false);
                safe.anchorMin = Vector2.zero;
                safe.anchorMax = Vector2.one;
                safe.offsetMin = Vector2.zero;
                safe.offsetMax = Vector2.zero;

                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var view = HoverRunView.Create(safe, font, _ => { });
                var life = new PlayerLife(new PlayerLifeConfig
                {
                    pointsPerHeart = 20,
                    startHearts = 5,
                    maxHearts = 10,
                    refillOnEncounterStart = true
                });
                var run = new HoverRunModule(0, World1HoverConfig.RequiredSymbolsForRun(0, null));
                run.Begin(new PuzzleContext { Life = life, Rng = new SeededRng(7) });
                view.Bind(run);
                view.SetOverlayActive(true);

                // Mid-run: first obstacle is ~8 units ahead, clearly approaching down the center.
                var first = run.Events.Count > 0 ? run.Events[0].Z : 12f;
                var target = Mathf.Max(0.5f, first - 8f);
                var guard = 4000;
                while (run.IsRunning && run.Distance < target && guard-- > 0)
                {
                    run.Tick(0.02f);
                    view.Tick(0.02f);
                }

                view.RenderTrack();
                var tex = view.CopyTrackPixels();
                if (tex == null)
                {
                    throw new InvalidOperationException(
                        "Hover track RenderTexture was not created (graphicsDeviceType=" +
                        SystemInfo.graphicsDeviceType + "). Run this capture without -nographics.");
                }

                var png = tex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(tex);
                File.WriteAllBytes(path, png);
            }
            finally
            {
                World1HoverConfig.UseTestTrack = prev;
            }
        }
    }
}
