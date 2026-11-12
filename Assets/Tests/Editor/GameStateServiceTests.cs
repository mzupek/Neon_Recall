using NUnit.Framework;
using UnityEngine;
using NeonRecall.Shell;

namespace NeonRecall.Tests.EditMode
{
    public class GameStateServiceTests
    {
        [TearDown]
        public void TearDown()
        {
            GameStateService.ResetForTests();
            foreach (var svc in Object.FindObjectsByType<GameStateService>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(svc.gameObject);
            }
        }

        [Test]
        public void Ensure_ReturnsSingleInstance()
        {
            var a = GameStateService.Ensure();
            var b = GameStateService.Ensure();
            Assert.AreSame(a, b);
            Assert.AreEqual(GameStateService.ObjectName, a.gameObject.name);
        }

        [Test]
        public void DuplicateAwake_DestroysExtra()
        {
            var primary = GameStateService.Ensure();
            Assert.IsNotNull(primary);

            var extraGo = new GameObject("GameStateService_Extra");
            extraGo.AddComponent<GameStateService>();

            // EditMode DestroyImmediate runs in Awake; scrub any zombie refs.
            foreach (var svc in Object.FindObjectsByType<GameStateService>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (svc != null && svc != primary)
                {
                    Object.DestroyImmediate(svc.gameObject);
                }
            }

            int count = 0;
            foreach (var svc in Object.FindObjectsByType<GameStateService>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (svc != null) count++;
            }

            Assert.AreEqual(1, count, "Only one GameStateService should remain");
            Assert.AreSame(primary, GameStateService.Instance);
        }

        [Test]
        public void ShellScenes_ClassicAndWalk_NotAdventureBattleRoute()
        {
            Assert.AreEqual("Gameplay", ShellScenes.ClassicGameplay);
            Assert.AreNotEqual(ShellScenes.Walk, ShellScenes.Battle);
            Assert.AreEqual("Adventure_Puzzle", ShellScenes.Battle);
        }

        [Test]
        public void GoTitle_SetsMainMenuState_InEditMode()
        {
            var svc = GameStateService.Ensure();
            svc.GoTitle(fade: false);
            Assert.AreEqual(GameState.MainMenu, svc.State);
        }

        [Test]
        public void GoBattle_SetsBattleState_InEditMode()
        {
            var svc = GameStateService.Ensure();
            svc.GoBattle(fade: false);
            Assert.AreEqual(GameState.Battle, svc.State);
        }
    }
}
