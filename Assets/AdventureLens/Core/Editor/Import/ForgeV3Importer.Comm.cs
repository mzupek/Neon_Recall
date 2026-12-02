using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Puzzles;

namespace AdventureLens.Core.Editor.Import
{
    /// <summary>
    /// Export 3.1 (schemaMinor 1): shards, shard sets, settings.commBoard, noise profiles, theme slots,
    /// encounter phases, continue rules and the attack registry. Field names follow the Forge contract
    /// (Indie Forge Shards and Wrist Comm Scope, round 4). Everything is optional, so a 3.0 export stays valid.
    /// </summary>
    public static partial class ForgeV3Importer
    {
        /// <summary>Pattern modes the comm_board runtime implements. An unknown mode fails import.</summary>
        public static readonly string[] RuntimePatternModes = { "normal", "reverse" };

        public static readonly string[] SequenceSources = { "authored", "randomized" };

        public static readonly string[] NoiseProgressions = { "round", "miss", "lock", "encounter" };

        public static readonly string[] PowerBehaviors = { "echo_replay" };

        public static readonly string[] PadSources = { "unlockedShards" };

        public static readonly string[] AttackParamTypes = { "int", "float", "bool", "enum", "string" };

        public const string CommBoardModuleId = "comm_board";

        private sealed partial class Run
        {
            private readonly List<KeyValuePair<string, string>> _grantShardRefs = new List<KeyValuePair<string, string>>();
            private readonly List<KeyValuePair<string, string>> _onEncounterLoseSources = new List<KeyValuePair<string, string>>();
            private readonly List<KeyValuePair<int, string>> _addPadIndexRefs = new List<KeyValuePair<int, string>>();
            private readonly List<KeyValuePair<string, string>> _noiseAudioRefs = new List<KeyValuePair<string, string>>();
            private readonly HashSet<string> _hoverGrantedShards = new HashSet<string>(StringComparer.Ordinal);
            private readonly Dictionary<string, JsonNode> _worldMaps = new Dictionary<string, JsonNode>(StringComparer.Ordinal);

            private int Minor => Db?.header != null ? Db.header.schemaMinor : 0;

            private JsonNode CommBoardNode()
            {
                var settings = _root.Get("settings");
                var cb = settings != null && settings.IsObject ? settings.Get("commBoard") : null;
                return cb ?? _root.Get("commBoard");
            }

            private JsonNode NoiseProfilesNode()
            {
                var top = _root.Get("noiseProfiles");
                if (top != null) return top;
                var settings = _root.Get("settings");
                return settings != null && settings.IsObject ? settings.Get("noiseProfiles") : null;
            }

            private void CollectIds31()
            {
                var powers = new HashSet<string>(StringComparer.Ordinal);
                _ids["powers"] = powers;
                var cb = CommBoardNode();
                if (cb != null && cb.IsObject)
                {
                    foreach (var p in Items(cb.Get("powers")))
                    {
                        var id = p.IsObject ? OptString(p, "id") : null;
                        if (id != null && !powers.Add(id)) Error(p.Path + ".id", $"duplicate power id \"{id}\"");
                    }
                }

                var noise = new HashSet<string>(StringComparer.Ordinal);
                _ids["noiseProfiles"] = noise;
                var np = NoiseProfilesNode();
                if (np != null && !np.IsArray)
                {
                    Error(np.Path, "must be an array");
                }

                foreach (var n in Items(np))
                {
                    var id = n.IsObject ? OptString(n, "id") : null;
                    if (id == null)
                    {
                        Error(n.Path + ".id", "missing");
                    }
                    else if (!noise.Add(id))
                    {
                        Error(n.Path + ".id", $"duplicate id \"{id}\" in noiseProfiles");
                    }
                }
            }

            // ---------------- settings ----------------

            private void ReadSettings31()
            {
                var settings = _root.Get("settings");
                if (settings == null || !settings.IsObject) return;

                foreach (var m in Items(settings.Get("modules")))
                {
                    if (!m.IsObject) continue;
                    var rec = new ModuleRegistryRecord { id = OptString(m, "id") };
                    var kinds = m.Get("attackKinds");
                    if (kinds != null)
                    {
                        rec.hasAttackKinds = true;
                        foreach (var k in Items(kinds)) ReadAttackKind(k, rec);
                    }

                    Db.modules.Add(rec);
                }

                var pl = settings.Get("playerLife");
                if (pl != null && pl.IsObject)
                {
                    if (pl.Get("refillOnLockIn") != null)
                    {
                        Error(pl.Path + ".refillOnLockIn", "is reserved and must be omitted: a lock-in refills nothing (hearts and Echo refill at encounter start and on a continue)");
                    }

                    var cp = pl.Get("continuePolicy");
                    if (cp != null)
                    {
                        if (!cp.IsObject)
                        {
                            Error(cp.Path, "must be an object of play mode to \"unlimited\" or \"gameOver\"");
                        }
                        else
                        {
                            foreach (var mode in cp.Keys)
                            {
                                var v = cp.Get(mode);
                                var value = v.IsString ? v.StringValue : null;
                                if (value != "unlimited" && value != "gameOver")
                                {
                                    Error(v.Path, $"must be \"unlimited\" or \"gameOver\" (no paid or limited continues)");
                                    continue;
                                }

                                // Neon Recall is Adventure-only: other play modes (e.g. Forge's "classic") are validated, not baked.
                                if (mode == "adventure") Db.continuePolicyAdventure = value;
                            }
                        }
                    }
                }

                ReadCommBoard();
            }

