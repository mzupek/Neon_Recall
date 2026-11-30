using System;
using System.Collections.Generic;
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
    /// Re-computes Forge's v3 contentHash (IndieForgeAI src/core/storage/exportV3.ts computeContentHash):
    /// "sha256:" + sha256 over lines "rel sha256" joined by "\n", sorted by rel with JavaScript localeCompare,
    /// manifest.json excluded. The files are the approved poses, clips and their thumbnails,
    /// and library files (visualAssets image/states, audioAssets, fonts).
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
