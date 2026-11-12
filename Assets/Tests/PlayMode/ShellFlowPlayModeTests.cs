using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using NeonRecall.Game.Modes;
using NeonRecall.Shell;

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
        public IEnumerator Loss_GoesToResults()
        {
            yield return LoadBattle();
            var host = Object.FindFirstObjectByType<ShellBattleHost>();
            Assert.IsNotNull(host);

            host.ReportLoss();
            yield return WaitForScene(ShellScenes.Results);

            Assert.AreEqual(ShellScenes.Results, SceneManager.GetActiveScene().name);
            Assert.AreEqual(false, GameFlowManager.Instance.LastBattleWon);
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
            Object.FindFirstObjectByType<ShellBattleHost>().ReportLoss();
            yield return WaitForScene(ShellScenes.Results);

            GameFlowManager.Instance.ReturnToTitle();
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
