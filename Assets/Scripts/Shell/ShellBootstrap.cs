using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Game.Modes;
using NeonRecall.UI;
using NeonRecall.Shell.GateHack;
using NeonRecall.IndieForge;

namespace NeonRecall.Shell
{
    /// <summary>
    /// Auto-wires the Adventure shell on Adventure_Puzzle with no Inspector setup.
    /// Prefers GateHack when the Indie Forge export is present; otherwise stub battle.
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

            foreach (var legacy in Object.FindObjectsByType<BattleController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                legacy.enabled = false;
                legacy.gameObject.SetActive(false);
            }

            var host = ShellBattleHost.Ensure();
            IBattleSession session = TryCreateGateHack(host) ?? StubBattleSession.Create(host);
            host.Boot(session);
            Debug.Log($"[ShellBootstrap] Adventure shell ready with {session.GetType().Name}");
        }

        private static IBattleSession TryCreateGateHack(ShellBattleHost host)
        {
            try
            {
                // Validate export exists before committing to GateHack.
                ForgeExportLoader.LoadOrThrow();
                return GateHackBattleSession.Create(host);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[ShellBootstrap] GateHack unavailable, using stub. ({ex.Message})");
                return null;
            }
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
