using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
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
            yield return LoadResults(victory: true, score: 100, hp: 100);
            var ui = Object.FindFirstObjectByType<ResultsController>();
            Assert.IsNotNull(ui);
            yield return new WaitForSecondsRealtime(0.7f);

            Assert.IsTrue(ui.IsVictoryVariant);
            Assert.IsNotNull(GameObject.Find(ResultsController.NextButtonName));
            Assert.IsNull(GameObject.Find(ResultsController.RetryButtonName));
            Assert.IsNotNull(GameObject.Find(ResultsController.TitleButtonName));
            StringAssert.Contains("100", ui.ScoreText.text);
            StringAssert.Contains("100", ui.HpText.text);
            AssertButtonsAligned(ui);
            AssertNoDuplicateRoleLabels();
            AssertMusicAtMostOne();
            yield return CaptureAsTexture("victory_16x9.png", 1920, 1080);
            yield return CaptureAsTexture("victory_iphone_tall.png", 1170, 2532);
        }

        [UnityTest]
        public IEnumerator Defeat_ShowsRetryAndTitle_MissionFailed_NoDuplicateLabels_MusicAtMostOne()
        {
            yield return LoadResults(victory: false, score: 0, hp: 40);
            var ui = Object.FindFirstObjectByType<ResultsController>();
            Assert.IsNotNull(ui);
            yield return new WaitForSecondsRealtime(0.7f);

            Assert.IsFalse(ui.IsVictoryVariant);
            Assert.IsNotNull(GameObject.Find(ResultsController.RetryButtonName));
            Assert.IsNull(GameObject.Find(ResultsController.NextButtonName));
            Assert.IsNotNull(GameObject.Find(ResultsController.TitleButtonName));
            StringAssert.Contains("0", ui.ScoreText.text);
            StringAssert.Contains("40", ui.HpText.text);
            AssertButtonsAligned(ui);
            AssertNoDuplicateRoleLabels();
            AssertMusicAtMostOne();
            yield return CaptureAsTexture("defeat_16x9.png", 1920, 1080);
            yield return CaptureAsTexture("defeat_iphone_tall.png", 1170, 2532);
        }

        [UnityTest]
        public IEnumerator Victory_NextButton_Click_LoadsTitle()
        {
            yield return LoadResults(victory: true, score: 100, hp: 100);
            yield return new WaitForSecondsRealtime(0.7f);
            var next = GameObject.Find(ResultsController.NextButtonName)?.GetComponent<Button>();
            Assert.IsNotNull(next);
            Assert.IsTrue(ClickViaEventSystem(next.gameObject), "NEXT raycast click");
            yield return WaitForScene(ShellScenes.Title, 20f);
            Assert.AreEqual(ShellScenes.Title, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator Victory_TitleButton_Click_LoadsTitle()
        {
            yield return LoadResults(victory: true, score: 100, hp: 100);
            yield return new WaitForSecondsRealtime(0.7f);
            var title = GameObject.Find(ResultsController.TitleButtonName)?.GetComponent<Button>();
            Assert.IsNotNull(title);
            Assert.IsTrue(ClickViaEventSystem(title.gameObject), "TITLE raycast click");
            yield return WaitForScene(ShellScenes.Title, 20f);
            Assert.AreEqual(ShellScenes.Title, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator Defeat_RetryButton_Click_LoadsBattle()
        {
            yield return LoadResults(victory: false, score: 0, hp: 40);
            yield return new WaitForSecondsRealtime(0.7f);
            var retry = GameObject.Find(ResultsController.RetryButtonName)?.GetComponent<Button>();
            Assert.IsNotNull(retry);
            Assert.IsTrue(ClickViaEventSystem(retry.gameObject), "RETRY raycast click");
            yield return WaitForScene(ShellScenes.Battle, 20f);
            Assert.AreEqual(ShellScenes.Battle, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator ThemeSlot_ResultsScreen_ResolvesAssetIds()
        {
            var def = GameDefinitionLoader.LoadOrThrow();
            var slot = def.FindThemeSlot("Results");
            Assert.IsNotNull(slot);
            StringAssert.Contains("results-theme.json", slot.reference);
            var theme = ResultsThemeConfig.ResolveFromDefinition(def);
            Assert.IsNotNull(new ResultsAssetLoader().LoadImage(theme.assets.wristTablet));
            yield return null;
        }

        private static IEnumerator LoadResults(bool victory, int score, int hp)
        {
            var flow = GameFlowManager.Instance;
            flow.ResetRunState();
            flow.PrepareResultsState(victory, score, hp);
            GameStateService.Instance?.DisarmFadeRaycasts();

            var op = SceneManager.LoadSceneAsync(ShellScenes.Results);
            Assert.IsNotNull(op);
            while (!op.isDone) yield return null;
            yield return null;
            yield return null;
            GameStateService.Instance?.DisarmFadeRaycasts();
            Time.timeScale = 1f;

            Assert.AreEqual(ShellScenes.Results, SceneManager.GetActiveScene().name);
            Assert.AreEqual(victory, flow.LastBattleWon);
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

        /// <summary>
        /// Click through the real UI raycast path (not Button.onClick.Invoke).
        /// </summary>
        private static bool ClickViaEventSystem(GameObject target)
        {
            Assert.IsNotNull(EventSystem.current, "EventSystem.current");
            GameStateService.Instance?.DisarmFadeRaycasts();

            var rt = target.GetComponent<RectTransform>();
            Assert.IsNotNull(rt);
            Vector3 world = rt.TransformPoint(rt.rect.center);
            Camera cam = null;
            var canvas = target.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                cam = canvas.worldCamera;
            }
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, world);

            var ped = new PointerEventData(EventSystem.current) { position = screen };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, results);
            Assert.Greater(results.Count, 0, "RaycastAll returned no hits at button screen pos");

            // Prefer a hit on the target hierarchy.
            GameObject clickGo = null;
            foreach (var hit in results)
            {
                if (hit.gameObject == null) continue;
                if (hit.gameObject == target || hit.gameObject.transform.IsChildOf(target.transform) ||
                    target.transform.IsChildOf(hit.gameObject.transform))
                {
                    clickGo = hit.gameObject;
                    break;
                }
            }
            if (clickGo == null) clickGo = results[0].gameObject;

            ped.pointerPressRaycast = results[0];
            ped.pointerCurrentRaycast = results[0];
            ExecuteEvents.Execute(clickGo, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(clickGo, ped, ExecuteEvents.pointerClickHandler);
            ExecuteEvents.Execute(clickGo, ped, ExecuteEvents.pointerUpHandler);

            // Also execute on the Button root so onClick fires if handlers are there.
            var button = target.GetComponent<Button>() ?? target.GetComponentInParent<Button>();
            if (button != null)
            {
                ExecuteEvents.Execute(button.gameObject, ped, ExecuteEvents.pointerClickHandler);
            }
            return true;
        }

        private static void AssertButtonsAligned(ResultsController ui)
        {
            var a = ui.PrimaryButton.GetComponent<RectTransform>();
            var b = ui.TitleButton.GetComponent<RectTransform>();
            Assert.AreEqual(a.sizeDelta.x, b.sizeDelta.x, 1f, "button widths");
            Assert.AreEqual(a.sizeDelta.y, b.sizeDelta.y, 1f, "button heights");
            Assert.AreEqual(a.anchoredPosition.y, b.anchoredPosition.y, 1f, "button row Y");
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
                Assert.LessOrEqual(kv.Value, 1, $"Duplicate TMP role '{kv.Key}'");
            }
        }

        private static void AssertMusicAtMostOne()
        {
            var music = ShellMusicService.Ensure();
            Assert.LessOrEqual(music.CountPlayingMusicSources(), 1, music.DescribePlayingMusic());
        }

        private static IEnumerator CaptureAsTexture(string fileName, int width, int height)
        {
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(ShotDir, fileName);
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex != null)
            {
                if (tex.width != width || tex.height != height)
                {
                    var resized = ResizeTexture(tex, width, height);
                    Object.Destroy(tex);
                    tex = resized;
                }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.Destroy(tex);
            }
            yield return null;
        }

        private static Texture2D ResizeTexture(Texture2D source, int width, int height)
        {
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var result = new Texture2D(width, height, TextureFormat.RGB24, false);
            result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            result.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return result;
        }
    }
}
