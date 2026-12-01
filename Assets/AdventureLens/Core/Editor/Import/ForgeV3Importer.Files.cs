using System;
using System.Collections.Generic;
using System.IO;
using AdventureLens.Core.Content;

namespace AdventureLens.Core.Editor.Import
{
    public static partial class ForgeV3Importer
    {
        private sealed partial class Run
        {
            private void VerifyFiles()
            {
                if (string.IsNullOrEmpty(_o.ExportRoot) || !Directory.Exists(_o.ExportRoot))
                {
                    Error("$", $"export folder \"{_o.ExportRoot}\" not found, so files and contentHash cannot be checked");
                    return;
                }

                var rootFull = Path.GetFullPath(_o.ExportRoot);
                var entries = new List<KeyValuePair<string, string>>();
                var seen = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var f in ForgeContentHash.CollectFiles(_root))
                {
                    if (Path.IsPathRooted(f.Rel) || f.Rel.Contains("..") || f.Rel.Contains("\\"))
                    {
                        Error(f.JsonPath, $"\"{f.Rel}\" must be a package-relative path");
                        continue;
                    }

                    if (!seen.TryGetValue(f.Rel, out var actual))
                    {
                        var full = Path.GetFullPath(Path.Combine(rootFull, f.Rel));
                        if (!File.Exists(full))
                        {
                            Error(f.JsonPath, $"file \"{f.Rel}\" is missing from the export folder");
                            seen[f.Rel] = null;
                            continue;
                        }

                        actual = ForgeContentHash.Sha256File(full);
                        seen[f.Rel] = actual;
                        _r.FilesChecked++;
                    }

                    if (actual == null)
                    {
                        continue;
                    }

                    if (f.DeclaredSha256 != null && !string.Equals(f.DeclaredSha256, actual, StringComparison.OrdinalIgnoreCase))
                    {
                        Error(f.JsonPath, $"file \"{f.Rel}\" does not match its sha256 (changed after export?)");
                    }

                    if (f.InContentHash)
                    {
                        entries.Add(new KeyValuePair<string, string>(f.Rel, actual));
                    }
                }

                // 3.1 (schemaMinor >= 1): JSON-block lines join the packaged-file lines. Minor 0 stays files-only.
                var coversBlocks = Db.header.schemaMinor >= 1;
                if (coversBlocks)
                {
                    entries.AddRange(ForgeContentHash.CollectBlocks(_root));
                }

                var computed = ForgeContentHash.Compute(entries);
                _r.ComputedContentHash = computed;
                var declared = Db.header.contentHash;
                if (declared != null && !string.Equals(declared, computed, StringComparison.OrdinalIgnoreCase))
                {
                    Error("$.contentHash", coversBlocks
                        ? $"does not match the files on disk and the 3.1 JSON blocks (manifest {declared}, computed {computed}). Re-export from Forge"
                        : $"does not match the files on disk (manifest {declared}, files {computed}). Re-export from Forge");
                }
            }

            private IEnumerable<JsonNode> Objects(string collection)
            {
                var coll = _root.Get(collection);
                if (coll == null || !coll.IsArray)
                {
                    yield break;
                }

                foreach (var item in coll.Items)
                {
                    if (item.IsObject)
                    {
                        yield return item;
                    }
                }
            }

            private static IEnumerable<JsonNode> Items(JsonNode node)
            {
                if (node == null || !node.IsArray)
                {
                    yield break;
                }

                foreach (var item in node.Items)
                {
                    yield return item;
                }
            }

            private FlagValue ReadFlagValue(JsonNode v, FlagType type)
            {
                var fv = new FlagValue { type = type };
                if (type == FlagType.Bool)
                {
                    if (!v.IsBool)
                    {
                        Error(v.Path, "this is a bool flag, so the value must be true or false");
                        return fv;
                    }

                    fv.boolValue = v.BoolValue;
                }
                else if (!v.TryGetInt(out fv.intValue))
                {
                    Error(v.Path, "this is an int flag, so the value must be a whole number");
                }

                return fv;
            }

