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

        [MenuItem("Neon Recall/Record Playthrough", false, 10)]
        public static void OpenRecordPlaythrough()
        {
            EnsureAssets();
            ApplyPresetToGlobal();
            var window = EditorWindow.GetWindow(typeof(RecorderWindow), false, "Recorder");
            if (window is RecorderWindow recorderWindow)
            {
                var settings = LoadControllerSettings();
                if (settings != null)
                    recorderWindow.SetRecorderControllerSettings(settings);
            }
            window.Focus();
            Debug.Log("[PlaythroughRecorder] Recorder window opened with Neon Recall playthrough preset. Press Start Recording (or F10) while in Play Mode.");
        }

        [MenuItem("Neon Recall/Recording/Start Recording", false, 11)]
        public static void StartRecording()
        {
            EnsureAssets();
            ApplyPresetToGlobal();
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
            Debug.Log("[PlaythroughRecorder] Recording started.");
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
            CreateOrRefreshAssets(force: true);
            ApplyPresetToGlobal();
            Debug.Log($"[PlaythroughRecorder] Rebuilt {ControllerAssetPath} and {PresetAssetPath}");
        }

        [InitializeOnLoadMethod]
        static void BootEnsure()
        {
            EditorApplication.delayCall += () =>
            {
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

        public static RecorderControllerSettings BuildControllerSettings()
        {
            var controller = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            controller.name = "NeonRecallPlaythroughSettings";
            controller.SetRecordModeToManual();
            controller.FrameRate = 30f;
            controller.FrameRatePlayback = FrameRatePlayback.Constant;
            controller.CapFrameRate = true;
            controller.ExitPlayMode = false;

            var desktop = BuildMovieRecorder(
                DesktopRecorderName,
                1920,
                1080,
                enabled: true,
                fileSuffix: "");
            var tall = BuildMovieRecorder(
                TallRecorderName,
                1170,
                2532,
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
            settings.EncoderSettings = new CoreEncoderSettings
            {
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
                Codec = CoreEncoderSettings.OutputCodec.MP4
            };
            settings.ImageInputSettings = new GameViewInputSettings
            {
                OutputWidth = width,
                OutputHeight = height
            };
            // Project-relative: <project>/Recordings/NeonRecall_<Take>_<Date>[suffix]
            settings.OutputFile = "Recordings/NeonRecall_" + DefaultWildcard.Take + "_" + DefaultWildcard.Date + fileSuffix;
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

            // Persist controller + nested MovieRecorderSettings as a multi-object asset.
            AssetDatabase.CreateAsset(controller, ControllerAssetPath);
            foreach (var recorder in controller.RecorderSettings)
            {
                recorder.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(recorder, controller);
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            // Official Recorder List preset (reloadable into the Recorder window).
            RecorderControllerSettingsPreset.SaveAtPath(controller, PresetAssetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}
