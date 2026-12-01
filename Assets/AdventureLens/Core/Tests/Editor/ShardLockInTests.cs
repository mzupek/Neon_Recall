using System.Collections.Generic;
using System.Linq;
using AdventureLens.Core.Comm;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;
using AdventureLens.Core.Flow;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.EditMode
{
    /// <summary>SW8: grantShard, set lock-in order (onLockIn, then onShardLockIn), hover chain, idempotent replay.</summary>
    public class ShardLockInTests
    {
        private ContentDatabase _db;
        private readonly List<string> _order = new List<string>();

        private static FlagRecord Bool(string id) => new FlagRecord { id = id, key = id, type = FlagType.Bool, defaultValue = new FlagValue { type = FlagType.Bool } };
        private static FlagRecord Int(string id) => new FlagRecord { id = id, key = id, type = FlagType.Int, defaultValue = new FlagValue { type = FlagType.Int } };
        private static EffectRecord Inc(string flag) => new EffectRecord { kind = EffectKind.IncFlag, targetId = flag, amount = 1 };

        [SetUp]
        public void SetUp()
        {
            _db = ScriptableObject.CreateInstance<ContentDatabase>();
            _db.commBoard.present = true;
            _db.commBoard.startingPadCount = 4;
            _db.commBoard.maxPadCount = 5;
            for (int i = 1; i <= 5; i++) _db.commBoard.pads.Add(new CommPadRecord { index = i, unlockedByDefault = i <= 4 });
            _db.commBoard.pads[4].unlocksOnSetId = "set-2";
            _db.flags.Add(Int(CommState.ShardsLockedFlagKey));
            _db.flags.Add(Int("lockin_seen"));
            _db.flags.Add(Int("trigger_seen"));
            _db.flags.Add(Int("trigger_once_seen"));
            foreach (var k in new[] { "a", "b", "c" })
            {
                _db.flags.Add(Bool("shard_" + k));
                _db.flags.Add(Bool("locked_shard_" + k));
                _db.shards.Add(new ShardRecord { id = "sh-" + k, key = k, padIndex = 1 + "abc".IndexOf(k[0]), collectedFlagId = "shard_" + k, lockedFlagId = "locked_shard_" + k });
            }

            var s1 = new ShardSetRecord { id = "set-1", key = "run-1", shardIds = { "sh-a", "sh-b" }, sequenceLength = 2, sequence = { 1, 2 } };
            s1.onLockIn.Add(Inc("lockin_seen"));
            _db.shardSets.Add(s1);
            _db.shardSets.Add(new ShardSetRecord { id = "set-2", key = "run-2", shardIds = { "sh-c" }, sequenceLength = 2, sequence = { 3, 3 } });
            var t = new TriggerRecord { id = "trg-1", kind = TriggerKind.OnShardLockIn, sourceRef = "set-1" };
            t.effects.Add(Inc("trigger_seen"));
            _db.triggers.Add(t);
            var once = new TriggerRecord { id = "trg-once", kind = TriggerKind.OnShardLockIn, sourceRef = "run-2", once = true };
            once.effects.Add(Inc("trigger_once_seen"));
            _db.triggers.Add(once);
            _db.encounters.Add(new EncounterRecord { id = "e-hover", key = "enc-hover-test", lockInEncounterId = "e-lock", lockInSetIds = { "set-1", "set-2" } });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_db);

        [Test]
        public void Grant_Shard_Effect_Marks_Collected_And_Is_Idempotent()
        {
            var flags = new FlagStore(_db);
            var c = new CommState(_db, flags);
            var r = new EffectRunner(flags, c).Run(new List<EffectRecord>
            {
                new EffectRecord { kind = EffectKind.GrantShard, targetId = "sh-a" },
                new EffectRecord { kind = EffectKind.GrantShard, targetId = "sh-a" }
            });
            Assert.AreEqual(2, r.Applied.Count);
            Assert.IsTrue(c.IsShardCollected("a"));
            Assert.IsTrue(flags.GetBool("shard_a"));
            Assert.IsFalse(c.IsShardLocked("a"));
        }

        [Test]
        public void Lock_In_Order_Locks_Then_OnLockIn_Then_Triggers()
        {
            var flags = new FlagStore(_db);
            var c = new CommState(_db, flags);
            flags.Changed += id => _order.Add(id);
            var report = c.LockInSet("set-1");
            CollectionAssert.AreEqual(new[] { "sh-a", "sh-b" }, report.ShardsLocked);
            Assert.AreEqual(2, flags.GetInt(CommState.ShardsLockedFlagKey));
            Assert.IsTrue(flags.GetBool("locked_shard_b"));
            int lastLock = _order.LastIndexOf(CommState.ShardsLockedFlagKey);
            int onLockIn = _order.IndexOf("lockin_seen");
            int trigger = _order.IndexOf("trigger_seen");
            Assert.That(lastLock < onLockIn && onLockIn < trigger, string.Join(",", _order));
            CollectionAssert.AreEqual(new[] { "trg-1" }, report.TriggersFired);
        }

        [Test]
        public void Relocking_A_Set_Does_Nothing()
        {
            var flags = new FlagStore(_db);
            var c = new CommState(_db, flags);
            c.LockInSet("set-1");
            var again = c.LockInSet("run-1");
            Assert.IsTrue(again.AlreadyLocked);
            Assert.AreEqual(1, flags.GetInt("lockin_seen"));
            Assert.AreEqual(1, flags.GetInt("trigger_seen"));
            Assert.AreEqual(2, flags.GetInt(CommState.ShardsLockedFlagKey));
        }

        [Test]
        public void Once_Trigger_Persists_Through_Save_Restore()
        {
            var c = new CommState(_db, new FlagStore(_db));
            c.LockInSet("set-2");
            Assert.IsTrue(c.IsPadUnlocked(5), "M4: pad keyed to the set unlocks");
            var fired = c.FiredOnceTriggers.ToList();
            CollectionAssert.AreEqual(new[] { "trg-once" }, fired);

            // Reload with the set somehow unlocked again (e.g. a save that kept the trigger fact only).
            var flags = new FlagStore(_db);
            var reloaded = new CommState(_db, flags);
            reloaded.RestoreShards(null, null, null, fired);
            var r = reloaded.LockInSet("set-2");
            CollectionAssert.AreEqual(new[] { "trg-once" }, r.TriggersSkippedOnce);
            Assert.AreEqual(0, flags.GetInt("trigger_once_seen"));
        }

        [Test]
        public void Conditional_Trigger_Is_Reported_Not_Fired()
        {
            _db.triggers[0].conditionJson = "{\"flag\":\"x\"}";
            var flags = new FlagStore(_db);
            var r = new CommState(_db, flags).LockInSet("set-1");
            CollectionAssert.AreEqual(new[] { "trg-1" }, r.TriggersAwaitingConditions);
            Assert.AreEqual(0, flags.GetInt("trigger_seen"));
        }

        [Test]
        public void Hover_Chain_Runs_Each_Set_Then_Completes()
        {
            var c = new CommState(_db, new FlagStore(_db));
            var chain = new HoverLockInChain(c, _db.FindEncounter("enc-hover-test"));
            Assert.AreEqual("set-1", chain.CurrentSetId);
            CollectionAssert.AreEqual(new[] { 1, 2 }, chain.CurrentSet.sequence);
            chain.RunWon();
            Assert.IsTrue(c.IsShardCollected("sh-a"), "a won run implicitly grants its set");
            Assert.IsFalse(c.IsSetLocked("set-1"));
            chain.LockInWon();
            Assert.IsFalse(chain.IsComplete, "hover onWin waits for the last set");
            chain.RunWon();
            chain.LockInWon();
            Assert.IsTrue(chain.IsComplete);
        }

        [Test]
        public void Replayed_Hover_Plays_Only_Unlocked_Sets()
        {
            var c = new CommState(_db, new FlagStore(_db));
            c.LockInSet("set-1");
            var chain = new HoverLockInChain(c, _db.FindEncounter("enc-hover-test"));
            CollectionAssert.AreEqual(new[] { "set-2" }, chain.RemainingSets);
            c.LockInSet("set-2");
            Assert.IsTrue(new HoverLockInChain(c, _db.FindEncounter("enc-hover-test")).IsComplete, "all locked: complete at once");
        }

        [Test]
        public void Session_Lock_In_Steps_Lock_Noise_And_Survives_Continue()
        {
            _db.noiseProfiles.Add(new NoiseProfileRecord { id = "np", progressesOn = "lock", stages = { new NoiseStageRecord { index = 1 }, new NoiseStageRecord { index = 2 } } });
            var s = new AdventureSession(_db);
            s.Noise.BeginEncounter(_db.noiseProfiles[0]);
            s.Comm.LockInSet("set-1");
            Assert.AreEqual(2, s.Noise.CurrentStage.index);
            s.ContinueToWorldStart(null);
            Assert.IsTrue(s.Comm.IsSetLocked("set-1"), "earned locks survive a continue");
        }
    }
}
