using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TMPro;
using NeonRecall.Game.Modes;
using NeonRecall.IndieForge;
using NeonRecall.Shell;
using NeonRecall.UI;

namespace NeonRecall.Tests.PlayMode
{
    public class ResultsScreenPlayModeTests
    {
        private const string ShotDir = "Artifacts/ResultsScreen";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Directory.CreateDirectory(ShotDir);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Victory_ShowsNextAndTitle_LiveStats_NoDuplicateLabels_MusicAtMostOne()
        {
            yield return GoToResults(victory: true, scoreExpect: 100, hp: 100);
            var ui = Object.FindFirstObjectByType<ResultsController>();
            Assert.IsNotNull(ui);
            yield return new WaitForSecondsRealtime(0.6f);

            Assert.IsTrue(ui.IsVictoryVariant);
            Assert.IsNotNull(GameObject.Find(ResultsController.NextButtonName), "NEXT button");
            Assert.IsNull(GameObject.Find(ResultsController.RetryButtonName), "RETRY must be hidden on victory");
            Assert.IsNotNull(GameObject.Find(ResultsController.TitleButtonName), "TITLE button");

            Assert.IsNotNull(ui.ScoreText);
            Assert.IsNotNull(ui.HpText);
            StringAssert.Contains("100", ui.ScoreText.text);
            StringAssert.Contains("100", ui.HpText.text);
            Assert.IsNotNull(ui.OutcomeImage);
            Assert.IsNotNull(ui.OutcomeImage.sprite);

            AssertNoDuplicateRoleLabels();
            AssertMusicAtMostOne();

            yield return Capture("victory_16x9.png", 1920, 1080);
            yield return Capture("victory_iphone_tall.png", 1170, 2532);
        }

        [UnityTest]
        public IEnumerator Defeat_ShowsRetryAndTitle_MissionFailed_NoDuplicateLabels_MusicAtMostOne()
        {
            yield return GoToResults(victory: false, scoreExpect: 0, hp: 40);
            var ui = Object.FindFirstObjectByType<ResultsController>();
            Assert.IsNotNull(ui);
            yield return new WaitForSecondsRealtime(0.6f);

            Assert.IsFalse(ui.IsVictoryVariant);
            Assert.IsNotNull(GameObject.Find(ResultsController.RetryButtonName), "RETRY button");
            Assert.IsNull(GameObject.Find(ResultsController.NextButtonName), "NEXT must be hidden on defeat");
            Assert.IsNotNull(GameObject.Find(ResultsController.TitleButtonName), "TITLE button");

            Assert.IsNotNull(ui.ScoreText);
            Assert.IsNotNull(ui.HpText);
            StringAssert.Contains("0", ui.ScoreText.text);
            StringAssert.Contains("40", ui.HpText.text);
            Assert.IsNotNull(ui.OutcomeImage);
            Assert.IsNotNull(ui.OutcomeImage.sprite);

            AssertNoDuplicateRoleLabels();
            AssertMusicAtMostOne();

            yield return Capture("defeat_16x9.png", 1920, 1080);
            yield return Capture("defeat_iphone_tall.png", 1170, 2532);
        }

