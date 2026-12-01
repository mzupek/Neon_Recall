using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;

namespace AdventureLens.Core.Editor.Import
{
    public static partial class ForgeV3Importer
    {
        private sealed partial class Run
        {
            private void ReadFlags()
            {
                foreach (var f in Objects("flags"))
                {
                    var rec = new FlagRecord
                    {
                        id = OptString(f, "id"),
                        key = OptString(f, "key"),
                        name = OptString(f, "name")
                    };
                    var type = ReqString(f, "type");
                    if (type != "bool" && type != "int")
                    {
                        if (type != null)
                        {
                            Error(f.Path + ".type", $"\"{type}\" is not \"bool\" or \"int\"");
                        }

                        continue;
                    }

                    rec.type = type == "int" ? FlagType.Int : FlagType.Bool;
                    var scope = ReqString(f, "scope");
                    if (scope == "game")
                    {
                        rec.scope = FlagScope.Game;
                    }
                    else if (scope == "world")
                    {
                        rec.scope = FlagScope.World;
                    }
                    else if (scope != null)
                    {
                        Error(f.Path + ".scope", $"\"{scope}\" is not \"game\" or \"world\"");
                    }

                    var def = f.Get("default");
                    if (def == null)
                    {
                        Error(f.Path + ".default", "missing");
                    }
                    else
                    {
                        rec.defaultValue = ReadFlagValue(def, rec.type);
                    }

                    Db.flags.Add(rec);
                }
            }

            private void ReadWorlds()
            {
                foreach (var w in Objects("worlds"))
                {
                    var rec = new WorldRecord { id = OptString(w, "id"), key = OptString(w, "key"), name = OptString(w, "name") };
                    OptInt(w, "order", out rec.order);
                    ReadWorld31(w, rec);
                    var map = w.Get("map");
                    if (map != null && map.IsObject)
                    {
                        OptRef(map, "backgroundAssetId", "visualAssets");
                        var nodeIds = new HashSet<string>(StringComparer.Ordinal);
                        foreach (var n in Items(map.Get("nodes")))
                        {
                            if (!n.IsObject)
                            {
                                continue;
                            }

                            var nid = OptString(n, "id");
                            if (nid != null)
                            {
                                nodeIds.Add(nid);
                            }

                            ReqRef(n, "stageId", "stages");
                        }

                        foreach (var p in Items(map.Get("paths")))
                        {
                            if (!p.IsObject)
                            {
                                continue;
                            }

                            foreach (var end in new[] { "from", "to" })
                            {
                                var v = ReqString(p, end);
                                if (v != null && !nodeIds.Contains(v))
                                {
                                    Error(p.Path + "." + end, $"map node \"{v}\" does not exist in this world");
                                }
                            }
                        }
                    }

                    Db.worlds.Add(rec);
                }
            }

            private void ReadStages()
            {
                foreach (var s in Objects("stages"))
                {
                    var rec = new StageRecord
                    {
                        id = OptString(s, "id"),
                        key = OptString(s, "key"),
                        name = OptString(s, "name"),
                        worldId = ReqRef(s, "worldId", "worlds"),
                        entryRegionId = OptRef(s, "entryRegionId", "regions"),
                        entryAnchor = OptString(s, "entryAnchor")
                    };
                    OptInt(s, "order", out rec.order);
                    var optional = s.Get("optional");
                    rec.optional = optional != null && optional.IsBool && optional.BoolValue;
                    if (rec.entryRegionId != null && rec.entryAnchor != null)
                    {
                        RequireAnchor(s.Get("entryAnchor"), rec.entryRegionId, rec.entryAnchor);
                    }

                    rec.clearedBy = RefList(s, "clearedBy", "encounters");
                    rec.unlockAfter = RefList(s, "unlockAfter", "stages");
                    rec.unlockConditionJson = OptCondition(s, "unlockCondition");
                    rec.entrySceneId = OptRef(s, "entrySceneId", "scenes");
                    Db.stages.Add(rec);
                }
            }

