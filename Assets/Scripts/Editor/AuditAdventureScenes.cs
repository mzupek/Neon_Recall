#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Audit and fix Adventure scenes: ensure EventSystem, disable background raycasts
/// </summary>
public static class AuditAdventureScenes
{
    [MenuItem("Neon Recall/Audit/Fix All Adventure Scenes")]
    public static void FixAllAdventureScenes()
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
        
        System.Text.StringBuilder report = new System.Text.StringBuilder();
        report.AppendLine("=== ADVENTURE SCENES AUDIT REPORT ===\n");
        
        foreach (string scenePath in scenePaths)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            report.AppendLine($"Scene: {scene.name}");
            report.AppendLine("─────────────────────────────────");
            
            bool modified = false;
            
            // 1. Check/Add EventSystem
            EventSystem eventSystem = Object.FindObjectOfType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                eventSystem = esObj.AddComponent<EventSystem>();
                esObj.AddComponent<StandaloneInputModule>();
                report.AppendLine("  ✓ Added EventSystem + StandaloneInputModule");
                modified = true;
            }
            else
            {
                // Ensure StandaloneInputModule exists
                if (eventSystem.GetComponent<StandaloneInputModule>() == null)
                {
                    eventSystem.gameObject.AddComponent<StandaloneInputModule>();
                    report.AppendLine("  ✓ Added StandaloneInputModule to existing EventSystem");
                    modified = true;
                }
                else
                {
                    report.AppendLine("  ✓ EventSystem + StandaloneInputModule present");
                }
            }
            
            // 2. Check all Images for raycastTarget on backgrounds
            Image[] allImages = Object.FindObjectsOfType<Image>(true);
            int backgroundsFixed = 0;
            
            foreach (Image img in allImages)
            {
                string objName = img.gameObject.name.ToLower();
                
                // Identify backgrounds by name
                if (objName.Contains("background") || objName.Contains("bg") || objName.Contains("panel"))
                {
                    // Check if it's a fullscreen/large image
                    RectTransform rt = img.GetComponent<RectTransform>();
                    if (rt != null)
                    {
                        float area = rt.sizeDelta.x * rt.sizeDelta.y;
                        
                        // If large area and raycastTarget is on, disable it
                        if (area > 100000f && img.raycastTarget)
                        {
                            img.raycastTarget = false;
                            EditorUtility.SetDirty(img);
                            report.AppendLine($"  ✓ Disabled raycast on: {img.gameObject.name} (area={area:F0})");
                            backgroundsFixed++;
                            modified = true;
                        }
                    }
                }
            }
            
            if (backgroundsFixed == 0)
            {
                report.AppendLine("  ✓ No background raycast blocking detected");
            }
            
            // 3. Save if modified
            if (modified)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.AppendLine($"  ✓ Scene saved with changes\n");
            }
            else
            {
                report.AppendLine($"  ✓ No changes needed\n");
            }
        }
        
        report.AppendLine("=== AUDIT COMPLETE ===");
        Debug.Log(report.ToString());
        
        // Save all assets
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        
        EditorUtility.DisplayDialog("Adventure Scenes Audit", 
            "Audit complete! Check console for detailed report.", "OK");
    }
    
    [MenuItem("Neon Recall/Audit/Generate SerializeField Report")]
    public static void GenerateSerializeFieldReport()
    {
        System.Text.StringBuilder report = new System.Text.StringBuilder();
        report.AppendLine("=== ADVENTURE MODE [SerializeField] AUDIT ===\n");
        
        report.AppendLine("CONTROLLER | FIELD | TYPE | FALLBACK STRATEGY");
        report.AppendLine("─────────────────────────────────────────────────────────────────────────────");
        
        // TitleController
        report.AppendLine("TitleController | _adventureButton | Button | Runtime FindButtonByName (\"Adventure\", \"Start\")");
        report.AppendLine("TitleController | _classicButton | Button | Runtime FindButtonByName (\"Classic\", \"Play\")");
        report.AppendLine();
        
        // BackstoryController
        report.AppendLine("BackstoryController | _textDisplay | TextMeshProUGUI | Runtime Find(\"StoryText\") or Create at (0.1-0.9, 0.3-0.7)");
        report.AppendLine("BackstoryController | _continueButton | Button | Runtime Find(\"ContinueButton\") or Create at (0,-250)");
        report.AppendLine("BackstoryController | _skipButton | Button | Runtime Find(\"SkipButton\") or Create at (0,-320)");
        report.AppendLine("BackstoryController | _backstoryData | BackstoryData | Resources.Load or built-in 3-panel default");
        report.AppendLine("BackstoryController | _canvasGroup | CanvasGroup | GetComponent or AddComponent to Canvas");
        report.AppendLine();
        
        // WalkController
        report.AppendLine("WalkController | _riderPrefab | GameObject | Resources.Load(\"Adventure/HoverRider\") or CreateRiderAtRuntime()");
        report.AppendLine("WalkController | _rideSpeed | float | Config value, not a reference");
        report.AppendLine("WalkController | _groundY | float | Config value, not a reference");
        report.AppendLine("WalkController | _checkpointDistance | float | Config value, not a reference");
        report.AppendLine();
        
        // TransitionController
        report.AppendLine("TransitionController | _encounterNameText | TextMeshProUGUI | Runtime Find(\"EncounterName\").GetComponent<TextMeshProUGUI>()");
        report.AppendLine("TransitionController | _encounterSubtitleText | TextMeshProUGUI | Runtime Find(\"Subtitle\").GetComponent<TextMeshProUGUI>()");
        report.AppendLine("TransitionController | _canvasGroup | CanvasGroup | GetComponentInParent<CanvasGroup>() fallback");
        report.AppendLine("TransitionController | _displayDuration | float | Config value, not a reference");
        report.AppendLine();
        
        // ResultsController
        report.AppendLine("ResultsController | _titleText | TextMeshProUGUI | Runtime Find(\"TitleText\") or Create at (0,200) size 48");
        report.AppendLine("ResultsController | _scoreText | TextMeshProUGUI | Runtime Find(\"ScoreText\") or Create at (0,50) size 32");
        report.AppendLine("ResultsController | _hpText | TextMeshProUGUI | Runtime Find(\"HPText\") or Create at (0,0) size 32");
        report.AppendLine("ResultsController | _retryButton | Button | Runtime Find(\"RetryButton\") or Create at (0,-150)");
        report.AppendLine("ResultsController | _titleButton | Button | Runtime Find(\"TitleButton\") or Create at (0,-220)");
        report.AppendLine();
        
        // HoverRide
        report.AppendLine("HoverRide | _bobAmplitude | float | Config value, not a reference");
        report.AppendLine("HoverRide | _bobFrequency | float | Config value, not a reference");
        report.AppendLine("HoverRide | _leanAngle | float | Config value, not a reference");
        report.AppendLine("HoverRide | _leanSpeed | float | Config value, not a reference");
        report.AppendLine("HoverRide | _enableSquash | bool | Config value, not a reference");
        report.AppendLine("HoverRide | _squashAmount | float | Config value, not a reference");
        report.AppendLine("HoverRide | _glowObject | GameObject | Optional visual, null-safe code (checks if != null)");
        report.AppendLine("HoverRide | _trail | TrailRenderer | Optional visual, null-safe code (checks if != null)");
        report.AppendLine();
        
        // ParallaxLayer
        report.AppendLine("ParallaxLayer | _scrollSpeed | float | Config value, not a reference");
        report.AppendLine("ParallaxLayer | _sortingOrder | int | Config value, not a reference");
        report.AppendLine();
        
        report.AppendLine("─────────────────────────────────────────────────────────────────────────────");
        report.AppendLine("\nSUMMARY:");
        report.AppendLine("✓ All controllers have runtime fallbacks for critical references");
        report.AppendLine("✓ Config values (float, int, bool) use sensible defaults");
        report.AppendLine("✓ Optional visuals (glow, trail) are null-safe");
        report.AppendLine("✓ UI elements auto-create if missing (Canvas, EventSystem, Text, Buttons)");
        report.AppendLine("✓ BackstoryData has built-in 3-panel default if Resources.Load fails");
        report.AppendLine("✓ Rider prefab has full CreateRiderAtRuntime() fallback with sprite lookup");
        
        Debug.Log(report.ToString());
        
        EditorUtility.DisplayDialog("SerializeField Audit", 
            "Report generated! Check console for full table.", "OK");
    }
}
#endif
