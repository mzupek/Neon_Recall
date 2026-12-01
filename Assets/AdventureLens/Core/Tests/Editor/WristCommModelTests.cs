using AdventureLens.Core.Comm;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.EditMode
{
    /// <summary>SW9: Wrist Comm HUD model bound to the wrist_comm_hud theme slot; no life of its own.</summary>
    public class WristCommModelTests
    {
        private ContentDatabase _db;

        [SetUp]
        public void SetUp()
        {
            _db = ScriptableObject.CreateInstance<ContentDatabase>();
            _db.commBoard.present = true;
            _db.commBoard.startingPadCount = 4;
            _db.commBoard.maxPadCount = 5;
            for (int i = 1; i <= 5; i++) _db.commBoard.pads.Add(new CommPadRecord { index = i, unlockedByDefault = i <= 4, color = "#111111" });
            _db.shards.Add(new ShardRecord { id = "sh-a", key = "a", padIndex = 2, color = "#2EC4B6", symbolAssetId = "vis-a" });
            _db.shardSets.Add(new ShardSetRecord { id = "set-1", shardIds = { "sh-a" }, sequenceLength = 1, sequence = { 2 } });
            _db.commBoard.powers.Add(new PowerRecord { id = "pw", name = "Pattern Echo", behavior = CommState.EchoBehavior, chargesPerEncounter = 1 });
            _db.themeSlots.Add(new ThemeSlotRecord { id = "ts", key = "wrist_comm_hud", name = "Wrist Comm HUD" });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_db);

        [Test]
        public void Shows_Pads_Locked_Shards_And_Powers()
        {
            var c = new CommState(_db, new FlagStore(_db));
            c.LockInSet("set-1");
            c.UnlockPower("pw");
            var m = WristCommModel.Build(c);
            Assert.IsTrue(m.Visible);
            Assert.AreEqual(5, m.Pads.Count);
            Assert.AreEqual(4, m.UnlockedPadCount);
            Assert.IsFalse(m.Pads[4].Unlocked);
            Assert.IsTrue(m.Pads[1].ShardLocked);
            Assert.AreEqual("#2EC4B6", m.Pads[1].Color, "locked shard colour");
            Assert.AreEqual("vis-a", m.Pads[1].SymbolAssetId);
            Assert.AreEqual("#111111", m.Pads[0].Color);
            Assert.AreEqual(1, m.Powers[0].Charges);
            Assert.IsTrue(m.Powers[0].Available);
        }

        [Test]
        public void Slot_Found_By_Name_When_Key_Missing()
        {
            _db.themeSlots[0].key = null;
            Assert.IsNotNull(WristCommModel.FindSlot(_db));
        }

        [Test]
        public void Hidden_Without_Slot_Or_Board()
        {
            _db.themeSlots.Clear();
            Assert.IsFalse(WristCommModel.Build(new CommState(_db, new FlagStore(_db))).Visible);
            _db.themeSlots.Add(new ThemeSlotRecord { key = "wrist_comm_hud", name = "x" });
            _db.commBoard.present = false;
            Assert.IsFalse(WristCommModel.Build(new CommState(_db, new FlagStore(_db))).Visible);
        }
    }
}