            private void ReadAttackKind(JsonNode k, ModuleRegistryRecord module)
            {
                if (!k.IsObject)
                {
                    Error(k.Path, "an attack kind must be an object {key, label, params?}");
                    return;
                }

                var kind = new AttackKindRecord { key = ReqString(k, "key"), label = OptString(k, "label") };
                foreach (var p in Items(k.Get("params")))
                {
                    if (!p.IsObject)
                    {
                        Error(p.Path, "must be an object {key, type, min?, max?, options?, required?}");
                        continue;
                    }

                    var spec = new AttackKindParamRecord { key = ReqString(p, "key") };
                    var type = ReqString(p, "type");
                    if (type == "number") type = "float"; // alias, so existing extendPattern.by rows keep working
                    if (type != null && Array.IndexOf(AttackParamTypes, type) < 0)
                    {
                        Error(p.Path + ".type", $"\"{type}\" is not one of int, float, bool, enum, string (number is read as float)");
                    }

                    spec.type = type;
                    var min = p.Get("min");
                    if (min != null && min.IsNumber) { spec.hasMin = true; spec.min = min.NumberValue; }
                    var max = p.Get("max");
                    if (max != null && max.IsNumber) { spec.hasMax = true; spec.max = max.NumberValue; }
                    var req = p.Get("required");
                    spec.required = req != null && req.IsBool && req.BoolValue;
                    foreach (var o in Items(p.Get("options")))
                    {
                        if (o.IsString) spec.options.Add(o.StringValue);
                    }

                    if (type == "enum" && spec.options.Count == 0)
                    {
                        Error(p.Path + ".options", "an enum param needs its options");
                    }

                    kind.parameters.Add(spec);
                }

                if (kind.key != null) module.attackKinds.Add(kind);
            }

            private void ReadCommBoard()
            {
                var cb = CommBoardNode();
                if (cb == null) return;
                if (!cb.IsObject)
                {
                    Error(cb.Path, "must be an object");
                    return;
                }

                var rec = Db.commBoard;
                rec.present = true;
                rec.startingPadCount = 4;
                if (cb.Get("startingPadCount") != null && ReqInt(cb, "startingPadCount", out var start))
                {
                    if (start < 1) Error(cb.Path + ".startingPadCount", "must be 1 or more");
                    else rec.startingPadCount = start;
                }

                if (ReqInt(cb, "maxPadCount", out var max))
                {
                    if (max < rec.startingPadCount) Error(cb.Path + ".maxPadCount", $"must be at least startingPadCount ({rec.startingPadCount})");
                    else rec.maxPadCount = max;
                }

                if (cb.Get("chargesPerLock") != null)
                {
                    Error(cb.Path + ".chargesPerLock", "is not part of the contract; powers use chargesPerEncounter");
                }

                var feedback = cb.Get("missFeedbackAudio");
                if (feedback != null)
                {
                    if (!feedback.IsObject) Error(feedback.Path, "must be an object {static: audioId}");
                    else rec.staticMissAudioId = OptRef(feedback, "static", "audioAssets");
                }

                var modes = cb.Get("patternModes");
                if (modes != null)
                {
                    rec.patternModes = new List<string>();
                    if (!modes.IsArray)
                    {
                        Error(modes.Path, "must be an array of mode names");
                    }

                    foreach (var m in Items(modes))
                    {
                        if (!m.IsString)
                        {
                            Error(m.Path, "must be a mode name");
                            continue;
                        }

                        if (Array.IndexOf(RuntimePatternModes, m.StringValue) < 0)
                        {
                            Error(m.Path, $"pattern mode \"{m.StringValue}\" is not implemented by the comm_board runtime ({string.Join(", ", RuntimePatternModes)})");
                            continue;
                        }

                        rec.patternModes.Add(m.StringValue);
                    }
                }

                var pads = cb.Get("pads");
                if (pads == null)
                {
                    Error(cb.Path + ".pads", "missing; required when commBoard is present");
                }

                var seen = new HashSet<int>();
                foreach (var p in Items(pads))
                {
                    if (!p.IsObject)
                    {
                        Error(p.Path, "must be an object");
                        continue;
                    }

                    var pad = new CommPadRecord
                    {
                        shardId = OptRef(p, "shardId", "shards"),
                        color = OptString(p, "color"),
                        toneAudioId = OptRef(p, "toneAudioId", "audioAssets")
                    };
                    if (ReqInt(p, "index", out pad.index))
                    {
                        if (pad.index < 1 || pad.index > rec.maxPadCount) Error(p.Path + ".index", $"must be from 1 to maxPadCount ({rec.maxPadCount})");
                        else if (!seen.Add(pad.index)) Error(p.Path + ".index", $"duplicate pad index {pad.index}");
                    }

                    ReqBool(p, "unlockedByDefault", out pad.unlockedByDefault);
                    var on = p.Get("unlocksOn");
                    if (on != null)
                    {
                        if (!on.IsObject)
                        {
                            Error(on.Path, "must be {setId} or {tokenId}");
                        }
                        else
                        {
                            pad.unlocksOnSetId = OptRef(on, "setId", "shardSets");
                            pad.unlocksOnTokenId = OptRef(on, "tokenId", "revealTokens");
                            if ((pad.unlocksOnSetId == null) == (pad.unlocksOnTokenId == null))
                            {
                                Error(on.Path, "needs exactly one of setId or tokenId");
                            }
                        }
                    }

                    rec.pads.Add(pad);
                }

                for (var i = 1; i <= rec.maxPadCount && pads != null; i++)
                {
                    if (!seen.Contains(i)) Error(cb.Path + ".pads", $"pad {i} is missing; pads[] covers 1 to maxPadCount ({rec.maxPadCount})");
                }

                foreach (var pw in Items(cb.Get("powers")))
                {
                    if (!pw.IsObject)
                    {
                        Error(pw.Path, "must be an object");
                        continue;
                    }

                    var power = new PowerRecord
                    {
                        id = ReqString(pw, "id"),
                        key = OptString(pw, "key"),
                        name = ReqString(pw, "name"),
                        behavior = OptString(pw, "behavior") ?? "echo_replay",
                        iconAssetId = OptRef(pw, "iconAssetId", "visualAssets"),
                        flagId = OptRef(pw, "flagId", "flags")
                    };
                    if (Array.IndexOf(PowerBehaviors, power.behavior) < 0)
                    {
                        Warn(pw.Path + ".behavior", $"\"{power.behavior}\" has no Unity behavior yet; the power shows but does nothing");
                    }

                    if (pw.Get("chargesPerLock") != null)
                    {
                        Error(pw.Path + ".chargesPerLock", "is not part of the contract; use chargesPerEncounter (Echo refills at encounter start, not per lock-in)");
                    }

                    if (pw.Get("chargesPerEncounter") != null && ReqInt(pw, "chargesPerEncounter", out var charges))
                    {
                        if (charges < 1) Error(pw.Path + ".chargesPerEncounter", "must be 1 or more");
                        else power.chargesPerEncounter = charges;
                    }

                    var on = pw.Get("unlocksOn");
                    if (on != null && on.IsObject)
                    {
                        power.unlocksOnFlagId = OptRef(on, "flagId", "flags");
                    }

                    rec.powers.Add(power);
                }
            }

