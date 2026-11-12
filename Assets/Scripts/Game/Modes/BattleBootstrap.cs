using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Ensures a BattleController exists whenever Adventure_Puzzle loads, so the battle
    /// screen never depends on scene wiring. Classic/Arcade scenes are untouched.
    /// </summary>
    public static class BattleBootstrap
    {
        private const string PuzzleScene = "Adventure_Puzzle";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure(scene);

        private static void Ensure(Scene scene)
        {
            if (scene.name != PuzzleScene) return;
            if (Object.FindFirstObjectByType<BattleController>() != null) return;
            
            // Strip ALL Classic UI in Adventure mode
            StripClassicUI();
            
            // Create BattleController
            var battleControllerObj = new GameObject("BattleController");
            var battleController = battleControllerObj.AddComponent<BattleController>();
            Debug.Log("[BattleBootstrap] BattleController added to Adventure_Puzzle");
            
            // Re-check after a short delay to catch late-built UI
            battleController.StartCoroutine(RecheckAndStripUI());
        }
        
        /// <summary>
        /// Strips ALL Classic UI canvases except BattleCanvas, world-space sprites, and essential systems.
        /// Keeps: board tiles, camera, EventSystem, audio, BattleCanvas.
        /// </summary>
        private static void StripClassicUI()
        {
            // Disable ALL ScreenSpaceOverlay canvases except BattleCanvas
            var allCanvases = Object.FindObjectsOfType<Canvas>(true);
            foreach (var canvas in allCanvases)
            {
                if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    // Only keep BattleCanvas
                    if (canvas.gameObject.name != "BattleCanvas")
                    {
                        canvas.gameObject.SetActive(false);
                        Debug.Log($"[BattleBootstrap] Disabled Canvas: {canvas.gameObject.name}");
                    }
                }
            }
            
            // Disable specific Classic UI controllers
            DisableComponent<NeonRecall.UI.EndlessArcadeMenuController>();
            DisableComponent<NeonRecall.UI.HUDController>();
            DisableComponent<NeonRecall.UI.StartButtonController>();
            DisableComponent<NeonRecall.UI.PauseController>();
            
            Debug.Log("[BattleBootstrap] Classic UI stripped");
        }
        
        /// <summary>
        /// Re-checks and strips UI after a short delay to catch late-built menus.
        /// </summary>
        private static System.Collections.IEnumerator RecheckAndStripUI()
        {
            yield return new WaitForSeconds(0.5f);
            StripClassicUI();
            yield return new WaitForSeconds(0.5f);
            StripClassicUI();
        }
        
        private static void DisableComponent<T>() where T : MonoBehaviour
        {
            var components = Object.FindObjectsOfType<T>(true);
            foreach (var component in components)
            {
                component.enabled = false; // don't deactivate the GameObject: it may also hold core systems
            }
        }
    }
}
