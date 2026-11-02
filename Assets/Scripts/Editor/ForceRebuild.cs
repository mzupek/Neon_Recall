using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using NeonRecall.Editor;

public static class ForceRebuild
{
    [MenuItem("Neon Recall/Force Rebuild Title Scene")]
    public static void RebuildTitle()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[ForceRebuild] Stopping play mode first...");
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += RebuildTitle;
            return;
        }
        
        Debug.Log("[ForceRebuild] Rebuilding Title scene...");
        
        // Access private method via reflection
        var type = typeof(BuildAdventureMVP);
        var method = type.GetMethod("BuildTitleScene", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        
        if (method != null)
        {
            method.Invoke(null, null);
            Debug.Log("[ForceRebuild] ✓ Done");
        }
        else
        {
            Debug.LogError("[ForceRebuild] Could not find BuildTitleScene");
        }
    }
    
    [MenuItem("Neon Recall/Start Playthrough Test")]
    public static void StartPlaytest()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[ForceRebuild] Already in play mode");
            return;
        }
        
        Debug.Log("[ForceRebuild] Opening Title scene and starting play mode...");
        EditorSceneManager.OpenScene("Assets/Scenes/Title.unity");
        EditorApplication.isPlaying = true;
    }
}