            // ---------------- shards and sets ----------------

            private void ReadShards()
            {
                var maxPad = Db.commBoard.present ? Db.commBoard.maxPadCount : int.MaxValue;
                var padsUsed = new Dictionary<int, string>();
                foreach (var s in Objects("shards"))
                {
                    var rec = new ShardRecord
                    {
                        id = OptString(s, "id"),
                        key = OptString(s, "key"),
                        name = ReqString(s, "name"),
                        color = ReqString(s, "color"),
                        symbolAssetId = OptRef(s, "symbolAssetId", "visualAssets"),
                        toneAudioId = OptRef(s, "toneAudioId", "audioAssets"),
                        collectedFlagId = ReqRef(s, "collectedFlagId", "flags"),
                        lockedFlagId = ReqRef(s, "lockedFlagId", "flags")
                    };
                    if (s.Get("setId") != null)
                    {
                        Warn(s.Path + ".setId", "ignored; set membership comes only from shardSets[].shardIds");
                    }

                    if (ReqInt(s, "padIndex", out rec.padIndex))
                    {
                        if (rec.padIndex < 1 || rec.padIndex > maxPad)
                        {
                            Error(s.Path + ".padIndex", maxPad == int.MaxValue ? "must be 1 or more" : $"must be from 1 to maxPadCount ({maxPad})");
                        }
                        else if (padsUsed.TryGetValue(rec.padIndex, out var other))
                        {
                            Error(s.Path + ".padIndex", $"pad {rec.padIndex} is already used by shard {other}");
                        }
                        else
                        {
                            padsUsed[rec.padIndex] = rec.key ?? rec.id;
                        }
                    }

                    Db.shards.Add(rec);
                }

                // A shard may belong to several sets (reuse for longer patterns); keep every set per shard.
                var setsOfShard = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var st in Objects("shardSets"))
                {
                    var rec = new ShardSetRecord
                    {
                        id = OptString(st, "id"),
                        key = OptString(st, "key"),
                        name = OptString(st, "name"),
                        shardIds = RefList(st, "shardIds", "shards"),
                        lockInSceneId = OptRef(st, "lockInSceneId", "scenes")
                    };
                    if (st.Get("shardIds") == null || rec.shardIds.Count == 0)
                    {
                        Error(st.Path + ".shardIds", "a shard set needs at least one shard");
                    }

                    foreach (var sid in rec.shardIds)
                    {
                        if (!setsOfShard.TryGetValue(sid, out var sets))
                        {
                            sets = new List<string>();
                            setsOfShard[sid] = sets;
                        }

                        var label = rec.key ?? rec.id;
                        if (sets.Count > 0 && !sets.Contains(label))
                        {
                            Warn(st.Path + ".shardIds", $"shard {sid} is also in set(s) {string.Join(", ", sets)}; reuse is supported (locking it again is a no-op)");
                        }

                        if (!sets.Contains(label)) sets.Add(label);
                    }

                    if (ReqInt(st, "sequenceLength", out rec.sequenceLength) && rec.sequenceLength < 1)
                    {
                        Error(st.Path + ".sequenceLength", "must be 1 or more");
                    }

                    var seq = st.Get("sequence");
                    if (seq != null)
                    {
                        rec.sequence = ReadPadSequence(seq, maxPad);
                        if (rec.sequenceLength > 0 && rec.sequence.Count != rec.sequenceLength)
                        {
                            Error(seq.Path, $"has {rec.sequence.Count} steps; it must match sequenceLength ({rec.sequenceLength})");
                        }
                    }
                    else
                    {
                        // Contract default: padIndex values in shardIds order, cycled.
                        var pads = new List<int>();
                        foreach (var sid in rec.shardIds)
                        {
                            var shard = Db.FindShard(sid);
                            if (shard != null && shard.padIndex > 0) pads.Add(shard.padIndex);
                        }

                        for (var i = 0; i < rec.sequenceLength && pads.Count > 0; i++) rec.sequence.Add(pads[i % pads.Count]);
                    }

                    ReqBool(st, "major", out rec.major);
                    rec.onLockIn = OptEffects(st, "onLockIn", false);
                    Db.shardSets.Add(rec);
                }
            }

