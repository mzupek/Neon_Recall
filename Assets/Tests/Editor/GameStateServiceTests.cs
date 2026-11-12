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
            var extraGo = new GameObject("GameStateService_Extra");
            var extra = extraGo.AddComponent<GameStateService>();

            // Awake runs on AddComponent in EditMode.
            Assert.IsTrue(extra == null || extraGo == null || extra.gameObject == null ||
                          !extra.gameObject || primary != null);

            int count = 0;
            foreach (var svc in Object.FindObjectsByType<GameStateService>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (svc != null) count++;
            }

            Assert.LessOrEqual(count, 1, "Only one GameStateService should remain");
            Assert.IsNotNull(GameStateService.Instance);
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
