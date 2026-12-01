using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;

namespace AdventureLens.Core.Editor.Import
{
    public static partial class ForgeV3Importer
    {
        private sealed partial class Run
        {
            private List<EffectRecord> OptEffects(JsonNode owner, string key, bool isLoseList)
            {
                var list = owner.Get(key);
                return list == null ? new List<EffectRecord>() : ParseEffects(list, isLoseList);
            }

            private List<EffectRecord> ParseEffects(JsonNode list, bool isLoseList)
            {
                var result = new List<EffectRecord>();
                if (!list.IsArray)
                {
                    Error(list.Path, "effects must be an array");
                    return result;
                }

                for (var i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    var rec = ParseEffect(e, isLoseList);
                    if (rec == null)
                    {
                        continue;
                    }

                    if (i != list.Count - 1 && Array.IndexOf(TakeoverEffectKeys, e.Keys[0]) >= 0)
                    {
                        Warn(e.Path, $"{e.Keys[0]} is a screen-takeover effect and should be last in its list");
                    }

                    result.Add(rec);
                }

                return result;
            }

            /// <summary>Only the keyed shape is accepted: one object, one known key.</summary>
            private EffectRecord ParseEffect(JsonNode e, bool isLoseList)
            {
                const string shape = "use the keyed shape, e.g. {\"addHeartContainer\":{\"count\":1}}";
                if (!e.IsObject || e.Count == 0)
                {
                    Error(e.Path, "an effect must be an object with exactly one known key; " + shape);
                    return null;
                }

                var knownCount = 0;
                foreach (var k in e.Keys)
                {
                    if (Array.IndexOf(EffectKeys, k) >= 0)
                    {
                        knownCount++;
                    }
                }

                if (knownCount == 0)
                {
                    var legacy = e.Has("do") || e.Has("type") || e.Has("kind") || e.Has("effect");
                    Error(e.Path, $"effect has no known key (found {string.Join(", ", e.Keys)})" +
                                  (legacy ? "; this looks like the old {\"do\":...} / {\"type\":...} shape, which is not accepted" : string.Empty) +
                                  "; " + shape);
                    return null;
                }

                if (e.Count > 1)
                {
                    Error(e.Path, $"effect has more than one key ({string.Join(", ", e.Keys)}); each effect is one key; " + shape);
                    return null;
                }

                var key = e.Keys[0];
                var body = e.Get(key);
                var rec = new EffectRecord { kind = (EffectKind)Array.IndexOf(EffectKeys, key) };

                if (key == "returnToWorldMap" || key == "refillLife")
                {
                    if (!body.IsBool || !body.BoolValue)
                    {
                        Error(body.Path, $"{key} must be true");
                        return null;
                    }

                    if (key == "refillLife" && isLoseList)
                    {
                        Error(e.Path, "refillLife is not allowed when an encounter is lost");
                        return null;
                    }

                    return rec;
                }

                if (!body.IsObject)
                {
                    Error(body.Path, $"{key} needs an object of parameters");
                    return null;
                }

                switch (key)
                {
                    case "setFlag":
                    {
                        rec.targetId = ReqRef(body, "flagId", "flags");
                        var value = body.Get("value");
                        if (value == null)
                        {
                            Error(body.Path + ".value", "missing");
                        }
                        else if (rec.targetId != null && _flagTypes.TryGetValue(rec.targetId, out var type))
                        {
                            rec.value = ReadFlagValue(value, type);
                        }

                        break;
                    }
                    case "incFlag":
                    {
                        rec.targetId = ReqRef(body, "flagId", "flags");
                        ReqInt(body, "by", out rec.amount);
                        if (rec.targetId != null && _flagTypes.TryGetValue(rec.targetId, out var type) && type != FlagType.Int)
                        {
                            Error(body.Path + ".flagId", "incFlag needs an int flag");
                        }

                        break;
                    }
                    case "clearFlag":
                        rec.targetId = ReqRef(body, "flagId", "flags");
                        break;
                    case "unlockStage":
                        rec.targetId = ReqRef(body, "stageId", "stages");
                        break;
                    case "startEncounter":
                        rec.targetId = ReqRef(body, "encounterId", "encounters");
                        break;
                    case "startDialogue":
                        rec.targetId = ReqRef(body, "dialogueId", "dialogues");
                        break;
                    case "playScene":
                        rec.targetId = ReqRef(body, "sceneId", "scenes");
                        break;
                    case "moveToRegion":
                        rec.targetId = ReqRef(body, "regionId", "regions");
                        rec.anchorId = OptString(body, "anchorId");
                        if (rec.targetId != null && rec.anchorId != null)
                        {
                            RequireAnchor(body.Get("anchorId"), rec.targetId, rec.anchorId);
                        }

                        break;
                    case "grantRevealToken":
                        rec.targetId = ReqRef(body, "tokenId", "revealTokens");
                        break;
                    case "addHeartContainer":
                        if (ReqInt(body, "count", out rec.amount) && rec.amount < 1)
                        {
                            Error(body.Path + ".count", "must be 1 or more");
                        }

                        break;
                    case "grantShard":
                        rec.targetId = ReqRef(body, "shardId", "shards");
                        if (rec.targetId != null)
                        {
                            _grantShardRefs.Add(new KeyValuePair<string, string>(rec.targetId, body.Path + ".shardId"));
                        }

                        break;
                    case "addPad":
                        ParseAddPad(body, rec);
                        break;
                    case "unlockPower":
                        rec.targetId = ReqRef(body, "powerId", "powers");
                        break;
                    case "addPowerCharges":
                        rec.targetId = ReqRef(body, "powerId", "powers");
                        if (ReqInt(body, "count", out rec.amount) && rec.amount < 1)
                        {
                            Error(body.Path + ".count", "must be 1 or more");
                        }

                        break;
                }

                return rec;
            }