            private List<int> ReadPadSequence(JsonNode seq, int maxPad)
            {
                var list = new List<int>();
                if (!seq.IsArray)
                {
                    Error(seq.Path, "must be an array of 1-based pad indexes");
                    return list;
                }

                foreach (var v in seq.Items)
                {
                    if (!v.TryGetInt(out var pad) || pad < 1 || pad > maxPad)
                    {
                        Error(v.Path, maxPad == int.MaxValue ? "must be a pad index of 1 or more" : $"must be a pad index from 1 to {maxPad}");
                        continue;
                    }

                    list.Add(pad);
                }

                return list;
            }

            private void ParseAddPad(JsonNode body, EffectRecord rec)
            {
                var hasCount = body.Get("count") != null;
                var hasIndex = body.Get("padIndex") != null;
                if (hasCount == hasIndex)
                {
                    Error(body.Path, "addPad needs exactly one of count or padIndex");
                    return;
                }

                var max = Db.commBoard.present ? Db.commBoard.maxPadCount : int.MaxValue;
                if (hasCount)
                {
                    if (ReqInt(body, "count", out rec.amount) && (rec.amount < 1 || rec.amount > max))
                    {
                        Error(body.Path + ".count", max == int.MaxValue ? "must be 1 or more" : $"must be from 1 to maxPadCount ({max})");
                    }
                }
                else if (ReqInt(body, "padIndex", out rec.padIndex))
                {
                    if (rec.padIndex < 1 || rec.padIndex > max)
                    {
                        Error(body.Path + ".padIndex", max == int.MaxValue ? "must be 1 or more" : $"must be from 1 to maxPadCount ({max})");
                    }
                    else
                    {
                        _addPadIndexRefs.Add(new KeyValuePair<int, string>(rec.padIndex, body.Path));
                    }
                }
            }

            // ---------------- noise and theme slots ----------------

            private void ReadNoiseProfiles()
            {
                foreach (var n in Items(NoiseProfilesNode()))
                {
                    if (!n.IsObject)
                    {
                        Error(n.Path, "must be an object");
                        continue;
                    }

                    var rec = new NoiseProfileRecord { id = OptString(n, "id"), key = OptString(n, "key"), name = OptString(n, "name") };
                    rec.progressesOn = ReqString(n, "progressesOn");
                    if (rec.progressesOn != null && Array.IndexOf(NoiseProgressions, rec.progressesOn) < 0)
                    {
                        // Extensible like pattern modes: a game may add its own mode in data. The runtime holds the stage.
                        Warn(n.Path + ".progressesOn", $"\"{rec.progressesOn}\" is not one of {string.Join(", ", NoiseProgressions)}; the runtime holds the stage for it");
                    }

                    var kind = OptString(n, "kind");
                    if (kind != null && kind != "noise")
                    {
                        Error(n.Path + ".kind", "must be \"noise\"");
                    }

                    var loopAll = n.Get("loop");
                    foreach (var st in Items(n.Get("stages")))
                    {
                        if (!st.IsObject)
                        {
                            Error(st.Path, "must be an object {index, audioId, intensity?, loop?}");
                            continue;
                        }

                        var stage = new NoiseStageRecord { audioId = ReqRef(st, "audioId", "audioAssets") };
                        OptInt(st, "index", out stage.index);
                        var intensity = st.Get("intensity");
                        if (intensity != null && intensity.IsNumber) stage.intensity = (float)intensity.NumberValue;
                        stage.visualPresetId = OptString(st, "visualPresetId");
                        stage.label = OptString(st, "label");
                        if (stage.audioId != null) _noiseAudioRefs.Add(new KeyValuePair<string, string>(stage.audioId, st.Path + ".audioId"));
                        var loop = st.Get("loop") ?? loopAll;
                        stage.loop = loop != null && loop.IsBool && loop.BoolValue;
                        rec.stages.Add(stage);
                    }

                    if (rec.stages.Count == 0)
                    {
                        Error(n.Path + ".stages", "a noise profile needs at least one stage");
                    }

                    rec.stages.Sort((a, b) => a.index.CompareTo(b.index));
                    for (int i = 0; i < rec.stages.Count; i++)
                    {
                        if (rec.stages[i].index != i + 1)
                        {
                            Error(n.Path + ".stages", "stage index must be unique and contiguous from 1");
                            break;
                        }
                    }

                    Db.noiseProfiles.Add(rec);
                }
            }

