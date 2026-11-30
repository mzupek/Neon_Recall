using System;
using System.IO;
using System.Text;
using AdventureLens.Core.Content;
using UnityEditor;
using UnityEngine;

namespace AdventureLens.Core.Editor.Import
{
    /// <summary>
    /// Imports a Forge v3 export into a ContentDatabase asset.
    /// Menu: Adventure Lens > Import Forge Export (and Validate Forge Export, which writes nothing but the report).
    /// Batchmode: -executeMethod AdventureLens.Core.Editor.Import.ForgeImportService.ImportFromCommandLine
    ///            [-forgeManifest Assets/.../manifest.json] [-contentDatabase Assets/.../X.asset]
    /// A failed import never touches the existing asset, so the last good data stays.
    /// </summary>
    public static class ForgeImportService
    {
        public const string DefaultManifestPath = "Assets/IndieForge/game-neon-recall/manifest.json";
        public const string DefaultDatabasePath = "Assets/Titles/NeonRecall/Generated/NeonRecallContent.asset";
        public const string ReportPath = "Logs/AdventureLens/forge-import-report.txt";

        [MenuItem("Adventure Lens/Import Forge Export")]
        public static void ImportFromMenu()
        {
            var result = ImportFile(DefaultManifestPath, DefaultDatabasePath);
            ShowDialog("Import Forge Export", result, result.Ok ? $"Baked into {DefaultDatabasePath}." : "Nothing was changed; the last good data is kept.");
        }

        [MenuItem("Adventure Lens/Validate Forge Export")]
        public static void ValidateFromMenu()
        {
            var result = ValidateFile(DefaultManifestPath);
            WriteReport(result, DefaultManifestPath, null, false);
            LogResult(result);
            if (result.Database != null)
            {
                UnityEngine.Object.DestroyImmediate(result.Database);
            }

            ShowDialog("Validate Forge Export", result, "Validation only; nothing was baked.");
        }

        public static void ImportFromCommandLine()
        {
            var manifest = ArgValue("-forgeManifest") ?? DefaultManifestPath;
            var database = ArgValue("-contentDatabase") ?? DefaultDatabasePath;
            var result = ImportFile(manifest, database);
            EditorApplication.Exit(result.Ok ? 0 : 1);
        }

        /// <summary>Parses and checks the manifest and its files. Writes nothing.</summary>
        public static ForgeImportResult ValidateFile(string manifestPath)
        {
            var full = Path.GetFullPath(manifestPath);
            if (!File.Exists(full))
            {
                var missing = new ForgeImportResult();
                missing.Errors.Add($"{manifestPath}: file not found");
                return missing;
            }

            var json = File.ReadAllText(full, Encoding.UTF8);
            return ForgeV3Importer.Import(json, new ForgeImportOptions
            {
                ExportRoot = Path.GetDirectoryName(full),
                VerifyFiles = true,
                SourceLabel = manifestPath.Replace('\\', '/')
            });
        }

        /// <summary>Validates, then bakes into the asset only when there are no errors.</summary>
        public static ForgeImportResult ImportFile(string manifestPath, string databasePath)
        {
            var result = ValidateFile(manifestPath);
            var applied = false;
            if (result.Ok)
            {
                var existing = AssetDatabase.LoadAssetAtPath<ContentDatabase>(databasePath);
                if (existing != null)
                {
                    applied = ApplyIfValid(result, existing);
                    EditorUtility.SetDirty(existing);
                    UnityEngine.Object.DestroyImmediate(result.Database);
                    result.Database = existing;
                }
                else
                {
                    EnsureFolder(Path.GetDirectoryName(databasePath));
                    result.Database.name = Path.GetFileNameWithoutExtension(databasePath);
                    AssetDatabase.CreateAsset(result.Database, databasePath);
                    applied = true;
                }

                AssetDatabase.SaveAssets();
            }

            WriteReport(result, manifestPath, databasePath, applied);
            LogResult(result);
            return result;
        }