            private string OptCondition(JsonNode owner, string key)
            {
                var c = owner.Get(key);
                if (c == null)
                {
                    return string.Empty;
                }

                CheckCondition(c, 0);
                return c.ToJson();
            }

            private void CheckCondition(JsonNode c, int depth)
            {
                if (depth > 32)
                {
                    Error(c.Path, "condition is nested too deeply");
                    return;
                }

                if (!c.IsObject || c.Count != 1)
                {
                    Error(c.Path, "a condition is an object with exactly one key: all, any, not, flag, stageCleared or encounterWon");
                    return;
                }

                var key = c.Keys[0];
                var body = c.Get(key);
                switch (key)
                {
                    case "all":
                    case "any":
                        if (!body.IsArray)
                        {
                            Error(body.Path, $"{key} needs an array of conditions");
                            return;
                        }

                        foreach (var child in body.Items)
                        {
                            CheckCondition(child, depth + 1);
                        }

                        return;
                    case "not":
                        CheckCondition(body, depth + 1);
                        return;
                    case "flag":
                    {
                        if (!body.IsObject)
                        {
                            Error(body.Path, "flag needs {flagId, op, value}");
                            return;
                        }

                        var flagId = ReqRef(body, "flagId", "flags");
                        var op = ReqString(body, "op");
                        if (op != null && Array.IndexOf(FlagOps, op) < 0)
                        {
                            Error(body.Path + ".op", $"\"{op}\" is not one of {string.Join(", ", FlagOps)}" + (op == "neq" ? " (Forge uses \"ne\")" : string.Empty));
                        }

                        var value = body.Get("value");
                        if (value == null)
                        {
                            Error(body.Path + ".value", "missing");
                        }
                        else if (flagId != null && _flagTypes.TryGetValue(flagId, out var type))
                        {
                            ReadFlagValue(value, type);
                            if (type == FlagType.Bool && (op == "gte" || op == "lte"))
                            {
                                Error(body.Path + ".op", $"{op} needs an int flag");
                            }
                        }

                        return;
                    }
                    case "stageCleared":
                        if (body.IsObject)
                        {
                            ReqRef(body, "stageId", "stages");
                        }
                        else
                        {
                            Error(body.Path, "stageCleared needs {stageId}");
                        }

                        return;
                    case "encounterWon":
                        if (body.IsObject)
                        {
                            ReqRef(body, "encounterId", "encounters");
                        }
                        else
                        {
                            Error(body.Path, "encounterWon needs {encounterId}");
                        }

                        return;
                    default:
                        Error(c.Path, $"\"{key}\" is not a known condition (all, any, not, flag, stageCleared, encounterWon)");
                        return;
                }
            }
        }
    }
}
