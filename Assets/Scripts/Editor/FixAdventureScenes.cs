#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using NeonRecall.Game.Modes;
using NeonRecall.UI;

/// <summary>
/// One-time fix: Remove AutoPlaythroughTest from scenes and fix Title button
/// </summary>
public static class FixAdventureScenes
{
    [MenuItem("Neon Recall/Fix/Remove AutoPlaythrough From Scenes")]
    public static void RemoveAutoPlaythroughFromScenes()
    {
        string[] scenePaths = new string[]
        {
            "Assets/Scenes/Title.unity",
            "Assets/Scenes/Backstory.unity",
            "Assets/Scenes/Adventure_Walk.unity",
            "Assets/Scenes/Transition.unity",
            "Assets/Scenes/Adventure_Puzzle.unity",
            "Assets/Scenes/Results.unity"
        };
        
        int removedCount = 0;
        foreach (string scenePath in scenePaths)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            
            // Find and destroy PlaythroughTest GameObject
            GameObject playthroughTest = GameObject.Find("PlaythroughTest");
            if (playthroughTest != null)
            {
                Debug.Log($"[FixScenes] Removing PlaythroughTest from {scene.name}");
                Object.DestroyImmediate(playthroughTest);
                removedCount++;
            }
            
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        
        Debug.Log($"[FixScenes] Removed AutoPlaythroughTest from {removedCount} scenes");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }
    
    [MenuItem("Neon Recall/Fix/Add TitleController")]
    public static void AddTitleController()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Title.unity", OpenSceneMode.Single);
        
        // Find Canvas
        Canvas canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[FixScenes] No Canvas found in Title scene");
            return;
        }
        
        // Check for EventSystem
        EventSystem eventSystem = Object.FindObjectOfType<EventSystem>();
        if (eventSystem == null)
        {
            Debug.Log("[FixScenes] Adding EventSystem");
            GameObject esGo = new GameObject("EventSystem");
            eventSystem = esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();
        }
        else
        {
            Debug.Log("[FixScenes] EventSystem already exists");
            if (eventSystem.GetComponent<StandaloneInputModule>() == null)
            {
                eventSystem.gameObject.AddComponent<StandaloneInputModule>();
                Debug.Log("[FixScenes] Added StandaloneInputModule");
            }
        }
        
        // Find or create TitleController
        TitleController controller = Object.FindObjectOfType<TitleController>();
        if (controller == null)
        {
            GameObject controllerGo = new GameObject("TitleController");
            controller = controllerGo.AddComponent<TitleController>();
            Debug.Log("[FixScenes] Added TitleController");
        }
        
        // Find buttons
        Button[] buttons = canvas.GetComponentsInChildren<Button>(true);
        foreach (Button btn in buttons)
        {
            string btnName = btn.gameObject.name.ToLower();
            if (btnName.Contains("adventure") || btnName.Contains("start"))
            {
                controller._adventureButton = btn;
                Debug.Log($"[FixScenes] Assigned Adventure button: {btn.gameObject.name}");
            }
            else if (btnName.Contains("classic") || btnName.Contains("play"))
            {
                controller._classicButton = btn;
                Debug.Log($"[FixScenes] Assigned Classic button: {btn.gameObject.name}");
            }
        }
        
        // Fix background image raycast targets
        Image[] images = canvas.GetComponentsInChildren<Image>(true);
        foreach (Image img in images)
        {
            string imgName = img.gameObject.name.ToLower();
            if (imgName.Contains("background") || imgName.Contains("bg"))
            {
                img.raycastTarget = false;
                Debug.Log($"[FixScenes] Disabled raycast for {img.gameObject.name}");
            }
        }
        
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        
        Debug.Log("[FixScenes] Title scene fixed and saved");
    }
}
#endif
