using System.Linq;
using NeonRecall.Shell;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Creates Assets/Scenes/Adventure_World1.unity (camera only; World1Director attaches at runtime) and lists it
    /// in Build Settings right after Title. Safe to re-run. Batchmode:
    /// -executeMethod NeonRecall.Editor.World1SceneSetup.CreateOrUpdate
    /// </summary>
    public static class World1SceneSetup
    {
        public const string ScenePath = "Assets/Scenes/" + ShellScenes.World1 + ".unity";

        [MenuItem("Neon Recall/Setup/Create World 1 Scene")]
        public static void CreateOrUpdate()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var cam = new GameObject("Main Camera");
                cam.tag = "MainCamera";
                var c = cam.AddComponent<Camera>();
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = Color.black;
                c.orthographic = true;
                cam.AddComponent<AudioListener>();
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
                Debug.Log($"[World1SceneSetup] Created {ScenePath}");
            }

            var guid = AssetDatabase.AssetPathToGUID(ScenePath);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.All(s => s.path != ScenePath))
            {
                var titleIndex = scenes.FindIndex(s => s.path.EndsWith("/" + ShellScenes.Title + ".unity"));
                scenes.Insert(titleIndex >= 0 ? titleIndex + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
                AssetDatabase.SaveAssets();
                Debug.Log($"[World1SceneSetup] Added {ScenePath} ({guid}) to Build Settings");
            }

            Debug.Log($"[World1SceneSetup] Build scenes: {string.Join(", ", EditorBuildSettings.scenes.Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path)))}");
        }
    }
}
