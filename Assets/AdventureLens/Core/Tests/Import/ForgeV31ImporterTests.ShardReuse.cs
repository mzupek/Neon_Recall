using System.Collections.Generic;
using System.IO;
using System.Linq;
using AdventureLens.Core.Comm;
using AdventureLens.Core.Content;
using AdventureLens.Core.Effects;
using AdventureLens.Core.Editor.Import;
using NUnit.Framework;
using UnityEngine;

namespace AdventureLens.Core.Tests.Import
{
    /// <summary>
    /// A shard may belong to several shard sets (approved 2026-11-30, for longer shard patterns later).
    /// Shards and their flags come from Forge's Phase C pack (Fixtures/, copied verbatim); the four reusing
    /// sets, their triggers, counters and pad wiring are built here as in-test data.
    /// </summary>
    public partial class ForgeV31ImporterTests
    {
        private static string PhaseCPath => Path.Combine(Application.dataPath, "AdventureLens", "Core", "Tests", "Import", "Fixtures", "forge-3.1-phase-c", "manifest.json");

        private static readonly int[][] ReuseSequences =
        {
            new[] { 1, 2 },
            new[] { 1, 2, 3 },
            new[] { 1, 2, 3, 4 },
            new[] { 1, 2, 3, 4, 1 }
        };

        private static JsonNode LoadPhaseC()
        {
            Assume.That(File.Exists(PhaseCPath), "Forge Phase C pack not found at " + PhaseCPath);
            return JsonParser.Parse(File.ReadAllText(PhaseCPath));
        }

        private static string IntFlag(string id) =>
            $"{{\"id\":\"{id}\",\"key\":\"{id}\",\"name\":\"{id}\",\"type\":\"int\",\"default\":0,\"scope\":\"game\"}}";

        private static string Inc(string flag) => $"{{\"incFlag\":{{\"flagId\":\"{flag}\",\"by\":1}}}}";

        /// <summary>
        /// Real export + Phase C's four shards and their flags, then four sets that reuse them:
        /// [alpha,beta] [alpha..gamma] [alpha..delta] [alpha..delta] with sequences [1,2] [1,2,3] [1,2,3,4] [1,2,3,4,1].
        /// Each set: onLockIn incs lockin_rN, one once onShardLockIn trigger incs trig_rN. Pad 5 unlocksOn set 2;
        /// sets 3 and 4 both addPad {padIndex: 6}.
        /// </summary>
        private static JsonNode RealWithReusedShards()
        {
            var root = LoadReal();
            var c = LoadPhaseC();
            var realKeys = new HashSet<string>(root.Get("flags").Items.Select(f => f.Get("key").StringValue));
            foreach (var f in c.Get("flags").Items)
            {
                if (!realKeys.Contains(f.Get("key").StringValue)) root.Get("flags").Add(f);
            }

            // Phase C (after Forge 3dc3272) emits shard flag refs by key ("shard_alpha"); the importer resolves
            // refs by id, so point them at the pack's own flag ids here. Open question for Forge, not this change.
            var flagIdByKey = c.Get("flags").Items.ToDictionary(f => f.Get("key").StringValue, f => f.Get("id").StringValue);
            foreach (var s in c.Get("shards").Items)
            {
                foreach (var field in new[] { "collectedFlagId", "lockedFlagId" })
                {
                    var v = s.Get(field)?.StringValue;
                    if (v != null && flagIdByKey.TryGetValue(v, out var id)) s.Set(field, JsonNode.NewString(id));
                }
            }

            root.Set("shards", c.Get("shards"));
            var shardIds = c.Get("shards").Items.OrderBy(s => (int)s.Get("padIndex").NumberValue).Select(s => s.Get("id").StringValue).ToList();
            var sets = J("[]");
            for (int n = 1; n <= ReuseSequences.Length; n++)
            {
                var seq = ReuseSequences[n - 1];
                var ids = shardIds.Take(Mathf.Min(seq.Distinct().Count(), shardIds.Count)).Select(id => $"\"{id}\"");
                var onLockIn = new List<string> { Inc("lockin_r" + n) };
                if (n >= 3) onLockIn.Add("{\"addPad\":{\"padIndex\":6}}");
                root.Get("flags").Add(J(IntFlag("lockin_r" + n)));
                root.Get("flags").Add(J(IntFlag("trig_r" + n)));
                sets.Add(J($"{{\"id\":\"set-r{n}\",\"key\":\"reuse_{n}\",\"name\":\"Reuse {n}\",\"shardIds\":[{string.Join(",", ids)}]," +
                           $"\"sequenceLength\":{seq.Length},\"sequence\":[{string.Join(",", seq)}],\"major\":false,\"onLockIn\":[{string.Join(",", onLockIn)}]}}"));
                root.Get("triggers").Add(J($"{{\"id\":\"trg-r{n}\",\"key\":\"on_reuse_{n}\",\"name\":\"Reuse {n} lock\",\"kind\":\"onShardLockIn\"," +
                                           $"\"sourceRef\":\"set-r{n}\",\"once\":true,\"effects\":[{Inc("trig_r" + n)}]}}"));
            }

            root.Set("shardSets", sets);
            var board = CommBoard(root, 6);
            board.Get("pads").Items.First(p => (int)p.Get("index").NumberValue == 5).Set("unlocksOn", J("{\"setId\":\"set-r2\"}"));
            root.Get("settings").Set("commBoard", board);

            var hover = root.Get("encounters").Items.First(e => e.Get("key").StringValue == "enc-hover-test");
            hover.Set("lockInEncounterId", JsonNode.NewString(Gate(root).Get("id").StringValue));
            hover.Set("lockInSetIds", J("[\"set-r1\",\"set-r2\",\"set-r3\",\"set-r4\"]"));
            return root;
        }

