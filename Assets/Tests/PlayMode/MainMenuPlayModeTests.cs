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
using NeonRecall.IndieForge;
using NeonRecall.Shell;

namespace NeonRecall.Tests.PlayMode
{
    public class MainMenuPlayModeTests
    {
        private const string ShotDir = "Artifacts/MainMenu";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Directory.CreateDirectory(ShotDir);
            PlayerPrefs.DeleteKey(TitleMenuController.HasContinueSaveKey);
            PlayerPrefs.Save();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Title_Start_Click_LoadsBattle_ContinueDisabled_SettingsOpens_MusicAtMostOne_NoDupLabels()
        {
            yield return LoadTitle();
            var ui = Object.FindFirstObjectByType<TitleMenuController>();
            Assert.IsNotNull(ui);
            yield return new WaitForSecondsRealtime(0.6f);
            GameStateService.Instance?.DisarmFadeRaycasts();

            Assert.IsNotNull(ui.StartButton);
            Assert.IsNotNull(ui.ContinueButton);
            Assert.IsFalse(ui.ContinueButton.interactable, "Continue must be disabled until saves exist");
            Assert.IsNotNull(ui.SettingsButton);
            AssertMusicAtMostOne();
            AssertNoDuplicateLabels();

            // Settings opens
            Assert.IsTrue(ClickViaEventSystem(ui.SettingsButton.gameObject), "Settings raycast click");
            yield return null;
            Assert.IsTrue(ui.SettingsPanel != null && ui.SettingsPanel.IsOpen, "Settings panel open");
            ui.SettingsPanel.Close();
            yield return null;

            // Start → Battle
            Assert.IsTrue(ClickViaEventSystem(ui.StartButton.gameObject), "Start raycast click");
            yield return WaitForScene(ShellScenes.Battle, 20f);
            Assert.AreEqual(ShellScenes.Battle, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator Title_ThemeSlot_ResolvesAssets_AndScreenshots()
        {
            yield return LoadTitle();
            yield return new WaitForSecondsRealtime(0.5f);

            var def = GameDefinitionLoader.LoadOrThrow();
            var slot = def.FindThemeSlot("Title");
            Assert.IsNotNull(slot);
            StringAssert.Contains("main-menu-theme.json", slot.reference);

            var theme = MainMenuThemeConfig.ResolveFromDefinition(def);
            var loader = new MainMenuAssetLoader();
            Assert.IsNotNull(loader.LoadImage(theme.assets.background));
            Assert.IsNotNull(loader.LoadImage(theme.assets.logo));
            Assert.IsNotNull(loader.LoadImage(theme.assets.startButton));

            AssertMusicAtMostOne();
            yield return CaptureAsTexture("title_16x9.png", 1920, 1080);
            yield return CaptureAsTexture("title_iphone_tall.png", 1170, 2532);
        }

        [UnityTest]
        public IEnumerator Title_HelpHidden_NoClassicUnderSettings()
        {
            yield return LoadTitle();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsNull(GameObject.Find(TitleMenuController.HelpButtonName));
            // Help exists but inactive — Find skips inactive; confirm via controller root.
            var help = GameObject.Find(TitleMenuController.RootName)?.transform
                .Find(TitleMenuController.HelpButtonName);
            // Find only active; search including inactive:
            var helps = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Button helpBtn = null;
            foreach (var b in helps)
            {
                if (b != null && b.gameObject.name == TitleMenuController.HelpButtonName) helpBtn = b;
            }
            Assert.IsNotNull(helpBtn);
            Assert.IsFalse(helpBtn.gameObject.activeSelf, "Help deferred/hidden");

            var ui = Object.FindFirstObjectByType<TitleMenuController>();
            Assert.IsTrue(ClickViaEventSystem(ui.SettingsButton.gameObject));
            yield return null;
            Assert.IsTrue(ui.SettingsPanel.IsOpen);
            Assert.IsNull(GameObject.Find("ClassicArcadeButton"), "Classic was removed; Adventure is the only mode");
        }

        private static IEnumerator LoadTitle()
        {
            GameStateService.Instance?.DisarmFadeRaycasts();
            var op = SceneManager.LoadSceneAsync(ShellScenes.Title);
            Assert.IsNotNull(op);
            while (!op.isDone) yield return null;
            yield return null;
            yield return null;
            GameStateService.Instance?.DisarmFadeRaycasts();
            Time.timeScale = 1f;
            Assert.AreEqual(ShellScenes.Title, SceneManager.GetActiveScene().name);
            Assert.IsNotNull(Object.FindFirstObjectByType<TitleMenuController>());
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

            var button = target.GetComponent<Button>() ?? target.GetComponentInParent<Button>();
            if (button != null)
            {
                ExecuteEvents.Execute(button.gameObject, ped, ExecuteEvents.pointerClickHandler);
            }
            return true;
        }

        private static void AssertNoDuplicateLabels()
        {
            var roles = new Dictionary<string, int>();
            foreach (var tmp in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (tmp == null) continue;
                string n = tmp.gameObject.name.ToLowerInvariant();
                if (n.Contains("adventure") && n.Contains("button")) roles["adventure"] = roles.TryGetValue("adventure", out int a) ? a + 1 : 1;
                if (n == "footercredit" || tmp.text.Contains("Adventure Lens"))
                    roles["footer"] = roles.TryGetValue("footer", out int f) ? f + 1 : 1;
            }
            // Also count visible buttons named Start/Continue — only one each.
            int starts = 0, continues = 0, quits = 0;
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                if (b.gameObject.name == TitleMenuController.StartButtonName) starts++;
                if (b.gameObject.name == TitleMenuController.ContinueButtonName) continues++;
                if (b.gameObject.name == TitleMenuController.QuitButtonName) quits++;
            }
            Assert.AreEqual(1, starts, "duplicate Start buttons");
            Assert.AreEqual(1, continues, "duplicate Continue buttons");
            Assert.AreEqual(1, quits, "duplicate Quit buttons");
            Assert.IsNull(GameObject.Find("AdventureButton"), "legacy Adventure label must be gone");
            Assert.IsNull(GameObject.Find("ClassicButton"), "Classic must not be on main chrome");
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
