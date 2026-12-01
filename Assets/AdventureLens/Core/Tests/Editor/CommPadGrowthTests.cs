using System.Collections.Generic;
using AdventureLens.Core.Comm;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;
using AdventureLens.Core.Flow;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.EditMode
{
    /// <summary>SW6: pads start at startingPadCount, grow with addPad up to max, unlocksOn applies automatically.</summary>
    public class CommPadGrowthTests
    {
        private ContentDatabase _db;

        [SetUp]
        public void SetUp()
        {
            _db = ScriptableObject.CreateInstance<ContentDatabase>();
            _db.commBoard.present = true;
            _db.commBoard.startingPadCount = 4;
            _db.commBoard.maxPadCount = 7;
            for (int i = 1; i <= 7; i++)
            {
                _db.commBoard.pads.Add(new CommPadRecord { index = i, unlockedByDefault = i <= 4 });
            }

            _db.commBoard.pads[6].unlocksOnSetId = "set-major";
            _db.commBoard.pads[5].unlocksOnTokenId = "tok-1";
            _db.flags.Add(new FlagRecord { id = "f-pads", key = CommState.PadsMirrorFlagKey, type = FlagType.Int, defaultValue = new FlagValue { type = FlagType.Int, intValue = 4 } });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_db);

        [Test]
        public void Starts_At_Starting_Pad_Count()
        {
            var c = new CommState(_db, new FlagStore(_db));
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, c.UnlockedPadList());
            Assert.AreEqual(7, c.MaxPadCount);
        }

        [Test]
        public void Starts_From_Count_When_No_Default_Marks()
        {
            foreach (var p in _db.commBoard.pads) p.unlockedByDefault = false;
            var c = new CommState(_db, new FlagStore(_db));
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, c.UnlockedPadList());
        }

        [Test]
        public void No_Board_Data_Is_The_Classic_Four_Pads()
        {
            _db.commBoard.present = false;
            var c = new CommState(_db, new FlagStore(_db));
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, c.UnlockedPadList());
            Assert.AreEqual(4, c.MaxPadCount);
        }

        [Test]
        public void Add_Pad_Count_Unlocks_Lowest_First_Up_To_Max_And_Mirrors()
        {
            var flags = new FlagStore(_db);
            var c = new CommState(_db, flags);
            var seen = new List<int>();
            c.PadUnlocked += seen.Add;
            c.UnlockPad(6);
            CollectionAssert.AreEqual(new[] { 5, 7 }, c.AddPads(5), "lowest locked first, never past max");
            CollectionAssert.AreEqual(new[] { 6, 5, 7 }, seen);
            Assert.AreEqual(7, flags.GetInt(CommState.PadsMirrorFlagKey));
            Assert.IsEmpty(c.AddPads(1));
        }

        [Test]
        public void Add_Pad_Effects_Run_Through_The_Effect_Runner()
        {
            var flags = new FlagStore(_db);
            var c = new CommState(_db, flags);
            var report = new EffectRunner(flags, c).Run(new List<EffectRecord>
            {
                new EffectRecord { kind = EffectKind.AddPad, amount = 1 },
                new EffectRecord { kind = EffectKind.AddPad, padIndex = 7 },
                new EffectRecord { kind = EffectKind.AddPad, padIndex = 7 } // replay: no-op, still applied
            });
            Assert.AreEqual(3, report.Applied.Count);
            Assert.AreEqual(0, report.Deferred.Count);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 7 }, c.UnlockedPadList());
            Assert.AreEqual(6, flags.GetInt(CommState.PadsMirrorFlagKey));
        }

        [Test]
        public void Unlocks_On_Set_And_Token_Apply_Automatically()
        {
            var flags = new FlagStore(_db);
            var c = new CommState(_db, flags);
            CollectionAssert.AreEqual(new[] { 7 }, c.OnSetLocked("set-major"));
            Assert.IsEmpty(c.OnSetLocked("set-major"), "idempotent");
            var report = new EffectRunner(flags, c).Run(new List<EffectRecord> { new EffectRecord { kind = EffectKind.GrantRevealToken, targetId = "tok-1" } });
            Assert.IsTrue(c.IsPadUnlocked(6), "token grant unlocks its pad");
            Assert.AreEqual(1, report.Deferred.Count, "the token itself is still Step 6's");
        }

        [Test]
        public void Session_Keeps_Pads_Across_A_Continue()
        {
            var s = new AdventureSession(_db);
            s.Comm.AddPads(1);
            s.ContinueToWorldStart(null);
            Assert.AreEqual(5, s.Comm.PadCount);
            Assert.AreEqual(4, new AdventureSession(_db).Comm.PadCount, "a New Game starts at startingPadCount");
        }

        [Test]
        public void Restore_Pads_For_The_Save()
        {
            var c = new CommState(_db, new FlagStore(_db));
            c.RestorePads(new[] { 1, 2, 3, 4, 6, 99 });
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 6 }, c.UnlockedPadList());
        }
    }
}