        [Test]
        public void Four_Sets_Reusing_Four_Shards_Import_With_A_Warning_Not_An_Error()
        {
            var r = Run(RealWithReusedShards());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            Assert.IsFalse(r.Errors.Any(e => e.Contains("shard")), string.Join("\n", r.Errors));
            Assert.IsTrue(r.Warnings.Any(w => w.Contains("reuse is supported")), string.Join("\n", r.Warnings));

            var db = r.Database;
            Assert.AreEqual(4, db.shardSets.Count);
            for (int n = 1; n <= 4; n++)
            {
                CollectionAssert.AreEqual(ReuseSequences[n - 1], db.FindShardSet("set-r" + n).sequence, "set " + n);
            }

            var alpha = db.FindShard("alpha");
            var delta = db.FindShard("delta");
            CollectionAssert.AreEqual(new[] { "reuse_1", "reuse_2", "reuse_3", "reuse_4" }, db.FindSetsOfShard(alpha.id).Select(s => s.key));
            CollectionAssert.AreEqual(new[] { "reuse_3", "reuse_4" }, db.FindSetsOfShard(delta.id).Select(s => s.key));
        }

        [Test]
        public void Hover_Chain_Through_Four_Reusing_Sets_Locks_Each_Shard_Once_And_Fires_Each_Set_Once()
        {
            var r = Run(RealWithReusedShards());
            Assert.IsTrue(r.Ok, string.Join("\n", r.Errors));
            var db = r.Database;
            var flags = new FlagStore(db);
            var comm = new CommState(db, flags);
            var padsUnlocked = new List<int>();
            comm.PadUnlocked += padsUnlocked.Add;

            var chain = new HoverLockInChain(comm, db.FindEncounter("enc-hover-test"));
            var expectedLocked = new[] { 2, 3, 4, 4 };
            var expectedNew = new[] { 2, 1, 1, 0 };
            for (int n = 1; n <= 4; n++)
            {
                Assert.AreEqual("set-r" + n, chain.CurrentSetId);
                chain.RunWon();
                var report = chain.LockInWon();
                Assert.IsFalse(report.AlreadyLocked, "set " + n);
                Assert.AreEqual(expectedNew[n - 1], report.ShardsLocked.Count, "set " + n + " newly locked shards");
                CollectionAssert.AreEqual(new[] { "trg-r" + n }, report.TriggersFired, "set " + n + " trigger");
                Assert.AreEqual(expectedLocked[n - 1], flags.GetInt(CommState.ShardsLockedFlagKey), "shards_locked after set " + n);
            }

            Assert.IsTrue(chain.IsComplete);
            Assert.AreEqual(4, flags.GetInt(CommState.ShardsLockedFlagKey));
            foreach (var k in new[] { "alpha", "beta", "gamma", "delta" })
            {
                var s = db.FindShard(k);
                Assert.IsTrue(flags.GetBool(s.collectedFlagId), k + " collected");
                Assert.IsTrue(flags.GetBool(s.lockedFlagId), k + " locked");
                Assert.IsFalse(comm.GrantShard(k), k + ": re-grant of a held shard is a no-op");
            }

            for (int n = 1; n <= 4; n++)
            {
                Assert.AreEqual(1, flags.GetInt("lockin_r" + n), "onLockIn of set " + n + " once");
                Assert.AreEqual(1, flags.GetInt("trig_r" + n), "onShardLockIn of set " + n + " once");
            }

            CollectionAssert.AreEqual(new[] { 5, 6 }, padsUnlocked, "pad 5 (unlocksOn set 2) and pad 6 (addPad in sets 3 and 4) unlock once each");
            Assert.AreEqual(6, flags.GetInt(CommState.PadsMirrorFlagKey));

            // Replay: every set is locked, so a new chain is complete and a re-lock runs nothing.
            Assert.IsTrue(new HoverLockInChain(comm, db.FindEncounter("enc-hover-test")).IsComplete);
            for (int n = 1; n <= 4; n++)
            {
                var again = comm.LockInSet("set-r" + n);
                Assert.IsTrue(again.AlreadyLocked);
                Assert.IsEmpty(again.ShardsLocked);
                Assert.IsEmpty(again.TriggersFired);
                Assert.IsEmpty(again.PadsUnlocked);
            }

            Assert.AreEqual(4, flags.GetInt(CommState.ShardsLockedFlagKey));
            for (int n = 1; n <= 4; n++) Assert.AreEqual(1, flags.GetInt("trig_r" + n));
            CollectionAssert.AreEqual(new[] { 5, 6 }, padsUnlocked);
        }
    }
}
