using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Legacy Adventure_Puzzle hook. The reusable shell (NeonRecall.Shell.ShellBootstrap)
    /// now owns battle wiring. This class remains so older scenes and docs still resolve,
    /// but it no longer creates BattleController.
    /// </summary>
    public static class BattleBootstrap
    {
        private const string PuzzleScene = "Adventure_Puzzle";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != PuzzleScene) return;
            Debug.Log("[BattleBootstrap] Deferred to ShellBootstrap for Adventure_Puzzle");
        }
    }
}