            private void ReadThemeSlots()
            {
                foreach (var t in Objects("themeSlots"))
                {
                    Db.themeSlots.Add(new ThemeSlotRecord
                    {
                        id = OptString(t, "id"),
                        key = OptString(t, "key"),
                        name = ReqString(t, "name"),
                        description = OptString(t, "description"),
                        reference = OptString(t, "reference")
                    });
                }
            }

            // ---------------- worlds ----------------

            private void ReadWorld31(JsonNode w, WorldRecord rec)
            {
                rec.entrySceneId = OptRef(w, "entrySceneId", "scenes");
                rec.noiseProfileId = OptRef(w, "noiseProfileId", "noiseProfiles");
                var map = w.Get("map");
                if (map == null || !map.IsObject) return;
                if (rec.id != null) _worldMaps[rec.id] = map;
                rec.mapStartNodeId = OptString(map, "startNodeId");
                rec.mapBackgroundAssetId = OptString(map, "backgroundAssetId");
                foreach (var n in Items(map.Get("nodes")))
                {
                    if (!n.IsObject) continue;
                    var node = new MapNodeRecord
                    {
                        id = OptString(n, "id"),
                        stageId = OptString(n, "stageId"),
                        sceneId = OptRef(n, "sceneId", "scenes"),
                        label = OptString(n, "label")
                    };
                    var hidden = n.Get("hidden");
                    node.hidden = hidden != null && hidden.IsBool && hidden.BoolValue;
                    if (TryReadPoint(n.Get("pos"), out var px, out var py))
                    {
                        node.hasPos = true;
                        node.posX = px;
                        node.posY = py;
                    }

                    rec.mapNodes.Add(node);
                }

                foreach (var p in Items(map.Get("paths")))
                {
                    if (!p.IsObject) continue;
                    var path = new MapPathRecord { id = OptString(p, "id"), from = OptString(p, "from"), to = OptString(p, "to") };
                    foreach (var wp in Items(p.Get("waypoints")))
                    {
                        if (TryReadPoint(wp, out var wx, out var wy))
                        {
                            path.waypoints.Add(wx);
                            path.waypoints.Add(wy);
                        }
                    }

                    rec.mapPaths.Add(path);
                }
            }

            /// <summary>A Forge point: [x, y] (or {"x":..,"y":..}), numbers in 0..1 image space.</summary>
            private static bool TryReadPoint(JsonNode v, out float x, out float y)
            {
                x = 0f;
                y = 0f;
                if (v == null) return false;
                if (v.IsArray && v.Count >= 2 && v[0] != null && v[0].IsNumber && v[1] != null && v[1].IsNumber)
                {
                    x = (float)v[0].NumberValue;
                    y = (float)v[1].NumberValue;
                    return true;
                }

                if (v.IsObject && v.Get("x") is JsonNode jx && jx.IsNumber && v.Get("y") is JsonNode jy && jy.IsNumber)
                {
                    x = (float)jx.NumberValue;
                    y = (float)jy.NumberValue;
                    return true;
                }

                return false;
            }

            // ---------------- encounters ----------------

