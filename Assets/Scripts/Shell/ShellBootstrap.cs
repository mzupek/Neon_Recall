using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Game.Modes;
using NeonRecall.Game.Audio;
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
            SilenceLegacyAudio();
            DisableLegacyBattleDrivers();

            var host = ShellBattleHost.Ensure();
            IBattleSession session = TryCreateGateDrone(host) ?? StubBattleSession.Create(host);
            host.Boot(session);
            Debug.Log($"[ShellBootstrap] Adventure shell ready with {session.GetType().Name}");
        }

        private static void DisableLegacyBattleDrivers()
        {
            // Keep objects in the scene (do not delete) but ensure they cannot drive state or audio.
            foreach (var legacy in Object.FindObjectsByType<BattleController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                legacy.enabled = false;
                legacy.gameObject.SetActive(false);
            }

            foreach (var gh in Object.FindObjectsByType<GateHackBattleSession>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                gh.enabled = false;
                gh.gameObject.SetActive(false);
            }

            DisableComponent<GameModeController>();
            DisableComponent<EndlessArcadeMode>();
            DisableComponent<GuidedLevelMode>();
            DisableComponent<NeonRecall.Game.Theme.ThemeManager>();
            DisableComponent<NeonRecall.Game.Input.InputManager>();
            DisableComponent<NeonRecall.Game.Pattern.SequencePlayer>();
            DisableComponent<NeonRecall.Game.Pattern.PatternManager>();
        }

        private static IBattleSession TryCreateGateDrone(ShellBattleHost host)
        {
            try
            {
                // Framework path: Core EncounterRunner + memory_pad. StoryboardPlayer stays sidelined.
                // Step 4: rules come from the baked ContentDatabase, so definition.json is no longer required here.
                ForgeExportLoader.LoadOrThrow();
                return Framework.GateDroneEncounter.Create(host);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[ShellBootstrap] GateDroneEncounter unavailable, using stub. ({ex.Message})");
                return null;
            }
        }

        private static void StripClassicUi()
        {
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var canvas in canvases)
            {
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay &&
                    canvas.renderMode != RenderMode.ScreenSpaceCamera)
                {
                    continue;
                }
                if (canvas.gameObject.name == "BattleCanvas") continue;
                canvas.gameObject.SetActive(false);
            }

            DisableComponent<EndlessArcadeMenuController>();
            DisableComponent<HUDController>();
            DisableComponent<StartButtonController>();
            DisableComponent<PauseController>();
            DisableComponent<AdventureHUD>();
            DisableComponent<ModeSelectionController>();
            DisableComponent<EndlessArcadeMenuController>();
            DisableComponent<LevelProgressionMenuController>();
            DisableComponent<GameOverController>();
            DisableComponent<CountdownController>();

            // Hide Classic board / neon-grid clutter so storyboard reads as the battle stage.
            HideByName(
                "BoardSpawner",
                "BoardVisualsController",
                "PatternManager",
                "SequencePlayer",
                "BackgroundCanvas",
                "Canvas HUD",
                "MainMenuCanvas",
                "GameOverCanvas",
                "AdventureHUD",
                "BonusParticleEffect");
        }

        private static void SilenceLegacyAudio()
        {
            AudioVolumeService.EnsureLoaded();
            var music = ShellMusicService.Ensure();
            music.SilenceForeignAudio();

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.StopBackgroundMusic();
            }

            foreach (var pac in Object.FindObjectsByType<PatternAudioController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                pac.enabled = false;
            }
        }

        private static void HideByName(params string[] names)
        {
            foreach (var root in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (root == null || root.parent != null) continue; // roots only
                foreach (var name in names)
                {
                    if (root.name == name)
                    {
                        root.gameObject.SetActive(false);
                    }
                }
            }

            // Also hide non-root AdventureHUD if nested.
            foreach (var name in names)
            {
                var go = GameObject.Find(name);
                if (go != null) go.SetActive(false);
            }
        }

        private static void DisableComponent<T>() where T : MonoBehaviour
        {
            foreach (var c in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                c.enabled = false;
                if (c.gameObject != null && c is AdventureHUD)
                {
                    c.gameObject.SetActive(false);
                }
            }
        }
    }
}
