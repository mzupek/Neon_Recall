# Forge scratch 3.1 sample packs (importer fixtures)

Copied verbatim from IndieForgeAI `docs/samples/` (Forge-produced, not hand-written).

- `forge-3.1-phase-a/` — IndieForgeAI commit 714ee66, `docs/samples/export-manifest-v3.1-phase-a`
  (shards, shardSets, grantShard, onShardLockIn, flag mirrors). Generic sample game, not a title export.
- `forge-3.1-phase-c/` — IndieForgeAI commit b59fc35 (regenerated; shard flag refs are flags[].id), `docs/samples/export-manifest-v3.1-phase-c`
  (four shards, comm board, powers, noise, two-phase Gate). The shard-reuse tests take its shards and flags
  and build the reusing sets in-test.

Replace or add a folder when Forge ships the next phase's pack (B to E). Do not edit these files.