            private void RequireAnchor(JsonNode at, string regionId, string anchorId)
            {
                if (_regionAnchors.TryGetValue(regionId, out var anchors) && !anchors.Contains(anchorId))
                {
                    Error(at.Path, $"anchor \"{anchorId}\" does not exist in region {regionId}");
                }
            }

            private List<string> RefList(JsonNode owner, string key, string collection)
            {
                var list = new List<string>();
                var arr = owner.Get(key);
                if (arr == null)
                {
                    return list;
                }

                if (!arr.IsArray)
                {
                    Error(arr.Path, "must be an array of ids");
                    return list;
                }

                foreach (var v in arr.Items)
                {
                    if (!v.IsString)
                    {
                        Error(v.Path, "must be an id string");
                        continue;
                    }

                    RequireRef(v, collection, v.StringValue);
                    list.Add(v.StringValue);
                }

                return list;
            }

            private string ReqRef(JsonNode owner, string key, string collection)
            {
                var id = ReqString(owner, key);
                if (id != null)
                {
                    RequireRef(owner.Get(key), collection, id);
                }

                return id;
            }

            private string OptRef(JsonNode owner, string key, string collection)
            {
                var v = owner.Get(key);
                if (v == null || v.IsNull)
                {
                    return null;
                }

                if (!v.IsString || v.StringValue.Length == 0)
                {
                    Error(v.Path, "must be an id string");
                    return null;
                }

                RequireRef(v, collection, v.StringValue);
                return v.StringValue;
            }

            private void RequireRef(JsonNode at, string collection, string id)
            {
                if (!_ids.TryGetValue(collection, out var set) || !set.Contains(id))
                {
                    Error(at.Path, $"\"{id}\" is not in {collection}");
                }
            }

            private JsonNode ReqObject(JsonNode owner, string key)
            {
                var v = owner.Get(key);
                if (v == null || !v.IsObject)
                {
                    Error(owner.Path + "." + key, v == null ? "missing" : "must be an object");
                    return null;
                }

                return v;
            }

            private string ReqString(JsonNode owner, string key)
            {
                var v = owner.Get(key);
                if (v == null)
                {
                    Error(owner.Path + "." + key, "missing");
                    return null;
                }

                if (!v.IsString || v.StringValue.Length == 0)
                {
                    Error(v.Path, "must be non-empty text");
                    return null;
                }

                return v.StringValue;
            }

            private static string OptString(JsonNode owner, string key)
            {
                var v = owner.Get(key);
                return v != null && v.IsString ? v.StringValue : null;
            }

            private bool ReqInt(JsonNode owner, string key, out int value)
            {
                value = 0;
                var v = owner.Get(key);
                if (v == null)
                {
                    Error(owner.Path + "." + key, "missing");
                    return false;
                }

                if (!v.TryGetInt(out value))
                {
                    Error(v.Path, $"must be a whole number (found {v.ToJson()})");
                    return false;
                }

                return true;
            }

            private void OptInt(JsonNode owner, string key, out int value)
            {
                value = 0;
                var v = owner.Get(key);
                if (v != null && !v.TryGetInt(out value))
                {
                    Error(v.Path, $"must be a whole number (found {v.ToJson()})");
                }
            }

            private bool ReqBool(JsonNode owner, string key, out bool value)
            {
                value = false;
                var v = owner.Get(key);
                if (v == null)
                {
                    Error(owner.Path + "." + key, "missing");
                    return false;
                }

                if (!v.IsBool)
                {
                    Error(v.Path, "must be true or false");
                    return false;
                }

                value = v.BoolValue;
                return true;
            }

            private static bool IsContentHash(string s)
            {
                if (!s.StartsWith("sha256:", StringComparison.Ordinal) || s.Length != 7 + 64)
                {
                    return false;
                }

                for (var i = 7; i < s.Length; i++)
                {
                    var c = s[i];
                    if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                    {
                        return false;
                    }
                }

                return true;
            }

            private void Error(string path, string message) => _r.Errors.Add($"{path}: {message}");

            private void Warn(string path, string message) => _r.Warnings.Add($"{path}: {message}");
        }
    }
}
