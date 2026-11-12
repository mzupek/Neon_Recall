using NUnit.Framework;
using UnityEngine;
using NeonRecall.Shell;

namespace NeonRecall.Tests.EditMode
{
    public class ShellPauseHudTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GameStateService.ResetForTests();
            foreach (var p in Object.FindObjectsByType<ShellPauseMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(p.gameObject);
            }

            foreach (var h in Object.FindObjectsByType<ShellHud>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(h.gameObject);
            }
        }

        [Test]
        public void Pause_SetsTimeScaleZero_AndGameStatePaused()
        {
            GameStateService.Ensure().GoBattle(fade: false);
            var pause = ShellPauseMenu.Create();
            pause.Pause();
            Assert.IsTrue(pause.IsPaused);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(GameState.Paused, GameStateService.Instance.State);
            pause.Resume();
            Assert.IsFalse(pause.IsPaused);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(GameState.Battle, GameStateService.Instance.State);
        }

        [Test]
        public void Hud_SupportsUnlockedCalloutApi()
        {
            var hud = ShellHud.Create();
            hud.ShowCallout("UNLOCKED");
            hud.ShowCallout("YOUR TURN", persistent: true);
            hud.HideCalloutImmediate();
            Assert.IsNotNull(hud.PauseButton);
            Assert.Pass();
        }
    }
}
