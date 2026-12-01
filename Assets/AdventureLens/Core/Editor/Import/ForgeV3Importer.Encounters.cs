using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;

namespace AdventureLens.Core.Editor.Import
{
    public static partial class ForgeV3Importer
    {
        private sealed partial class Run
        {
            private void ReadEncounters()
            {
                foreach (var e in Objects("encounters"))
                {
                    var rec = new EncounterRecord
                    {
                        id = OptString(e, "id"),
                        key = OptString(e, "key"),
                        name = OptString(e, "name"),
                        stageId = OptRef(e, "stageId", "stages"),
                        typeId = ReqString(e, "typeId"),
                        moduleId = ReqString(e, "moduleId"),
                        sceneId = OptRef(e, "sceneId", "scenes"),
                        tuningProfileId = OptRef(e, "tuningProfileId", "tuningProfiles")
                    };
                    if (rec.typeId != null && _hasEncounterTypes && !_encounterTypes.Contains(rec.typeId))
                    {
                        Error(e.Path + ".typeId", $"\"{rec.typeId}\" is not in settings.encounterTypes");
                    }

                    if (rec.moduleId != null && _hasModules && !_moduleIds.Contains(rec.moduleId))
                    {
                        Error(e.Path + ".moduleId", $"\"{rec.moduleId}\" is not in settings.modules");
                    }

                    foreach (var en in Items(e.Get("enemies")))
                    {
                        if (en.IsObject)
                        {
                            var id = ReqRef(en, "enemyId", "enemies");
                            if (id != null)
                            {
                                rec.enemyIds.Add(id);
                            }
                        }
                    }

                    rec.onWin = OptEffects(e, "onWin", false);
                    rec.onLose = OptEffects(e, "onLose", true);
                    ReadEncounter31(e, rec);
                    Db.encounters.Add(rec);
                }
            }

            private void ReadEnemies()
            {
                foreach (var en in Objects("enemies"))
                {
                    OptRef(en, "characterId", "characters");
                    OptRef(en, "attackTableId", "attackTables");
                    var module = OptString(en, "moduleId");
                    if (module != null && _hasModules && !_moduleIds.Contains(module))
                    {
                        Error(en.Path + ".moduleId", $"\"{module}\" is not in settings.modules");
                    }

                    var stats = en.Get("stats");
                    if (stats != null && stats.IsObject)
                    {
                        CheckDamageParams(stats);
                    }
                }
            }

            private void ReadAttackTables()
            {
                foreach (var t in Objects("attackTables"))
                {
                    var rec = new AttackTableRecord { id = OptString(t, "id"), name = OptString(t, "name") };
                    foreach (var row in Items(t.Get("rows")))
                    {
                        if (!row.IsObject)
                        {
                            Error(row.Path, "must be an object");
                            continue;
                        }

                        var r = new AttackRowRecord
                        {
                            id = ReqString(row, "id"),
                            label = OptString(row, "label"),
                            kind = ReqString(row, "kind")
                        };
                        OptInt(row, "weight", out r.weight);
                        ReadAttackRow31(row, r, OptString(t, "moduleId"));
                        var dmg = row.Get("damage");
                        if (dmg != null)
                        {
                            r.hasDamage = CheckDamage(dmg, out r.damage);
                        }

                        rec.rows.Add(r);
                    }

                    Db.attackTables.Add(rec);
                }
            }

            private void ReadTuningProfiles()
            {
                foreach (var t in Objects("tuningProfiles"))
                {
                    var rec = new TuningProfileRecord { id = OptString(t, "id"), name = OptString(t, "name") };
                    var ps = t.Get("params");
                    if (ps != null && !ps.IsObject)
                    {
                        Error(ps.Path, "must be an object");
                    }
                    else if (ps != null)
                    {
                        CheckDamageParams(ps);
                        foreach (var key in ps.Keys)
                        {
                            var v = ps.Get(key);
                            var p = new TuningParam { key = key };
                            if (v.IsNumber)
                            {
                                p.kind = TuningParamKind.Number;
                                p.numberValue = v.NumberValue;
                            }
                            else if (v.IsBool)
                            {
                                p.kind = TuningParamKind.Bool;
                                p.boolValue = v.BoolValue;
                            }
                            else if (v.IsString)
                            {
                                p.kind = TuningParamKind.String;
                                p.stringValue = v.StringValue;
                            }
                            else if (v.IsArray && IsNumberArray(v))
                            {
                                p.kind = TuningParamKind.NumberList;
                                foreach (var n in v.Items) p.numberList.Add(n.NumberValue);
                            }
                            else
                            {
                                Warn(v.Path, "only number, true/false, text or number-list params are baked; ignored");
                                continue;
                            }

                            rec.parameters.Add(p);
                        }
                    }

                    Db.tuningProfiles.Add(rec);
                }
            }

            private static bool IsNumberArray(JsonNode v)
            {
                foreach (var n in v.Items)
                {
                    if (!n.IsNumber) return false;
                }

                return true;
            }

