using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Builds Neon Recall Movie Recorder presets (Game View MP4 + tall iPhone) and
    /// menu items to open / start / stop playthrough recording.
    /// </summary>
    public static class PlaythroughRecorderSetup
    {
        public const string AssetFolder = "Assets/Recorder";
        public const string ControllerAssetPath = AssetFolder + "/NeonRecallPlaythroughSettings.asset";
        public const string PresetAssetPath = AssetFolder + "/NeonRecallPlaythroughPreset.asset";
        public const string DesktopRecorderName = "Neon Recall 1080p";
        public const string TallRecorderName = "Neon Recall Tall iPhone";
        public const int DesktopWidth = 1920;
        public const int DesktopHeight = 1080;
        public const int TallWidth = 1170;
        public const int TallHeight = 2532;

        [MenuItem("Neon Recall/Record Playthrough", false, 10)]
        public static void OpenRecordPlaythrough()
        {
            EnsureRecordingsFolder();
            EnsureAssets();
            ApplyPresetToGlobal();
            ForceGameViewSize(DesktopWidth, DesktopHeight);
            var window = EditorWindow.GetWindow(typeof(RecorderWindow), false, "Recorder");
            if (window is RecorderWindow recorderWindow)
            {
                var settings = LoadControllerSettings();
                if (settings != null)
                    recorderWindow.SetRecorderControllerSettings(settings);
            }
            window.Focus();
            Debug.Log("[PlaythroughRecorder] Recorder window opened with Neon Recall playthrough preset (1920x1080, absolute Recordings/ path). Enter Play Mode, then Start Recording.");
        }

        [MenuItem("Neon Recall/Recording/Start Recording", false, 11)]
        public static void StartRecording()
        {
            EnsureRecordingsFolder();
            EnsureAssets();
            ApplyPresetToGlobal();
            ForceGameViewSize(DesktopWidth, DesktopHeight);
            var window = (RecorderWindow)EditorWindow.GetWindow(typeof(RecorderWindow), false, "Recorder");
            var settings = LoadControllerSettings();
            if (settings != null)
                window.SetRecorderControllerSettings(settings);
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[PlaythroughRecorder] Enter Play Mode first, then start recording.");
                return;
            }
            if (!window.IsRecording())
                window.StartRecording();
            Debug.Log($"[PlaythroughRecorder] Recording started → {GetRecordingsFolder()}");
        }

        [MenuItem("Neon Recall/Recording/Stop Recording", false, 12)]
        public static void StopRecording()
        {
            var windows = Resources.FindObjectsOfTypeAll<RecorderWindow>();
            if (windows == null || windows.Length == 0)
            {
                Debug.LogWarning("[PlaythroughRecorder] Recorder window is not open.");
                return;
            }
            var window = windows[0];
            if (window.IsRecording())
                window.StopRecording();
            Debug.Log("[PlaythroughRecorder] Recording stopped.");
        }

        [MenuItem("Neon Recall/Recording/Rebuild Preset Assets", false, 50)]
        public static void RebuildPresetAssets()
        {
            EnsureRecordingsFolder();
            CreateOrRefreshAssets(force: true);
            ApplyPresetToGlobal();
            Debug.Log($"[PlaythroughRecorder] Rebuilt {ControllerAssetPath} and {PresetAssetPath}");
        }

        [InitializeOnLoadMethod]
        static void BootEnsure()
        {
            EditorApplication.delayCall += () =>
            {
                EnsureRecordingsFolder();
                if (AssetDatabase.LoadAssetAtPath<RecorderControllerSettings>(ControllerAssetPath) == null)
                    CreateOrRefreshAssets(force: false);
            };
        }

        public static void EnsureAssets()
        {
            if (AssetDatabase.LoadAssetAtPath<RecorderControllerSettings>(ControllerAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<RecorderControllerSettingsPreset>(PresetAssetPath) == null)
            {
                CreateOrRefreshAssets(force: true);
            }
        }

        public static RecorderControllerSettings LoadControllerSettings()
        {
            EnsureAssets();
            return AssetDatabase.LoadAssetAtPath<RecorderControllerSettings>(ControllerAssetPath);
        }

        public static void ApplyPresetToGlobal()
        {
            EnsureAssets();
            var preset = AssetDatabase.LoadAssetAtPath<RecorderControllerSettingsPreset>(PresetAssetPath);
            if (preset == null) return;
            var global = RecorderControllerSettings.GetGlobalSettings();
            preset.ApplyTo(global);
        }

        public static string GetRecordingsFolder()
        {
            var projectRoot = Directory.GetParent(Application.dataPath)!.FullName;
            return Path.Combine(projectRoot, "Recordings");
        }

        public static void EnsureRecordingsFolder()
        {
            Directory.CreateDirectory(GetRecordingsFolder());
        }

        /// <summary>
        /// Absolute output stem under Recordings/. Must include the project root so
        /// FileNameGenerator resolves Root=Project (relative "Recordings/..." wrongly
        /// becomes Absolute → "/NeonRecall_…" at filesystem root, which AVAssetWriter
        /// rejects with NSURLErrorDomain -3000 / OSStatus -12143).
        /// Date wildcard is yyyy-MM-dd (no ':' or '/').
        /// </summary>
        public static string BuildOutputStem(string fileSuffix)
        {
            var folder = GetRecordingsFolder().Replace('\\', '/');
            return folder + "/NeonRecall_" + DefaultWildcard.Take + "_" + DefaultWildcard.Date + fileSuffix;
        }

        public static void ForceGameViewSize(int width, int height)
        {
            // Keep Game View on a fixed even size so H.264 encode stays stable across scenes.
            PlayModeWindow.SetViewType(PlayModeWindow.PlayModeViewTypes.GameView);
            PlayModeWindow.SetPlayModeFocused(true);
            PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "Neon Recall Recording");
        }

        public static RecorderControllerSettings BuildControllerSettings()
        {
            EnsureRecordingsFolder();

            var controller = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            controller.name = "NeonRecallPlaythroughSettings";
            controller.SetRecordModeToManual();
            controller.FrameRate = 30f;
            controller.FrameRatePlayback = FrameRatePlayback.Constant;
            controller.CapFrameRate = true;
            // Let Matt stop recording himself; RecorderWindow still stops cleanly on exit Play.
            controller.ExitPlayMode = false;

            var desktop = BuildMovieRecorder(
                DesktopRecorderName,
                DesktopWidth,
                DesktopHeight,
                enabled: true,
                fileSuffix: "");
            var tall = BuildMovieRecorder(
                TallRecorderName,
                TallWidth,
                TallHeight,
                enabled: false,
                fileSuffix: "_Tall");

            controller.AddRecorderSettings(desktop);
            controller.AddRecorderSettings(tall);
            return controller;
        }

        static MovieRecorderSettings BuildMovieRecorder(string name, int width, int height, bool enabled, string fileSuffix)
        {
            var settings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            settings.name = name;
            settings.Enabled = enabled;
            settings.CaptureAudio = true;
            // Unity Media Encoder H.264 MP4 — Medium is stable for multi-minute Apple Silicon captures.
            settings.EncoderSettings = new CoreEncoderSettings
            {
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.Medium,
                Codec = CoreEncoderSettings.OutputCodec.MP4
            };
            settings.ImageInputSettings = new GameViewInputSettings
            {
                OutputWidth = width,
                OutputHeight = height
            };
            settings.OutputFile = BuildOutputStem(fileSuffix);
            return settings;
        }

        static void CreateOrRefreshAssets(bool force)
        {
            if (!AssetDatabase.IsValidFolder(AssetFolder))
                AssetDatabase.CreateFolder("Assets", "Recorder");

            if (force)
            {
                if (AssetDatabase.LoadAssetAtPath<Object>(ControllerAssetPath) != null)
                    AssetDatabase.DeleteAsset(ControllerAssetPath);
                if (AssetDatabase.LoadAssetAtPath<Object>(PresetAssetPath) != null)
                    AssetDatabase.DeleteAsset(PresetAssetPath);
            }

            var controller = BuildControllerSettings();

            AssetDatabase.CreateAsset(controller, ControllerAssetPath);
            foreach (var recorder in controller.RecorderSettings)
            {
                recorder.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(recorder, controller);
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            RecorderControllerSettingsPreset.SaveAtPath(controller, PresetAssetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}
