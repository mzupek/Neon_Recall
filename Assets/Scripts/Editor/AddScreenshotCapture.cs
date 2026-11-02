using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class AddScreenshotCapture
{
    static AddScreenshotCapture()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            
            var titleScene = EditorSceneManager.OpenScene("Assets/Scenes/Title.unity", OpenSceneMode.Single);
            
            // Check if ManualScreenshotCapture already exists
            var existing = GameObject.Find("ScreenshotCapture");
            if (existing == null)
            {
                var go = new GameObject("ScreenshotCapture");
                go.AddComponent<ManualScreenshotCapture>();
                
                // Make it persistent
                var persistScript = go.AddComponent<PersistentScreenshotCapture>();
                
                EditorSceneManager.SaveScene(titleScene);
                Debug.Log("[AddScreenshotCapture] Added ScreenshotCapture to Title scene");
            }
            
            // Delete this script after running once
            AssetDatabase.DeleteAsset("Assets/Scripts/Editor/AddScreenshotCapture.cs");
            AssetDatabase.DeleteAsset("Assets/Scripts/Editor/AddScreenshotCapture.cs.meta");
        };
    }
}

// Helper to make the screenshot capture persist across scenes
public class PersistentScreenshotCapture : MonoBehaviour
{
    void Awake()
    {
        DontDestroyOnLoad(gameObject);
    }
}