            private void ReadEncounter31(JsonNode e, EncounterRecord rec)
            {
                rec.playModeKey = OptString(e, "playModeKey");
                var reset = e.Get("continueReset");
                if (reset != null)
                {
                    var value = reset.IsString ? reset.StringValue : null;
                    if (value == "resumeCurrentLock")
                    {
                        Error(reset.Path, "\"resumeCurrentLock\" was dropped; continues reset to \"worldStart\"");
                    }
                    else if (value != EncounterRecord.ContinueResetWorldStart)
                    {
                        Error(reset.Path, "must be \"worldStart\"");
                    }
                }

                rec.continueReset = EncounterRecord.ContinueResetWorldStart; // stamped when omitted
                foreach (var banned in new[] { "chargesPerLock", "refillOnLockIn" })
                {
                    if (e.Get(banned) != null) Error(e.Path + "." + banned, "is not part of the contract and must be omitted");
                }

                var spend = e.Get("missSpendsLife");
                if (spend != null)
                {
                    if (spend.IsBool) rec.missSpendsLife = spend.BoolValue;
                    else Error(spend.Path, "must be true or false");
                }

                var miss = e.Get("missDamage");
                if (miss != null) rec.hasMissDamage = CheckMissDamage(miss, out rec.missDamage);

                rec.missFeedback = OptString(e, "missFeedback");
                if (rec.missFeedback == null && rec.moduleId == CommBoardModuleId)
                {
                    Warn(e.Path + ".missFeedback", "missing on a comm_board encounter; stamped \"static\"");
                    rec.missFeedback = "static";
                }

                if (rec.missFeedback != null && rec.missFeedback != "static")
                {
                    Error(e.Path + ".missFeedback", $"\"{rec.missFeedback}\" is not supported; a miss plays \"static\", never a buzzer");
                }

                if (rec.missFeedback == "static" && string.IsNullOrEmpty(Db.commBoard.staticMissAudioId))
                {
                    Error(e.Path + ".missFeedback", "is \"static\" but settings.commBoard.missFeedbackAudio.static is missing");
                }

                var retry = e.Get("retryAttempts");
                if (retry != null && !retry.IsNull)
                {
                    if (retry.TryGetInt(out var attempts) && attempts >= 1) rec.retryAttempts = attempts;
                    else Error(retry.Path, "must be a whole number of 1 or more, or null for unlimited");
                }

                rec.noiseProfileId = OptRef(e, "noiseProfileId", "noiseProfiles");

                var pattern = e.Get("pattern");
                if (pattern != null) rec.pattern = ReadPattern(pattern);
                else if (rec.moduleId == CommBoardModuleId) Error(e.Path + ".pattern", "a comm_board encounter needs its pattern (rounds and variations)");

                var phases = e.Get("phases");
                if (phases != null)
                {
                    if (!phases.IsArray || phases.Count == 0)
                    {
                        Error(phases.Path, "phases[] must be a non-empty array (omit it for a single-module encounter)");
                    }

                    foreach (var ph in Items(phases)) ReadPhase(ph, rec);
                }

                rec.lockInEncounterId = OptRef(e, "lockInEncounterId", "encounters");
                rec.lockInSetIds = RefList(e, "lockInSetIds", "shardSets");
                var hasLockIn = rec.lockInEncounterId != null || rec.lockInSetIds.Count > 0;
                if (hasLockIn)
                {
                    if (rec.lockInEncounterId == null || rec.lockInSetIds.Count == 0)
                    {
                        Error(e.Path, "lockInEncounterId and lockInSetIds go together on the hover encounter");
                    }

                    if (rec.phases.Count > 0 || rec.typeId == "battle")
                    {
                        Error(e.Path + ".lockInEncounterId", "lockIn* is hover-only (it grants shards); chain a battle's hack with phases[]");
                    }

                    foreach (var setId in rec.lockInSetIds)
                    {
                        var set = Db.FindShardSet(setId);
                        if (set == null) continue;
                        foreach (var sid in set.shardIds) _hoverGrantedShards.Add(sid);
                    }
                }
            }

            private void ReadPhase(JsonNode ph, EncounterRecord rec)
            {
                if (!ph.IsObject)
                {
                    Error(ph.Path, "a phase must be an object {key, moduleId, ...}");
                    return;
                }

                var phase = new EncounterPhaseRecord { key = OptString(ph, "key"), moduleId = ReqString(ph, "moduleId") };
                if (phase.moduleId != null)
                {
                    var resolves = _hasModules ? _moduleIds.Contains(phase.moduleId) : PuzzleModuleRegistry.IsRegistered(phase.moduleId);
                    if (!resolves && !(phase.moduleId == rec.moduleId))
                    {
                        Error(ph.Path + ".moduleId", $"\"{phase.moduleId}\" does not resolve to a module" + (_hasModules ? " in settings.modules" : string.Empty));
                    }
                }

                phase.padSource = OptString(ph, "padSource");
                if (phase.moduleId == CommBoardModuleId)
                {
                    if (phase.padSource == null) Error(ph.Path + ".padSource", "a comm_board phase needs padSource (\"unlockedShards\")");
                    else if (Array.IndexOf(PadSources, phase.padSource) < 0) Error(ph.Path + ".padSource", $"\"{phase.padSource}\" is not one of {string.Join(", ", PadSources)}");
                }

                var pattern = ph.Get("pattern");
                if (pattern != null) phase.pattern = ReadPattern(pattern);
                var miss = ph.Get("missDamage");
                if (miss != null) phase.hasMissDamage = CheckMissDamage(miss, out phase.missDamage);
                rec.phases.Add(phase);
            }

