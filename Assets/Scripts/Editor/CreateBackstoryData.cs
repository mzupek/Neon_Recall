using UnityEngine;
using UnityEditor;
using NeonRecall.UI;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Creates or updates BackstoryData with sample neon apocalypse content
    /// </summary>
    public static class CreateBackstoryData
    {
        [MenuItem("Neon Recall/Create Sample Backstory Data")]
        public static void CreateSampleData()
        {
            string path = "Assets/Resources/BackstoryData.asset";
            
            BackstoryData data = AssetDatabase.LoadAssetAtPath<BackstoryData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<BackstoryData>();
                
                if (!System.IO.Directory.Exists("Assets/Resources"))
                {
                    System.IO.Directory.CreateDirectory("Assets/Resources");
                }
                
                AssetDatabase.CreateAsset(data, path);
            }
            
            // Set sample panels
            data.panels = new string[]
            {
                "The neon grid flickered and died.\n\nIn an instant, the city's memories vanished into the dark.",
                "They called you a hacker. A criminal.\n\nBut you knew the truth: someone had stolen the grid's core memory.",
                "Now you ride through the ruins, breaching security gates and fighting corrupted drones.\n\nYour mission: restore what was lost."
            };
            
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            
            Debug.Log($"[CreateBackstoryData] ✓ Sample backstory created at {path} with {data.panels.Length} panels");
            Selection.activeObject = data;
        }
    }
}