            private void ReadTriggers()
            {
                foreach (var t in Objects("triggers"))
                {
                    if (t.Get("on") != null && t.Get("kind") == null)
                    {
                        Error(t.Path + ".on", "\"on\" is the old Unity plan name; Forge v3 uses \"kind\"");
                    }

                    var rec = new TriggerRecord { id = OptString(t, "id"), key = OptString(t, "key"), name = OptString(t, "name") };
                    var kind = ReqString(t, "kind");
                    var kindIndex = kind != null ? Array.IndexOf(TriggerKinds, kind) : -1;
                    if (kind != null && kindIndex < 0)
                    {
                        Error(t.Path + ".kind", $"\"{kind}\" is not a known trigger kind ({string.Join(", ", TriggerKinds)})");
                    }

                    if (kindIndex >= 0)
                    {
                        rec.kind = (TriggerKind)kindIndex;
                        rec.sourceRef = ReqString(t, "sourceRef");
                        if (rec.sourceRef != null)
                        {
                            CheckTriggerSource(t.Get("sourceRef"), rec.kind, rec.sourceRef);
                        }
                    }

                    var once = t.Get("once");
                    if (once != null && !once.IsBool)
                    {
                        Error(once.Path, "must be true or false");
                    }

                    rec.once = once != null && once.IsBool && once.BoolValue;
                    rec.conditionJson = OptCondition(t, "condition");
                    var effects = t.Get("effects");
                    if (effects == null)
                    {
                        Error(t.Path + ".effects", "missing");
                    }
                    else
                    {
                        rec.effects = ParseEffects(effects, kind == "onEncounterLose");
                    }

                    if (kind == "onEncounterLose")
                    {
                        _onEncounterLoseSources.Add(new KeyValuePair<string, string>(rec.sourceRef, t.Path));
                    }

                    Db.triggers.Add(rec);
                }
            }

            private void CheckTriggerSource(JsonNode at, TriggerKind kind, string source)
            {
                switch (kind)
                {
                    case TriggerKind.OnHotspot:
                        if (!_hotspotIds.Contains(source))
                        {
                            Error(at.Path, $"hotspot \"{source}\" does not exist in any region");
                        }

                        break;
                    case TriggerKind.OnEnterRegion:
                        RequireRef(at, "regions", source);
                        break;
                    case TriggerKind.OnStageEnter:
                        RequireRef(at, "stages", source);
                        break;
                    case TriggerKind.OnEncounterWin:
                    case TriggerKind.OnEncounterLose:
                        RequireRef(at, "encounters", source);
                        break;
                    case TriggerKind.OnDialogueEnd:
                        RequireRef(at, "dialogues", source);
                        break;
                    case TriggerKind.OnShardLockIn:
                        RequireRef(at, "shardSets", source);
                        break;
                }
            }

            private void ReadAudioAssets()
            {
                foreach (var a in Objects("audioAssets"))
                {
                    var rec = new AudioAssetRecord
                    {
                        id = OptString(a, "id"),
                        name = ReqString(a, "name"),
                        kind = OptString(a, "kind"),
                        file = ReqString(a, "file"),
                        sha256 = OptString(a, "sha256")
                    };
                    var duration = a.Get("durationSec");
                    if (duration != null && duration.IsNumber)
                    {
                        rec.durationSec = (float)duration.NumberValue;
                    }

                    Db.audioAssets.Add(rec);
                }
            }

            private void ReadDifficultyProfiles()
            {
                foreach (var d in Objects("difficultyProfiles"))
                {
                    var rec = new DifficultyProfileRecord
                    {
                        id = OptString(d, "id"),
                        key = ReqString(d, "key"),
                        name = OptString(d, "name")
                    };
                    rec.heroHpMultiplier = ReqPositive(d, "heroHpMultiplier");
                    rec.playbackSpeed = OptPositive(d, "playbackSpeed");
                    rec.attackWeightScale = OptPositive(d, "attackWeightScale");
                    OptInt(d, "hintCharges", out rec.hintCharges);
                    var dMiss = d.Get("missDamage");
                    if (dMiss != null)
                    {
                        rec.hasMissDamage = CheckMissDamage(dMiss, out rec.missDamage);
                    }

                    Db.difficultyProfiles.Add(rec);
                }
            }

            private double ReqPositive(JsonNode owner, string key)
            {
                var v = owner.Get(key);
                if (v == null)
                {
                    Error(owner.Path + "." + key, "missing");
                    return 1;
                }

                return CheckPositive(v);
            }

            private double OptPositive(JsonNode owner, string key)
            {
                var v = owner.Get(key);
                return v == null ? 1 : CheckPositive(v);
            }

            private double CheckPositive(JsonNode v)
            {
                if (!v.IsNumber || v.NumberValue <= 0)
                {
                    Error(v.Path, $"must be a number above 0 (found {v.ToJson()})");
                    return 1;
                }

                return v.NumberValue;
            }

            private void CheckDamageParams(JsonNode ps)
            {
                foreach (var key in ps.Keys)
                {
                    if (key == "damagePerHit" || key == "damage" || key.EndsWith("Damage", StringComparison.Ordinal))
                    {
                        CheckDamage(ps.Get(key), out _);
                    }
                }
            }

            private bool CheckDamage(JsonNode v, out int damage)
            {
                if (!v.TryGetInt(out damage))
                {
                    Error(v.Path, $"damage must be a whole number (found {v.ToJson()})");
                    return false;
                }

                if (damage < 0)
                {
                    Error(v.Path, $"damage cannot be negative (found {damage})");
                    return false;
                }

                if (damage % DamageMultiple != 0)
                {
                    Error(v.Path, $"damage {damage} is not a multiple of {DamageMultiple} (half a heart)");
                    return false;
                }

                return true;
            }
        }
    }
}