            private CommPatternRecord ReadPattern(JsonNode p)
            {
                var rec = new CommPatternRecord();
                if (!p.IsObject)
                {
                    Error(p.Path, "must be an object {rounds, defaultVariation?, defaultSequenceSource?, roundsSpec?}");
                    return rec;
                }

                rec.hasPattern = true;
                if (ReqInt(p, "rounds", out rec.rounds) && rec.rounds < 1)
                {
                    Error(p.Path + ".rounds", "must be 1 or more");
                    rec.rounds = 1;
                }

                rec.defaultVariation = CheckVariation(p, "defaultVariation") ?? "normal";
                rec.defaultSequenceSource = CheckSource(p, "defaultSequenceSource") ?? "authored";
                var maxPad = Db.commBoard.present ? Db.commBoard.maxPadCount : int.MaxValue;
                var seen = new HashSet<int>();
                foreach (var r in Items(p.Get("roundsSpec")))
                {
                    if (!r.IsObject)
                    {
                        Error(r.Path, "must be an object {index, variation?, sequenceSource?, sequence?}");
                        continue;
                    }

                    var round = new CommPatternRoundRecord();
                    if (ReqInt(r, "index", out round.index))
                    {
                        if (round.index < 1 || round.index > rec.rounds) Error(r.Path + ".index", $"must be from 1 to rounds ({rec.rounds})");
                        else if (!seen.Add(round.index)) Error(r.Path + ".index", $"duplicate round {round.index}");
                    }

                    round.variation = CheckVariation(r, "variation");
                    round.sequenceSource = CheckSource(r, "sequenceSource");
                    var seq = r.Get("sequence");
                    if (seq != null) round.sequence = ReadPadSequence(seq, maxPad);
                    rec.roundsSpec.Add(round);
                }

                rec.roundsSpec.Sort((a, b) => a.index.CompareTo(b.index));
                return rec;
            }

            private string CheckVariation(JsonNode owner, string key)
            {
                var v = OptString(owner, key);
                if (v == null) return null;
                var modes = Db.commBoard.present ? Db.commBoard.patternModes : new List<string>(RuntimePatternModes);
                if (!modes.Contains(v))
                {
                    Error(owner.Path + "." + key, $"\"{v}\" is not in settings.commBoard.patternModes ({string.Join(", ", modes)})");
                }

                return v;
            }

            private string CheckSource(JsonNode owner, string key)
            {
                var v = OptString(owner, key);
                if (v != null && Array.IndexOf(SequenceSources, v) < 0)
                {
                    Error(owner.Path + "." + key, $"\"{v}\" is not \"authored\" or \"randomized\"");
                }

                return v;
            }

            /// <summary>Same lint as Forge: error if not a multiple of 10; warning for multiples other than 10 or 20.</summary>
            private bool CheckMissDamage(JsonNode v, out int damage)
            {
                if (!CheckDamage(v, out damage)) return false;
                if (damage != 10 && damage != 20)
                {
                    Warn(v.Path, $"missDamage {damage} is not 10 (half a heart) or 20 (a whole heart)");
                }

                return true;
            }

            // ---------------- attack rows ----------------

            private void ReadAttackRow31(JsonNode row, AttackRowRecord r, string tableModuleId)
            {
                OptInt(row, "minRound", out r.minRound);
                OptInt(row, "maxRound", out r.maxRound);
                if (r.minRound > 0 && r.maxRound > 0 && r.maxRound < r.minRound)
                {
                    Error(row.Path + ".maxRound", "must be at least minRound");
                }

                var ps = row.Get("params");
                if (ps != null && !ps.IsObject)
                {
                    Error(ps.Path, "must be an object");
                    ps = null;
                }

                if (ps != null)
                {
                    foreach (var key in ps.Keys)
                    {
                        var v = ps.Get(key);
                        var p = new TuningParam { key = key };
                        if (v.IsNumber) { p.kind = TuningParamKind.Number; p.numberValue = v.NumberValue; }
                        else if (v.IsBool) { p.kind = TuningParamKind.Bool; p.boolValue = v.BoolValue; }
                        else if (v.IsString) { p.kind = TuningParamKind.String; p.stringValue = v.StringValue; }
                        else
                        {
                            Error(v.Path, "an attack param must be a number, true/false or text");
                            continue;
                        }

                        r.parameters.Add(p);
                    }
                }

                var module = Db.FindModule(tableModuleId ?? "memory_pad");
                if (module == null || !module.hasAttackKinds || r.kind == null) return;
                var kind = module.FindKind(r.kind);
                if (kind == null)
                {
                    Error(row.Path + ".kind", $"attack kind \"{r.kind}\" is not registered in settings.modules[{module.id}].attackKinds");
                    return;
                }

                foreach (var spec in kind.parameters)
                {
                    var v = ps?.Get(spec.key);
                    if (v == null)
                    {
                        if (spec.required) Error(row.Path + ".params." + spec.key, $"missing; {kind.key} needs it");
                        continue;
                    }

                    CheckAttackParam(v, spec);
                }

                if (ps == null) return;
                foreach (var key in ps.Keys)
                {
                    var known = false;
                    foreach (var spec in kind.parameters) known |= spec.key == key;
                    if (!known) Warn(ps.Path + "." + key, $"not a {kind.key} param; ignored");
                }
            }

