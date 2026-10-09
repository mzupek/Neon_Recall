using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeonRecall.UI
{
    /// <summary>
    /// Automatically wraps the contents of screen-space UI canvases in a "SafeArea"
    /// rect driven by <see cref="SafeAreaHandler"/>, so HUD/menu elements respect
    /// notches and the home indicator on iOS (especially in landscape).
    /// BackgroundCanvas is intentionally excluded so backgrounds bleed edge-to-edge.
    /// </summary>
    public static class SafeAreaBootstrap
    {
        private static readonly HashSet<string> TargetCanvasNames = new HashSet<string>
        {
            "MainMenuCanvas",
            "Canvas HUD",
            "GameOverCanvas",
        };

        /// <summary>
        /// Children that must keep covering the full screen (e.g. screen-dimming
        /// overlays). These stay direct children of the canvas instead of being
        /// moved into the inset SafeArea rect.
        /// </summary>
        private static readonly HashSet<string> FullBleedChildren = new HashSet<string>
        {
            "PhaseBanner",
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            ApplyToScene();
            SceneManager.sceneLoaded += (_, _) => ApplyToScene();
        }

        private static void ApplyToScene()
        {
            // Include inactive canvases (e.g. GameOverCanvas starts disabled).
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (Canvas canvas in canvases)
            {
                if (!TargetCanvasNames.Contains(canvas.gameObject.name)) continue;
                if (canvas.renderMode == RenderMode.WorldSpace) continue;
                WrapInSafeArea(canvas);
            }
        }

        private static void WrapInSafeArea(Canvas canvas)
        {
            Transform canvasTransform = canvas.transform;

            Transform existing = canvasTransform.Find("SafeArea");
            RectTransform safeRect;
            if (existing != null)
            {
                safeRect = (RectTransform)existing;
            }
            else
            {
                var safeGo = new GameObject("SafeArea", typeof(RectTransform));
                safeRect = (RectTransform)safeGo.transform;
                safeRect.SetParent(canvasTransform, false);
                safeRect.anchorMin = Vector2.zero;
                safeRect.anchorMax = Vector2.one;
                safeRect.offsetMin = Vector2.zero;
                safeRect.offsetMax = Vector2.zero;
                safeRect.localScale = Vector3.one;
            }

            // Move all other children under the SafeArea rect, preserving order.
            // Full-bleed overlays (screen dimmers etc.) stay on the canvas itself.
            var toMove = new List<Transform>();
            foreach (Transform child in canvasTransform)
            {
                if (child == safeRect) continue;
                if (FullBleedChildren.Contains(child.name)) continue;
                toMove.Add(child);
            }
            foreach (Transform child in toMove)
            {
                child.SetParent(safeRect, false);
            }

            // SafeArea renders first so full-bleed overlays draw on top of HUD content.
            safeRect.SetSiblingIndex(0);

            if (safeRect.GetComponent<SafeAreaHandler>() == null)
            {
                safeRect.gameObject.AddComponent<SafeAreaHandler>();
            }

            Debug.Log($"[SafeAreaBootstrap] Wrapped '{canvas.gameObject.name}' contents in SafeArea ({toMove.Count} children moved).");
        }
    }
}
