using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace AdventureLens.Core.Editor.Import
{
    /// <summary>One packaged file listed by the manifest.</summary>
    public readonly struct ForgePackagedFile
    {
        public ForgePackagedFile(string rel, string declaredSha256, string jsonPath, bool hashedWithoutDeclaredSha)
        {
            Rel = rel;
            DeclaredSha256 = declaredSha256;
            JsonPath = jsonPath;
            HashedWithoutDeclaredSha = hashedWithoutDeclaredSha;
        }

        public string Rel { get; }

        /// <summary>The sha256 the manifest states for the file, or null when it states none.</summary>
        public string DeclaredSha256 { get; }

        public string JsonPath { get; }

        /// <summary>Clips carry no sha256 in the manifest, but Forge still puts them in contentHash.</summary>
        public bool HashedWithoutDeclaredSha { get; }

        /// <summary>True when Forge put this file into contentHash.</summary>
        public bool InContentHash => DeclaredSha256 != null || HashedWithoutDeclaredSha;
    }

    /// <summary>
    /// Re-computes Forge's v3 contentHash (IndieForgeAI src/core/storage/exportV3.ts computeContentHash, EXPORT.md
    /// "contentHash (v3.1)", Forge 66ea5f6): "sha256:" + sha256 over lines "rel sha256" joined by "\n", sorted by
    /// the first field with JavaScript localeCompare, manifest.json excluded. The files are the approved poses,
    /// clips and their thumbnails, and library files (visualAssets image/states, audioAssets, fonts).
    /// From schemaMinor 1 the list also holds "block:&lt;name&gt; sha256(canonical JSON)" lines (CollectBlocks).
    /// </summary>
    public static class ForgeContentHash
    {
        public static List<ForgePackagedFile> CollectFiles(JsonNode root)
        {
            var files = new List<ForgePackagedFile>();
            if (root == null || !root.IsObject)
            {
                return files;
            }

            foreach (var ch in Items(root.Get("characters")))
            {
                foreach (var pose in Items(ch.Get("poses")))
                {
                    AddFile(files, pose, "file", "sha256");
                }
            }

            foreach (var clip in Items(root.Get("clips")))
            {
                AddFile(files, clip, "file", null, true);
                AddFile(files, clip, "thumbnail", null, true);
            }

            foreach (var visual in Items(root.Get("visualAssets")))
            {
                AddFile(files, visual, "image", "sha256");
                foreach (var state in Items(visual.Get("states")))
                {
                    AddFile(files, state, "file", "sha256");
                }
            }

            foreach (var audio in Items(root.Get("audioAssets")))
            {
                AddFile(files, audio, "file", "sha256");
            }

            foreach (var font in Items(root.Get("fonts")))
            {
                AddFile(files, font, "file", "sha256");
            }

            return files;
        }

        public static string Compute(IEnumerable<KeyValuePair<string, string>> relAndSha256)
        {
            var unique = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in relAndSha256)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Key == "manifest.json" || string.IsNullOrEmpty(pair.Value))
                {
                    continue;
                }

                unique[pair.Key] = pair.Value;
            }

            var rels = new List<string>(unique.Keys);
            rels.Sort(LocaleCompare);
            var sb = new StringBuilder();
            for (var i = 0; i < rels.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append('\n');
                }

                sb.Append(rels[i]).Append(' ').Append(unique[rels[i]]);
            }

            return "sha256:" + Sha256Hex(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        /// <summary>
        /// The 3.1 JSON-block lines (exportV3.ts collectContentHashBlocks). Absent or null paths emit no line;
        /// empty arrays and objects still do. Keys are "block:&lt;name&gt;", values the hex sha256 of the canonical JSON.
        /// </summary>
        public static List<KeyValuePair<string, string>> CollectBlocks(JsonNode root)
        {
            var settings = root != null && root.IsObject ? root.Get("settings") : null;
            var commBoard = Field(settings, "commBoard");
            var pairs = new List<KeyValuePair<string, JsonNode>>
            {
                new KeyValuePair<string, JsonNode>("shards", Field(root, "shards")),
                new KeyValuePair<string, JsonNode>("shardSets", Field(root, "shardSets")),
                new KeyValuePair<string, JsonNode>("settings.commBoard", commBoard),
                new KeyValuePair<string, JsonNode>("powers", Field(commBoard, "powers")),
                new KeyValuePair<string, JsonNode>("noiseProfiles", Field(root, "noiseProfiles")),
                new KeyValuePair<string, JsonNode>("themeSlots", Field(root, "themeSlots")),
                new KeyValuePair<string, JsonNode>("playModes", Field(settings, "playModes")),
                new KeyValuePair<string, JsonNode>("encounterPhases", MapBlock(Field(root, "encounters"), "phases")),
                new KeyValuePair<string, JsonNode>("attackKinds", MapBlock(Field(settings, "modules"), "attackKinds")),
                new KeyValuePair<string, JsonNode>("entryScenes", EntryScenesBlock(Field(root, "worlds"), Field(root, "stages")))
            };

            var lines = new List<KeyValuePair<string, string>>();
            foreach (var pair in pairs)
            {
                if (pair.Value == null || pair.Value.IsNull)
                {
                    continue;
                }

                lines.Add(new KeyValuePair<string, string>("block:" + pair.Key, Sha256Hex(Encoding.UTF8.GetBytes(CanonicalJson(pair.Value)))));
            }

            return lines;
        }

        private static JsonNode Field(JsonNode owner, string key) => owner != null && owner.IsObject ? owner.Get(key) : null;

        /// <summary>{ item.id: item[field] } for items that have the field (null included), or null when none do.</summary>
        private static JsonNode MapBlock(JsonNode items, string field)
        {
            if (items == null || !items.IsArray || items.Count == 0)
            {
                return null;
            }

            var map = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
            foreach (var item in items.Items)
            {
                var id = Field(item, "id");
                var value = Field(item, field);
                if (!Truthy(id) || value == null)
                {
                    continue;
                }

                map[IdString(id)] = value;
            }

            return map.Count == 0 ? null : ToObject(map);
        }

        /// <summary>{worlds:{id:entrySceneId}, stages:{id:entrySceneId}}, only truthy entrySceneIds; null when both are empty.</summary>
        private static JsonNode EntryScenesBlock(JsonNode worlds, JsonNode stages)
        {
            var w = EntryMap(worlds);
            var s = EntryMap(stages);
            if (w.Count == 0 && s.Count == 0)
            {
                return null;
            }

            var block = JsonNode.NewObject();
            block.Set("worlds", ToObject(w));
            block.Set("stages", ToObject(s));
            return block;
        }

        private static Dictionary<string, JsonNode> EntryMap(JsonNode items)
        {
            var map = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
            if (items == null || !items.IsArray)
            {
                return map;
            }

            foreach (var item in items.Items)
            {
                var id = Field(item, "id");
                var scene = Field(item, "entrySceneId");
                if (Truthy(id) && Truthy(scene))
                {
                    map[IdString(id)] = scene;
                }
            }

            return map;
        }

        private static JsonNode ToObject(Dictionary<string, JsonNode> map)
        {
            var obj = JsonNode.NewObject();
            foreach (var pair in map)
            {
                obj.Set(pair.Key, pair.Value);
            }

            return obj;
        }

        private static string IdString(JsonNode id) => id.IsString ? id.StringValue : id.IsNumber ? FormatNumber(id.NumberValue) : id.ToJson();

        /// <summary>JavaScript truthiness of a JSON value (missing counts as undefined).</summary>
        private static bool Truthy(JsonNode v)
        {
            if (v == null) return false;
            switch (v.Kind)
            {
                case JsonKind.Null: return false;
                case JsonKind.Bool: return v.BoolValue;
                case JsonKind.Number: return v.NumberValue != 0 && !double.IsNaN(v.NumberValue);
                case JsonKind.String: return v.StringValue.Length > 0;
                default: return true;
            }
        }

        /// <summary>
        /// Forge's canonical JSON: JSON.stringify of the value with object keys sorted recursively by localeCompare,
        /// array order kept, no whitespace, JavaScript number formatting, null kept.
        /// </summary>
        public static string CanonicalJson(JsonNode value)
        {
            var sb = new StringBuilder();
            WriteCanonical(sb, value);
            return sb.ToString();
        }

        private static void WriteCanonical(StringBuilder sb, JsonNode v)
        {
            if (v == null)
            {
                sb.Append("null");
                return;
            }

            switch (v.Kind)
            {
                case JsonKind.Null:
                    sb.Append("null");
                    break;
                case JsonKind.Bool:
                    sb.Append(v.BoolValue ? "true" : "false");
                    break;
                case JsonKind.Number:
                    sb.Append(FormatNumber(v.NumberValue));
                    break;
                case JsonKind.String:
                    WriteJsString(sb, v.StringValue);
                    break;
                case JsonKind.Array:
                    sb.Append('[');
                    for (var i = 0; i < v.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        WriteCanonical(sb, v.Items[i]);
                    }

                    sb.Append(']');
                    break;
                case JsonKind.Object:
                    var keys = new List<string>();
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var k in v.Keys)
                    {
                        if (seen.Add(k)) keys.Add(k);
                    }

                    SortKeysLikeJs(keys);
                    sb.Append('{');
                    for (var i = 0; i < keys.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        WriteJsString(sb, keys[i]);
                        sb.Append(':');
                        WriteCanonical(sb, v.Get(keys[i]));
                    }

                    sb.Append('}');
                    break;
            }
        }

        /// <summary>
        /// Forge inserts keys in localeCompare order, but a JavaScript object always lists array-index keys
        /// ("0", "9", "10": canonical integers below 2^32 - 1) first, ascending numerically; JSON.stringify follows that.
        /// </summary>
        private static void SortKeysLikeJs(List<string> keys)
        {
            var index = new List<KeyValuePair<uint, string>>();
            var rest = new List<string>();
            foreach (var k in keys)
            {
                if (IsArrayIndex(k, out var n)) index.Add(new KeyValuePair<uint, string>(n, k));
                else rest.Add(k);
            }

            index.Sort((a, b) => a.Key.CompareTo(b.Key));
            rest.Sort(LocaleCompare);
            keys.Clear();
            foreach (var pair in index) keys.Add(pair.Value);
            keys.AddRange(rest);
        }

        private static bool IsArrayIndex(string k, out uint n)
        {
            n = 0;
            if (k.Length == 0 || k.Length > 10 || (k.Length > 1 && k[0] == '0')) return false;
            ulong v = 0;
            foreach (var c in k)
            {
                if (c < '0' || c > '9') return false;
                v = v * 10 + (ulong)(c - '0');
            }

            if (v >= uint.MaxValue) return false;
            n = (uint)v;
            return true;
        }

        /// <summary>JSON.stringify string quoting (well-formed): \" \\ \b \f \n \r \t, other controls and lone surrogates as \u00xx, the rest as-is.</summary>
        public static void WriteJsString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (var i = 0; i < s.Length; i++)
            {
                var c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                        {
                            sb.Append(c).Append(s[i + 1]);
                            i++;
                        }
                        else if (char.IsSurrogate(c))
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }

                        break;
                }
            }

            sb.Append('"');
        }

        /// <summary>
        /// ECMAScript Number::toString for finite doubles (what JSON.stringify writes): shortest round-trip digits,
        /// integers without ".0", plain notation for 1e-7 &lt; |x| &lt; 1e21, exponent form ("1e+21", "1.5e-7") otherwise.
        /// -0 is "0"; NaN and Infinity are "null".
        /// </summary>
        public static string FormatNumber(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return "null";
            if (x == 0) return "0";
            var neg = x < 0;
            var a = Math.Abs(x);

            // Shortest digits that round-trip.
            string e = null;
            for (var p = 1; p <= 17; p++)
            {
                e = a.ToString("E" + (p - 1), CultureInfo.InvariantCulture);
                if (double.Parse(e, NumberStyles.Float, CultureInfo.InvariantCulture) == a) break;
            }

            var ePos = e.IndexOf('E');
            var digits = e.Substring(0, ePos).Replace(".", "").TrimEnd('0');
            if (digits.Length == 0) digits = "0";
            var exp = int.Parse(e.Substring(ePos + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            var k = digits.Length;
            var n = exp + 1;
            var sb = new StringBuilder();
            if (neg) sb.Append('-');
            if (k <= n && n <= 21)
            {
                sb.Append(digits).Append('0', n - k);
            }
            else if (0 < n && n <= 21)
            {
                sb.Append(digits, 0, n).Append('.').Append(digits, n, k - n);
            }
            else if (-6 < n && n <= 0)
            {
                sb.Append("0.").Append('0', -n).Append(digits);
            }
            else
            {
                sb.Append(digits[0]);
                if (k > 1) sb.Append('.').Append(digits, 1, k - 1);
                var e1 = n - 1;
                sb.Append('e').Append(e1 >= 0 ? "+" : "-").Append(Math.Abs(e1).ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        public static string Sha256File(string fullPath)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(fullPath))
            {
                return ToHex(sha.ComputeHash(stream));
            }
        }

        public static string Sha256Hex(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(bytes));
            }
        }

        /// <summary>
        /// Matches JavaScript String.prototype.localeCompare (ICU root collation) for the characters Forge
        /// uses in package paths: punctuation sorts before digits, digits before letters,
        /// letters compare case-insensitively first, then lowercase before uppercase.
        /// Checked against the real Neon Recall export in the EditMode tests.
        /// </summary>
        public static int LocaleCompare(string a, string b)
        {
            var primary = ComparePrimary(a, b);
            if (primary != 0)
            {
                return primary;
            }

            var n = Math.Min(a.Length, b.Length);
            for (var i = 0; i < n; i++)
            {
                if (a[i] == b[i])
                {
                    continue;
                }

                var aLower = char.IsLower(a[i]);
                var bLower = char.IsLower(b[i]);
                if (aLower != bLower)
                {
                    return aLower ? -1 : 1;
                }
            }

            return string.CompareOrdinal(a, b);
        }

        private const string PunctuationOrder = " _-,;:!?.'\"()[]{}@*/\\&#%`^+<=>|~$";

        private static int ComparePrimary(string a, string b)
        {
            var n = Math.Min(a.Length, b.Length);
            for (var i = 0; i < n; i++)
            {
                var ra = Rank(a[i]);
                var rb = Rank(b[i]);
                if (ra != rb)
                {
                    return ra < rb ? -1 : 1;
                }
            }

            return a.Length.CompareTo(b.Length);
        }

        private static int Rank(char c)
        {
            var p = PunctuationOrder.IndexOf(c);
            if (p >= 0)
            {
                return p;
            }

            if (c >= '0' && c <= '9')
            {
                return 100 + (c - '0');
            }

            if (c < 128 && char.IsLetter(c))
            {
                return 200 + (char.ToLowerInvariant(c) - 'a');
            }

            return 1000 + char.ToLowerInvariant(c);
        }

        private static IEnumerable<JsonNode> Items(JsonNode array)
        {
            if (array == null || !array.IsArray)
            {
                yield break;
            }

            foreach (var item in array.Items)
            {
                if (item != null && item.IsObject)
                {
                    yield return item;
                }
            }
        }

        private static void AddFile(List<ForgePackagedFile> files, JsonNode owner, string fileKey, string shaKey, bool hashedWithoutDeclaredSha = false)
        {
            var file = owner.Get(fileKey);
            if (file == null || !file.IsString || file.StringValue.Length == 0)
            {
                return;
            }

            string declared = null;
            if (shaKey != null)
            {
                var sha = owner.Get(shaKey);
                if (sha != null && sha.IsString && sha.StringValue.Length > 0)
                {
                    declared = sha.StringValue;
                }
            }

            files.Add(new ForgePackagedFile(file.StringValue, declared, file.Path, hashedWithoutDeclaredSha));
        }

        private static string ToHex(byte[] hash)
        {
            var sb = new StringBuilder(hash.Length * 2);
            foreach (var b in hash)
            {
                sb.Append(b.ToString("x2"));
            }

            return sb.ToString();
        }
    }
}
