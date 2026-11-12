using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Game.Modes;
using NeonRecall.UI;

namespace NeonRecall.Shell
{
    /// <summary>
    /// Auto-wires the Adventure shell on Adventure_Puzzle with no Inspector setup.
    /// Classic Gameplay is never touched.
    /// </summary>
    public static class ShellBootstrap
    {
        private const string BattleScene = ShellScenes.Battle;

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
            if (scene.name != BattleScene) return;
            if (Object.FindFirstObjectByType<ShellBattleHost>() != null) return;

            StripClassicUi();

            // Retire the legacy enemy-HP BattleController for Adventure shell runs.
            foreach (var legacy in Object.FindObjectsByType<BattleController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                legacy.enabled = false;
                legacy.gameObject.SetActive(false);
            }

            var host = ShellBattleHost.Ensure();
            var stub = StubBattleSession.Create(host);
            host.Boot(stub);
            Debug.Log("[ShellBootstrap] Adventure shell + StubBattleSession ready");
        }

        private static void StripClassicUi()
        {
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var canvas in canvases)
            {
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (canvas.gameObject.name == "BattleCanvas") continue;
                canvas.gameObject.SetActive(false);
            }

            DisableComponent<EndlessArcadeMenuController>();
            DisableComponent<HUDController>();
            DisableComponent<StartButtonController>();
            DisableComponent<PauseController>();
        }

        private static void DisableComponent<T>() where T : MonoBehaviour
        {
            foreach (var c in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                c.enabled = false;
            }
        }
    }
}