        [UnityTest]
        public IEnumerator ThemeSlot_ResultsScreen_ResolvesAssetIds()
        {
            var def = GameDefinitionLoader.LoadOrThrow();
            var slot = def.FindThemeSlot("Results");
            Assert.IsNotNull(slot, "Definition must include Results Screen theme slot (Unity copy + Matt patch)");
            StringAssert.Contains("results-theme.json", slot.reference);

            var theme = ResultsThemeConfig.ResolveFromDefinition(def);
            Assert.AreEqual("e9c68a86-7a87-4cb6-8a0a-2b3d9bd93551", theme.assets.wristTablet);
            Assert.AreEqual("5172c537-a3f5-4898-922e-52e7a10c219f", theme.assets.victoryTitle);
            Assert.AreEqual("84569fed-d3ff-4f4d-8fce-2aa1a5efc493", theme.assets.missionFailedTitle);

            var loader = new ResultsAssetLoader();
            Assert.IsNotNull(loader.LoadImage(theme.assets.wristTablet));
            Assert.IsNotNull(loader.LoadImage(theme.assets.victoryTitle));
            Assert.IsNotNull(loader.LoadImage(theme.assets.missionFailedTitle));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Next_ReturnsToTitle()
        {
            yield return GoToResults(victory: true, scoreExpect: 100, hp: 100);
            yield return new WaitForSecondsRealtime(0.3f);
            GameFlowManager.Instance.ReturnToTitle();
            yield return WaitForScene(ShellScenes.Title);
            Assert.AreEqual(ShellScenes.Title, SceneManager.GetActiveScene().name);
        }

        private static IEnumerator GoToResults(bool victory, int scoreExpect, int hp)
        {
            // Bootstrap DDOL services the same way ShellFlow tests do.
            GameFlowManager.Instance.ResetRunState();
            var battleOp = SceneManager.LoadSceneAsync(ShellScenes.Battle);
            Assert.IsNotNull(battleOp);
            while (!battleOp.isDone) yield return null;
            yield return null;

            GameFlowManager.Instance.SetPlayerHp(hp);
            if (victory)
            {
                // CompleteEncounter(true) adds 100 score then routes to Results.
                GameFlowManager.Instance.CompleteEncounter(true);
            }
            else
            {
                GameFlowManager.Instance.CompleteEncounter(false);
            }

            yield return WaitForScene(ShellScenes.Results);
            Assert.AreEqual(ShellScenes.Results, SceneManager.GetActiveScene().name);
            Assert.AreEqual(victory, GameFlowManager.Instance.LastBattleWon);
            if (victory) Assert.AreEqual(scoreExpect, GameFlowManager.Instance.Score);
            Assert.AreEqual(hp, GameFlowManager.Instance.PlayerHP);
        }

        private static IEnumerator WaitForScene(string name, float timeout = 15f)
        {
            float t = 0f;
            while (SceneManager.GetActiveScene().name != name && t < timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(name, SceneManager.GetActiveScene().name, $"Timed out waiting for {name}");
        }

        private static void AssertNoDuplicateRoleLabels()
        {
            var roles = new Dictionary<string, int>();
            foreach (var tmp in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (tmp == null || tmp.gameObject.name == "Label") continue;
                string n = tmp.gameObject.name.Replace("Text", "").ToLowerInvariant();
                if (n != "score" && n != "hp" && n != "title" && n != "outcometitle") continue;
                roles[n] = roles.TryGetValue(n, out int c) ? c + 1 : 1;
            }
            foreach (var kv in roles)
            {
                Assert.LessOrEqual(kv.Value, 1, $"Duplicate TMP role '{kv.Key}' count={kv.Value}");
            }
        }

        private static void AssertMusicAtMostOne()
        {
            var music = ShellMusicService.Ensure();
            int playing = music.CountPlayingMusicSources();
            Assert.LessOrEqual(playing, 1, $"Expected ≤1 music source, got {playing}: {music.DescribePlayingMusic()}");
        }

        private static IEnumerator Capture(string fileName, int width, int height)
        {
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
            yield return null;
            yield return new WaitForEndOfFrame();
            // Allow LateUpdate cover-crop to settle.
            yield return null;
            yield return new WaitForEndOfFrame();

            string path = Path.Combine(ShotDir, fileName);
            ScreenCapture.CaptureScreenshot(path);
            // CaptureScreenshot is async to disk — wait a couple frames.
            yield return null;
            yield return new WaitForSecondsRealtime(0.25f);
            Debug.Log($"[ResultsScreenPlayModeTests] wrote {path} ({width}x{height})");
        }
    }
}