        /// <summary>Copies a good result into the target. A failed result leaves the target as it was.</summary>
        public static bool ApplyIfValid(ForgeImportResult result, ContentDatabase target)
        {
            if (result == null || !result.Ok || target == null)
            {
                return false;
            }

            target.CopyFrom(result.Database);
            return true;
        }

        public static string BuildReport(ForgeImportResult result, string manifestPath, string databasePath, bool applied)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Adventure Lens - Forge import report");
            sb.AppendLine($"When (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Manifest: {manifestPath}");
            sb.AppendLine($"Result: {(result.Errors.Count == 0 ? "OK" : "FAILED")}");
            if (databasePath != null)
            {
                sb.AppendLine(applied
                    ? $"Baked into: {databasePath}"
                    : $"Not baked. {databasePath} was left as it was (last good data kept).");
            }

            var db = result.Database;
            if (db != null && result.Errors.Count == 0)
            {
                var h = db.header;
                sb.AppendLine($"Schema: v{h.schemaVersion}.{h.schemaMinor}  Forge: {h.forgeVersion}  Exported: {h.exportedAt}");
                sb.AppendLine($"Game: {h.gameId} ({h.gameName})  Start world: {h.startWorldId}");
                sb.AppendLine($"contentHash: {h.contentHash}");
                var pl = db.playerLife;
                sb.AppendLine($"Player life: {pl.startHearts} of {pl.maxHearts} hearts, {pl.pointsPerHeart} points each, half hearts {pl.halfHearts}, refill on encounter start {pl.refillOnEncounterStart}, new container arrives full {db.newContainerArrivesFull}");
                sb.AppendLine($"Reveal tokens held as: {db.revealTokensHeld}");
                sb.AppendLine($"Counts: worlds {db.worlds.Count}, stages {db.stages.Count}, regions {db.regions.Count}, encounters {db.encounters.Count}, triggers {db.triggers.Count}, flags {db.flags.Count}, tuning profiles {db.tuningProfiles.Count}, attack tables {db.attackTables.Count}, reveal tokens {db.revealTokens.Count}");
            }

            sb.AppendLine($"Files checked: {result.FilesChecked}  Computed contentHash: {result.ComputedContentHash ?? "(not computed)"}");
            sb.AppendLine($"Errors ({result.Errors.Count}):");
            foreach (var e in result.Errors)
            {
                sb.AppendLine("  - " + e);
            }

            sb.AppendLine($"Warnings ({result.Warnings.Count}):");
            foreach (var w in result.Warnings)
            {
                sb.AppendLine("  - " + w);
            }

            return sb.ToString();
        }

        private static void WriteReport(ForgeImportResult result, string manifestPath, string databasePath, bool applied)
        {
            try
            {
                var full = Path.GetFullPath(ReportPath);
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllText(full, BuildReport(result, manifestPath, databasePath, applied), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AdventureLens] Could not write {ReportPath}: {ex.Message}");
            }
        }

        private static void LogResult(ForgeImportResult result)
        {
            foreach (var e in result.Errors)
            {
                Debug.LogError("[AdventureLens] Forge import error: " + e);
            }

            foreach (var w in result.Warnings)
            {
                Debug.LogWarning("[AdventureLens] Forge import warning: " + w);
            }

            var summary = result.Errors.Count == 0
                ? $"[AdventureLens] Forge import OK ({result.Warnings.Count} warnings). Report: {ReportPath}"
                : $"[AdventureLens] Forge import FAILED with {result.Errors.Count} errors; last good data kept. Report: {ReportPath}";
            if (result.Errors.Count == 0)
            {
                Debug.Log(summary);
            }
            else
            {
                Debug.LogError(summary);
            }
        }

        private static void ShowDialog(string title, ForgeImportResult result, string tail)
        {
            if (Application.isBatchMode)
            {
                return;
            }

            var body = result.Errors.Count == 0
                ? $"OK with {result.Warnings.Count} warnings. {tail}"
                : $"FAILED with {result.Errors.Count} errors. {tail}\n\nFirst error:\n{result.Errors[0]}\n\nFull list: {ReportPath}";
            EditorUtility.DisplayDialog(title, body, "OK");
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

        private static string ArgValue(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
