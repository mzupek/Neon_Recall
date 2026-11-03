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
            
            // Hide Classic start menu and HUD in Adventure mode
            HideClassicUI();
            
            new GameObject("BattleController").AddComponent<BattleController>();
            Debug.Log("[BattleBootstrap] BattleController added to Adventure_Puzzle");
        }
        
        /// <summary>
        /// Hides Classic start menu and HUD in Adventure_Puzzle so battle screen is clean.
        /// </summary>
        private static void HideClassicUI()
        {
            // Hide Classic start menu (EndlessArcadePanel with PLAY/CONTINUE)
            var arcadeMenu = Object.FindFirstObjectByType<NeonRecall.UI.EndlessArcadeMenuController>();
            if (arcadeMenu != null)
            {
                arcadeMenu.gameObject.SetActive(false);
                Debug.Log("[BattleBootstrap] Hidden Classic start menu");
            }
            
            // Hide Classic HUD (energy, streak, score, level)
            var hud = Object.FindFirstObjectByType<NeonRecall.UI.HUDController>();
            if (hud != null)
            {
                hud.gameObject.SetActive(false);
                Debug.Log("[BattleBootstrap] Hidden Classic HUD");
            }
        }
    }
}
