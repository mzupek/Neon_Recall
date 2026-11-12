using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.Shell
{
    /// <summary>
    /// Explicit Screen Space Overlay sort orders for Gate Drone battle UI.
    /// Do not rely on transform sibling order for cross-root layering.
    /// Back → front: Background → WorldFX → Fighters → Pad → Hud → Cues → Pause → Fade.
    /// </summary>
    public static class BattleLayerStack
    {
        public const int Background = 100;
        public const int WorldFx = 110;
        public const int Fighters = 200;
        public const int Pad = 300;
        public const int Hud = 400;
        public const int Cues = 500;
        public const int Pause = 600;
        public const int Fade = 5000;

        /// <summary>Fighter height as fraction of reference canvas height (1080).</summary>
        public const float FighterHeightMin = 0.35f;
        public const float FighterHeightMax = 0.45f;
        public const float FighterHeight = 0.40f;

        public static Canvas EnsureOverlayCanvas(string name, int sortingOrder, Transform parent = null)
        {
            GameObject go = null;
            if (parent != null)
            {
                var existing = parent.Find(name);
                if (existing != null) go = existing.gameObject;
            }
            if (go == null)
            {
                var found = GameObject.Find(name);
                if (found != null) go = found;
            }

            Canvas canvas;
            if (go == null)
            {
                go = new GameObject(name);
                if (parent != null) go.transform.SetParent(parent, false);
                canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                go.AddComponent<GraphicRaycaster>();
            }
            else
            {
                canvas = go.GetComponent<Canvas>();
                if (canvas == null) canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                if (go.GetComponent<CanvasScaler>() == null)
                {
                    var scaler = go.AddComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920, 1080);
                    scaler.matchWidthOrHeight = 0.5f;
                }
                if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
            }

            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            return canvas;
        }

        public static void ApplyNestedCanvas(GameObject go, int sortingOrder)
        {
            if (go == null) return;
            var canvas = go.GetComponent<Canvas>();
            if (canvas == null) canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
        }

        public static float FighterPixelHeight(float referenceHeight = 1080f)
        {
            return referenceHeight * FighterHeight;
        }
    }
}
