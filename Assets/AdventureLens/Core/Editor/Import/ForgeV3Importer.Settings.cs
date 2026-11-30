using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Life;

namespace AdventureLens.Core.Editor.Import
{
    public static partial class ForgeV3Importer
    {
        private sealed partial class Run
        {
            private void CollectIds()
            {
                foreach (var name in RequiredCollections)
                {
                    if (_root.Get(name) == null)
                    {
                        Error("$." + name, "required collection is missing");
                    }
                }

                foreach (var name in IdCollections)
                {
                    var set = new HashSet<string>(StringComparer.Ordinal);
                    _ids[name] = set;
                    var coll = _root.Get(name);
                    if (coll == null)
                    {
                        continue; // Forge omits empty collections.
                    }

                    if (!coll.IsArray)
                    {
                        Error(coll.Path, "must be an array");
                        continue;
                    }

                    foreach (var item in coll.Items)
                    {
                        if (!item.IsObject)
                        {
                            Error(item.Path, "must be an object");
                            continue;
                        }

                        var id = ReqString(item, "id");
                        if (id != null && !set.Add(id))
                        {
                            Error(item.Path + ".id", $"duplicate id \"{id}\" in {name}");
                        }
                    }
                }

                foreach (var region in Objects("regions"))
                {
                    var id = OptString(region, "id");
                    var anchors = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var a in Items(region.Get("anchors")))
                    {
                        var aid = a.IsObject ? OptString(a, "id") : null;
                        if (aid != null)
                        {
                            anchors.Add(aid);
                        }
                    }

                    if (id != null)
                    {
                        _regionAnchors[id] = anchors;
                    }

                    foreach (var hs in Items(region.Get("hotspots")))
                    {
                        var hid = hs.IsObject ? OptString(hs, "id") : null;
                        if (hid != null)
                        {
                            _hotspotIds.Add(hid);
                        }
                    }
                }

                foreach (var flag in Objects("flags"))
                {
                    var id = OptString(flag, "id");
                    var type = OptString(flag, "type");
                    if (id != null && (type == "bool" || type == "int"))
                    {
                        _flagTypes[id] = type == "int" ? FlagType.Int : FlagType.Bool;
                    }
                }
            }

            private void ReadSettings()
            {
                var settings = ReqObject(_root, "settings");
                if (settings == null)
                {
                    return;
                }

                var modules = settings.Get("modules");
                if (modules != null)
                {
                    _hasModules = true;
                    foreach (var m in Items(modules))
                    {
                        var id = m.IsObject ? OptString(m, "id") : null;
                        if (id != null)
                        {
                            _moduleIds.Add(id);
                        }
                    }
                }

                var types = settings.Get("encounterTypes");
                if (types != null)
                {
                    _hasEncounterTypes = true;
                    foreach (var t in Items(types))
                    {
                        if (t.IsString)
                        {
                            _encounterTypes.Add(t.StringValue);
                        }
                        else if (t.IsObject && OptString(t, "id") != null)
                        {
                            _encounterTypes.Add(OptString(t, "id"));
                        }
                    }
                }

                ReadPlayerLife(settings);
            }

            /// <summary>
            /// Forge settings.playerLife onto Core PlayerLifeConfig:
            /// pointsPerHeart -> pointsPerHeart, startingHearts -> startHearts, maxHearts -> maxHearts,
            /// heartsDisplay "half"/"whole" -> halfHearts, refillOnEncounterStart -> refillOnEncounterStart,
            /// newContainerArrivesFull -> ContentDatabase.newContainerArrivesFull (fill for AddHeartContainer).
            /// </summary>
            private void ReadPlayerLife(JsonNode settings)
            {
                var pl = settings.Get("playerLife");
                if (pl == null || !pl.IsObject)
                {
                    Error(settings.Path + ".playerLife", "missing; set Player life in Forge's game settings and re-export");
                    return;
                }

                foreach (var key in pl.Keys)
                {
                    if (Array.IndexOf(KnownPlayerLifeKeys, key) < 0)
                    {
                        Warn(pl.Path + "." + key, "unknown playerLife field, ignored");
                    }
                }

                var config = new PlayerLifeConfig();
                var okAll = true;
                okAll &= ReqInt(pl, "pointsPerHeart", out config.pointsPerHeart);
                okAll &= ReqInt(pl, "startingHearts", out config.startHearts);

                if (pl.Get("maxHearts") == null)
                {
                    Error(pl.Path + ".maxHearts",
                        "missing. Forge leaves it out when it is unset, but Adventure Lens Core needs a heart cap (PlayerLifeConfig.maxHearts). Set Max hearts in Forge and re-export");
                    okAll = false;
                }
                else
                {
                    okAll &= ReqInt(pl, "maxHearts", out config.maxHearts);
                }

                var display = ReqString(pl, "heartsDisplay");
                if (display == "half")
                {
                    config.halfHearts = true;
                }
                else if (display == "whole")
                {
                    config.halfHearts = false;
                }
                else
                {
                    if (display != null)
                    {
                        Error(pl.Path + ".heartsDisplay", $"\"{display}\" is not \"half\" or \"whole\"");
                    }

                    okAll = false;
                }

                okAll &= ReqBool(pl, "refillOnEncounterStart", out config.refillOnEncounterStart);
                okAll &= ReqBool(pl, "newContainerArrivesFull", out var arrivesFull);

                if (!okAll)
                {
                    return;
                }

                foreach (var problem in config.Validate())
                {
                    Error(pl.Path, problem);
                }

                Db.playerLife = config;
                Db.newContainerArrivesFull = arrivesFull;
            }

            private void ReadRevealTokenRules()
            {
                var rules = _root.Get("revealTokenRules");
                if (rules == null)
                {
                    if (_ids["revealTokens"].Count > 0)
                    {
                        Error("$.revealTokenRules", "missing while revealTokens are exported");
                    }

                    return;
                }

                if (!rules.IsObject)
                {
                    Error(rules.Path, "must be an object {held, spenders}");
                    return;
                }

                var held = ReqString(rules, "held");
                if (held != null && held != ContentDatabase.RevealTokensHeldSavedCountPerType)
                {
                    Error(rules.Path + ".held", $"\"{held}\" is not supported; Core saves reveal tokens as \"{ContentDatabase.RevealTokensHeldSavedCountPerType}\"");
                }
                else if (held != null)
                {
                    Db.revealTokensHeld = held;
                }

                var spenders = rules.Get("spenders");
                if (spenders != null && !spenders.IsArray)
                {
                    Error(spenders.Path, "must be an array");
                }
                else if (spenders != null && spenders.Count > 0)
                {
                    Warn(spenders.Path, "reveal token spenders are not used by Core yet; ignored");
                }
            }
        }
    }
}