            private void CheckAttackParam(JsonNode v, AttackKindParamRecord spec)
            {
                switch (spec.type)
                {
                    case "int":
                    case "float":
                    {
                        var ok = spec.type == "int" ? v.TryGetInt(out _) : v.IsNumber;
                        if (!ok)
                        {
                            Error(v.Path, spec.type == "int" ? "must be a whole number" : "must be a number");
                            return;
                        }

                        var n = v.NumberValue;
                        if (spec.hasMin && n < spec.min) Error(v.Path, $"must be at least {spec.min}");
                        if (spec.hasMax && n > spec.max) Error(v.Path, $"must be at most {spec.max}");
                        return;
                    }
                    case "bool":
                        if (!v.IsBool) Error(v.Path, "must be true or false");
                        return;
                    case "enum":
                        if (!v.IsString || !spec.options.Contains(v.StringValue))
                        {
                            Error(v.Path, $"must be one of {string.Join(", ", spec.options)}");
                        }

                        return;
                    case "string":
                        if (!v.IsString) Error(v.Path, "must be text");
                        return;
                }
            }

            // ---------------- cross checks ----------------

            private bool IsAdventure(EncounterRecord e) => string.IsNullOrEmpty(e.playModeKey) || e.playModeKey == "adventure";

            private void Lint31()
            {
                var staticAudio = Db.commBoard != null ? Db.FindAudio(Db.commBoard.staticMissAudioId) : null;
                if (staticAudio != null && staticAudio.kind == "music")
                {
                    Error("$.settings.commBoard.missFeedbackAudio.static", $"\"{staticAudio.name}\" is a music track; the static miss cue is never the music track");
                }

                foreach (var a in _noiseAudioRefs)
                {
                    var audio = Db.FindAudio(a.Key);
                    if (audio == null) continue;
                    if (audio.kind == "music")
                    {
                        Error(a.Value, $"noise stage audio \"{audio.name}\" is a music track; the noise bed is never the music track");
                    }
                    else if (audio.kind != "noise")
                    {
                        Warn(a.Value, $"noise stage audio \"{audio.name}\" is kind \"{audio.kind}\", expected \"noise\"");
                    }
                }

                foreach (var g in _grantShardRefs)
                {
                    if (_hoverGrantedShards.Contains(g.Key))
                    {
                        Error(g.Value, $"shard {g.Key} is already granted by a hover run (lockInSetIds); do not also grantShard it");
                    }
                }

                foreach (var a in _addPadIndexRefs)
                {
                    var pad = Db.commBoard.FindPad(a.Key);
                    if (pad != null && (pad.unlocksOnSetId != null || pad.unlocksOnTokenId != null))
                    {
                        Warn(a.Value, $"pad {a.Key} also unlocks on its own (pads[].unlocksOn); addPad and unlocksOn both unlock it");
                    }
                }

                foreach (var e in Db.encounters)
                {
                    if (IsAdventure(e) && e.onLose != null && e.onLose.Count > 0)
                    {
                        Warn($"$.encounters[{e.key ?? e.id}].onLose", "an Adventure encounter loss goes to the continue screen; onLose rarely fits");
                    }
                }

                foreach (var src in _onEncounterLoseSources)
                {
                    var enc = src.Key != null ? Db.FindEncounter(src.Key) : null;
                    if (enc != null && IsAdventure(enc))
                    {
                        Warn(src.Value, "onEncounterLose on an Adventure encounter: the loss goes to the continue screen");
                    }
                }

                if (Minor < 1) return;

                foreach (var w in Db.worlds)
                {
                    if (w.id != null && _worldMaps.TryGetValue(w.id, out var map))
                    {
                        if (string.IsNullOrEmpty(w.mapStartNodeId))
                        {
                            Error(map.Path + ".startNodeId", "missing; required when a world has a map");
                            continue;
                        }

                        var node = w.mapNodes.Find(n => n.id == w.mapStartNodeId);
                        if (node == null)
                        {
                            Error(map.Path + ".startNodeId", $"node \"{w.mapStartNodeId}\" does not exist in this world");
                            continue;
                        }

                        var stage = Db.FindStage(node.stageId);
                        if (stage == null || string.IsNullOrEmpty(stage.entrySceneId))
                        {
                            Error(map.Path + ".startNodeId", "the start node's stage has no entrySceneId, so a continue has no world start");
                        }
                    }
                    else if (Db.continuePolicyAdventure == "unlimited" && string.IsNullOrEmpty(w.entrySceneId))
                    {
                        Error($"$.worlds[{w.key ?? w.id}].entrySceneId", "missing; an Adventure world with unlimited continues needs its world start");
                    }
                }

                // From schemaMinor 1 contentHash covers the 3.1 JSON blocks (VerifyFiles). A minor-0 manifest carrying
                // 3.1 data still has a files-only hash, so its 3.1 collections are not covered.
                if (Db.header.schemaMinor < 1 && (Db.shards.Count > 0 || Db.shardSets.Count > 0 || Db.commBoard.present || Db.noiseProfiles.Count > 0 || Db.themeSlots.Count > 0))
                {
                    Warn("$.contentHash", "schemaMinor 0: contentHash covers packaged files only, so shards, shardSets, commBoard, noiseProfiles and themeSlots are not checked");
                }
            }
        }
    }
}
