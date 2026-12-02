using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using NeonRecall.Game.Modes;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;

namespace NeonRecall.Tests.PlayMode
{
    public class ShellFlowPlayModeTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            PlayerPrefs.DeleteKey(AudioVolumeService.MusicPrefsKey);
            PlayerPrefs.DeleteKey(AudioVolumeService.SfxPrefsKey);
            PlayerPrefs.Save();
            AudioVolumeService.ResetForTests();
            AdventureSessionService.ResetForTests();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Win_GoesToResults()
        {
            yield return LoadBattle();
            var host = Object.FindFirstObjectByType<ShellBattleHost>();
            Assert.IsNotNull(host, "ShellBattleHost should auto-bootstrap");

            host.ReportWin();
            yield return WaitForScene(ShellScenes.Results);

            Assert.AreEqual(ShellScenes.Results, SceneManager.GetActiveScene().name);
            Assert.AreEqual(true, GameFlowManager.Instance.LastBattleWon);
        }

        [UnityTest]
        public IEnumerator Loss_ShowsContinueScreen_NotResults()
        {
            yield return LoadBattle();
            var host = Object.FindFirstObjectByType<ShellBattleHost>();
            Assert.IsNotNull(host);

            host.ReportLoss();
            yield return null;
            yield return null;

            Assert.AreEqual(ShellScenes.Battle, SceneManager.GetActiveScene().name, "Adventure loss stays on the continue screen");
            Assert.IsNotNull(host.ContinueScreen);
            Assert.IsTrue(host.ContinueScreen.IsShowing);
            Assert.AreEqual(false, GameFlowManager.Instance.LastBattleWon);
        }

        [UnityTest]
        public IEnumerator Continue_ReturnsToWorldStart_WithAFreshBattle()
        {
            yield return LoadBattle();
            var host = Object.FindFirstObjectByType<ShellBattleHost>();
            host.ReportLoss();
            yield return null;

            // Continue goes to the lost encounter's world start: World 1 (Adventure_World1), not straight back to the Gate.
            host.ContinueScreen.Continue();
            float guard = 10f;
            while (guard > 0f && (SceneManager.GetActiveScene().name != ShellScenes.World1 || World1Director.Active == null))
            {
                guard -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(ShellScenes.World1, SceneManager.GetActiveScene().name);
            Assert.IsNotNull(World1Director.Active, "World 1 starts again");
            Assert.IsNotNull(World1Director.Active.Flow);
            Assert.IsTrue(World1Director.Active.Flow.IsReplay);
            Assert.IsNull(GameFlowManager.Instance.LastBattleWon);
            Assert.AreEqual(1, AdventureSessionService.Current.Continues);
        }

        [UnityTest]
        public IEnumerator Retry_ReloadsBattle()
        {
            yield return LoadBattle();
            Object.FindFirstObjectByType<ShellBattleHost>().ReportWin();
            yield return WaitForScene(ShellScenes.Results);

            GameFlowManager.Instance.RetryAdventure();
            yield return WaitForScene(ShellScenes.Battle);

            Assert.AreEqual(ShellScenes.Battle, SceneManager.GetActiveScene().name);
            Assert.IsNotNull(Object.FindFirstObjectByType<ShellBattleHost>());
            Assert.IsNull(GameFlowManager.Instance.LastBattleWon);
        }

        [UnityTest]
        public IEnumerator Quit_GoesToTitle()
        {
            yield return LoadBattle();
            var host = Object.FindFirstObjectByType<ShellBattleHost>();
            host.ReportLoss();
            yield return null;

            // No map run is active (the battle was loaded directly), so Quit to map falls back to Title.
            host.ContinueScreen.QuitToMap();
            yield return WaitForScene(ShellScenes.Title);

            Assert.AreEqual(ShellScenes.Title, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator Pause_StopsTime()
        {
            yield return LoadBattle();
            var pause = Object.FindFirstObjectByType<ShellPauseMenu>();
            Assert.IsNotNull(pause);

            pause.Pause();
            Assert.IsTrue(pause.IsPaused);
            Assert.AreEqual(0f, Time.timeScale);

            pause.Resume();
            Assert.IsFalse(pause.IsPaused);
            Assert.Greater(Time.timeScale, 0f);
        }

        [UnityTest]
        public IEnumerator VolumeSettings_PersistAcrossReload()
        {
            AudioVolumeService.SetMusicVolume(0.42f);
            AudioVolumeService.SetSfxVolume(0.63f);
            AudioVolumeService.ResetForTests();

            Assert.AreEqual(0.42f, AudioVolumeService.MusicVolume, 0.001f);
            Assert.AreEqual(0.63f, AudioVolumeService.SfxVolume, 0.001f);
            yield return null;
        }

        private static IEnumerator LoadBattle()
        {
            GameFlowManager.Instance.ResetRunState();
            var op = SceneManager.LoadSceneAsync(ShellScenes.Battle);
            Assert.IsNotNull(op, "Adventure_Puzzle must be in Build Settings");
            while (!op.isDone) yield return null;
            yield return null;
            yield return null;
        }

        private static IEnumerator WaitForScene(string sceneName, float timeoutSeconds = 5f)
        {
            float elapsed = 0f;
            while (SceneManager.GetActiveScene().name != sceneName && elapsed < timeoutSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(sceneName, SceneManager.GetActiveScene().name, $"Timed out waiting for {sceneName}");
        }
    }
}
