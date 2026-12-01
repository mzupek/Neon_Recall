# Forge scratch 3.1 sample packs (importer fixtures)

Copied verbatim from IndieForgeAI `docs/samples/` (Forge-produced, not hand-written).

- `forge-3.1-phase-a/` — IndieForgeAI commit 714ee66, `docs/samples/export-manifest-v3.1-phase-a`
  (shards, shardSets, grantShard, onShardLockIn, flag mirrors). Generic sample game, not a title export.
- `forge-3.1-phase-c/` — IndieForgeAI commit b59fc35 (regenerated; shard flag refs are flags[].id), `docs/samples/export-manifest-v3.1-phase-c`
  (four shards, comm board, powers, noise, two-phase Gate). The shard-reuse tests take its shards and flags
  and build the reusing sets in-test.
- `forge-3.1-contenthash/` — IndieForgeAI commit 1e94514, `docs/samples/export-manifest-v3.1` (schemaMinor 1;
  contentHash covers the packaged audio files and all ten JSON blocks; expected hash in its README). The empty
  `clips/` and `poses/` folders are not kept (git does not track empty folders; nothing in them is hashed).
- `neon-recall-3.0/manifest.json` — the last schemaMinor 0 Neon Recall export (Forge d7cb692, exported
  2026-11-30T08:52:25Z), exactly as committed in `Assets/IndieForge/game-neon-recall/` before the 3.1 bake. The
  ForgeV31ImporterTests graft 3.1 data onto it; its packaged files are not copied (those tests skip file checks).

Replace or add a folder when Forge ships the next phase's pack (B to E). Do not edit these files.
