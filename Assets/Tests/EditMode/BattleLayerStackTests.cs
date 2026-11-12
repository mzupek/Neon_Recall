using NUnit.Framework;
using UnityEngine;
using NeonRecall.Shell;

namespace NeonRecall.Tests.EditMode
{
    public class BattleLayerStackTests
    {
        [Test]
        public void SortOrders_AreStrictlyIncreasing_BackToFront()
        {
            Assert.Less(BattleLayerStack.Background, BattleLayerStack.WorldFx);
            Assert.Less(BattleLayerStack.WorldFx, BattleLayerStack.Fighters);
            Assert.Less(BattleLayerStack.Fighters, BattleLayerStack.Pad);
            Assert.Less(BattleLayerStack.Pad, BattleLayerStack.Hud);
            Assert.Less(BattleLayerStack.Hud, BattleLayerStack.Cues);
            Assert.Less(BattleLayerStack.Cues, BattleLayerStack.Pause);
            Assert.Less(BattleLayerStack.Pause, BattleLayerStack.Fade);
        }

        [Test]
        public void FighterHeight_IsBetween35And45Percent()
        {
            Assert.GreaterOrEqual(BattleLayerStack.FighterHeight, BattleLayerStack.FighterHeightMin);
            Assert.LessOrEqual(BattleLayerStack.FighterHeight, BattleLayerStack.FighterHeightMax);
            float px = BattleLayerStack.FighterPixelHeight(1080f);
            Assert.AreEqual(1080f * BattleLayerStack.FighterHeight, px, 0.01f);
        }

        [Test]
        public void EnsureOverlayCanvas_AppliesOverrideSortingOrder()
        {
            var canvas = BattleLayerStack.EnsureOverlayCanvas("TestBattleCanvas_Hud", BattleLayerStack.Hud);
            Assert.IsNotNull(canvas);
            Assert.IsTrue(canvas.overrideSorting);
            Assert.AreEqual(BattleLayerStack.Hud, canvas.sortingOrder);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Object.DestroyImmediate(canvas.gameObject);
        }
    }
}
