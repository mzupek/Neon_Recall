using System.IO;
using AdventureLens.Core.Content;
using AdventureLens.Core.Editor.Import;
using UnityEditor;
using UnityEngine;

namespace NeonRecall.Title.Editor
{
    /// <summary>
    /// Keeps Resources/NeonRecallContentLink pointing at the baked NeonRecallContent.asset, so player builds
    /// load it with Resources.Load. Runs after each bake; also on the menu and from batchmode
    /// (-executeMethod NeonRecall.Title.Editor.NeonRecallContentLinker.LinkFromCommandLine).
    /// </summary>
    public sealed class NeonRecallContentLinker : AssetPostprocessor
    {
        public const string LinkAssetPath = "Assets/Titles/NeonRecall/Resources/" + NeonRecallContent.LinkResourcesPath + ".asset";

        [MenuItem("Adventure Lens/Neon Recall/Link Baked Content")]
        public static void LinkFromMenu()
        {
            var ok = EnsureLink();
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Link Baked Content",
                    ok ? $"{LinkAssetPath} points at {ForgeImportService.DefaultDatabasePath}." : $"No baked content at {ForgeImportService.DefaultDatabasePath}. Run Import Forge Export first.",
                    "OK");
            }
        }

        public static void LinkFromCommandLine()
        {
            EditorApplication.Exit(EnsureLink() ? 0 : 1);
        }

        public static bool EnsureLink()
        {
            var db = AssetDatabase.LoadAssetAtPath<ContentDatabase>(ForgeImportService.DefaultDatabasePath);
            if (db == null)
            {
                Debug.LogError($"[NeonRecallContentLinker] No baked content at {ForgeImportService.DefaultDatabasePath}. Run Adventure Lens > Import Forge Export.");
                return false;
            }

            var link = AssetDatabase.LoadAssetAtPath<NeonRecallContentLink>(LinkAssetPath);
            if (link == null)
            {
                EnsureFolder(Path.GetDirectoryName(LinkAssetPath));
                link = ScriptableObject.CreateInstance<NeonRecallContentLink>();
                link.database = db;
                AssetDatabase.CreateAsset(link, LinkAssetPath);
                Debug.Log($"[NeonRecallContentLinker] Created {LinkAssetPath} -> {ForgeImportService.DefaultDatabasePath}");
            }
            else if (link.database != db)
            {
                link.database = db;
                EditorUtility.SetDirty(link);
                Debug.Log($"[NeonRecallContentLinker] Re-pointed {LinkAssetPath} -> {ForgeImportService.DefaultDatabasePath}");
            }

            AssetDatabase.SaveAssets();
            NeonRecallContent.ResetCache();
            return true;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var path in imported)
            {
                if (path == ForgeImportService.DefaultDatabasePath)
                {
                    EditorApplication.delayCall += () => EnsureLink();
                    NeonRecallContent.ResetCache();
                    return;
                }
            }
        }

        private static void EnsureFolder(string folder)
        {
            folder = folder.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