            private void ReadRegions()
            {
                foreach (var g in Objects("regions"))
                {
                    var rec = new RegionRecord
                    {
                        id = OptString(g, "id"),
                        key = OptString(g, "key"),
                        name = OptString(g, "name"),
                        stageId = OptRef(g, "stageId", "stages"),
                        spawn = OptString(g, "spawn")
                    };
                    OptRef(g, "backgroundAssetId", "visualAssets");
                    HashSet<string> anchors = null;
                    if (rec.id != null && _regionAnchors.TryGetValue(rec.id, out anchors))
                    {
                        rec.anchorIds.AddRange(anchors);
                        if (rec.spawn != null && !anchors.Contains(rec.spawn))
                        {
                            Error(g.Path + ".spawn", $"anchor \"{rec.spawn}\" does not exist in this region");
                        }
                    }

                    foreach (var edge in Items(g.Get("edges")))
                    {
                        foreach (var end in Items(edge))
                        {
                            if (end.IsString && anchors != null && !anchors.Contains(end.StringValue))
                            {
                                Error(end.Path, $"anchor \"{end.StringValue}\" does not exist in this region");
                            }
                        }
                    }

                    foreach (var hs in Items(g.Get("hotspots")))
                    {
                        if (!hs.IsObject)
                        {
                            Error(hs.Path, "must be an object");
                            continue;
                        }

                        var h = new HotspotRecord
                        {
                            id = ReqString(hs, "id"),
                            anchor = ReqString(hs, "anchor"),
                            prompt = OptString(hs, "prompt"),
                            triggerId = OptRef(hs, "triggerId", "triggers"),
                            encounterId = OptRef(hs, "encounterId", "encounters")
                        };
                        if (h.anchor != null && anchors != null && !anchors.Contains(h.anchor))
                        {
                            Error(hs.Path + ".anchor", $"anchor \"{h.anchor}\" does not exist in this region");
                        }

                        rec.hotspots.Add(h);
                    }

                    foreach (var x in Items(g.Get("exits")))
                    {
                        if (!x.IsObject)
                        {
                            continue;
                        }

                        var to = OptRef(x, "toRegionId", "regions");
                        var toMap = x.Get("toWorldMap");
                        var isMap = toMap != null && toMap.IsBool && toMap.BoolValue;
                        if ((to != null) == isMap)
                        {
                            Error(x.Path, "an exit needs exactly one of toRegionId or toWorldMap: true");
                        }

                        var toAnchor = OptString(x, "toAnchor");
                        if (to != null && toAnchor != null)
                        {
                            RequireAnchor(x.Get("toAnchor"), to, toAnchor);
                        }
                    }

                    Db.regions.Add(rec);
                }
            }

            private void ReadNpcs()
            {
                foreach (var n in Objects("npcs"))
                {
                    OptRef(n, "characterId", "characters");
                    OptRef(n, "defaultDialogueId", "dialogues");
                    foreach (var p in Items(n.Get("placements")))
                    {
                        if (!p.IsObject)
                        {
                            continue;
                        }

                        var region = ReqRef(p, "regionId", "regions");
                        var anchor = OptString(p, "anchorId");
                        if (region != null && anchor != null)
                        {
                            RequireAnchor(p.Get("anchorId"), region, anchor);
                        }

                        OptRef(p, "interactTriggerId", "triggers");
                        OptCondition(p, "condition");
                    }
                }
            }

            private void ReadDialogues()
            {
                foreach (var d in Objects("dialogues"))
                {
                    var nodeIds = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var n in Items(d.Get("nodes")))
                    {
                        var id = n.IsObject ? OptString(n, "id") : null;
                        if (id != null && !nodeIds.Add(id))
                        {
                            Error(n.Path + ".id", $"duplicate dialogue node id \"{id}\"");
                        }
                    }

                    var start = ReqString(d, "startNodeId");
                    if (start != null && !nodeIds.Contains(start))
                    {
                        Error(d.Path + ".startNodeId", $"node \"{start}\" does not exist in this dialogue");
                    }

                    foreach (var n in Items(d.Get("nodes")))
                    {
                        if (!n.IsObject)
                        {
                            Error(n.Path, "must be an object");
                            continue;
                        }

                        CheckDialogueNext(n, nodeIds);
                        OptEffects(n, "effects", false);
                        OptCondition(n, "condition");
                        foreach (var c in Items(n.Get("choices")))
                        {
                            if (!c.IsObject)
                            {
                                Error(c.Path, "must be an object");
                                continue;
                            }

                            CheckDialogueNext(c, nodeIds);
                            OptEffects(c, "effects", false);
                            OptCondition(c, "condition");
                        }
                    }
                }
            }

            private void CheckDialogueNext(JsonNode owner, HashSet<string> nodeIds)
            {
                var next = OptString(owner, "next");
                if (next != null && !nodeIds.Contains(next))
                {
                    Error(owner.Path + ".next", $"node \"{next}\" does not exist in this dialogue");
                }
            }

            private void ReadRevealTokens()
            {
                foreach (var t in Objects("revealTokens"))
                {
                    var rec = new RevealTokenRecord
                    {
                        id = OptString(t, "id"),
                        key = OptString(t, "key"),
                        title = OptString(t, "title"),
                        flagId = OptRef(t, "flagId", "flags")
                    };
                    OptInt(t, "order", out rec.order);
                    OptCondition(t, "unlockedBy");
                    Db.revealTokens.Add(rec);
                }
            }

            private void ReadScenes()
            {
                foreach (var s in Objects("scenes"))
                {
                    OptRef(s, "storyboardId", "storyboards");
                }
            }
        }
    }
}
