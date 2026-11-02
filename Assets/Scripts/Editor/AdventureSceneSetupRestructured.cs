using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.IO;
using System.Collections.Generic;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Fully automated setup for restructured Adventure mode with parallax scrolling,
    /// position-based encounters, and walk-to-puzzle flow. Run via menu:
    /// Neon Recall → Setup Adventure Scene (Restructured)
    /// </summary>
    public static class AdventureSceneSetupRestructured
    {
        private const float GROUND_Y = -2f; // 20-25% from bottom for orthographic size 5
        
        [MenuItem("Neon Recall/Setup Adventure Scene (Restructured)")]
        public static void SetupAdventureScene()
        {
            Debug.Log("[AdventureSetup] Starting restructured Adventure scene setup...");
            
            // Open scene
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/Adventure_Proto.unity", OpenSceneMode.Single);
            
            // Configure background sprite import settings
            ConfigureBackgroundSprites();
            
            // Set up camera for landscape side-scroller
            SetupCamera();
            
            // Create parallax background system
            CreateParallaxBackgrounds();
            
            // Set up game controller with restructured components
            SetupGameController();
            
            // Create interaction points
            CreateInteractionPoints();
            
            // Set up two-view system (walk + puzzle)
            SetupDualViewSystem();
            
            // Set up HUD
            SetupAdventureHUD();
            
            // Save
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            
            Debug.Log("[AdventureSetup] Restructured Adventure scene setup complete!");
        }
        
        private static void ConfigureBackgroundSprites()
        {
            Debug.Log("[AdventureSetup] Configuring background sprite import settings...");
            
            string[] backgrounds = new string[]
            {
                "Assets/Art/Backgrounds/Themes/bg_far_sky.png",
                "Assets/Art/Backgrounds/Themes/bg_mid_city.png",
                "Assets/Art/Backgrounds/Themes/bg_near_ground.png",
                "Assets/Art/Backgrounds/Themes/bg_foreground.png"
            };
            
            foreach (string path in backgrounds)
            {
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[AdventureSetup] Background not found: {path}");
                    continue;
                }
                
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                
                // Configure for sprite with proper settings
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f; // Sensible default
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Repeat; // Seamless tiling
                importer.textureCompression = TextureImporterCompression.Uncompressed; // No artifacts
                importer.mipmapEnabled = false;
                
                importer.SaveAndReimport();
                Debug.Log($"[AdventureSetup] Configured sprite: {Path.GetFileName(path)}");
            }
            
            AssetDatabase.Refresh();
        }
        
        private static void SetupCamera()
        {
            Camera mainCam = Camera.main;
            if (mainCam == null) return;
            
            mainCam.orthographic = true;
            mainCam.orthographicSize = 5f; // Landscape view
            mainCam.transform.position = new Vector3(0f, 0f, -10f);
            mainCam.backgroundColor = new Color(0.02f, 0.02f, 0.05f); // Dark neon sky
            
            Debug.Log("[AdventureSetup] Camera configured for landscape side-scroller");
        }
        
        private static void CreateParallaxBackgrounds()
        {
            Debug.Log("[AdventureSetup] Creating parallax background system...");
            
            // Create parent container
            GameObject bgContainer = GameObject.Find("ParallaxBackgrounds");
            if (bgContainer == null)
            {
                bgContainer = new GameObject("ParallaxBackgrounds");
            }
            bgContainer.transform.position = Vector3.zero;
            
            // Layer configurations: (path, scroll speed, z-depth, width)
            (string, float, float, float)[] layers = new (string, float, float, float)[]
            {
                ("Assets/Art/Backgrounds/Themes/bg_far_sky.png", 0.1f, 10f, 27.32f), // 2732 pixels / 100 PPU
                ("Assets/Art/Backgrounds/Themes/bg_mid_city.png", 0.3f, 5f, 40.96f), // 4096 pixels / 100 PPU
                ("Assets/Art/Backgrounds/Themes/bg_near_ground.png", 0.6f, 2f, 40.96f),
                ("Assets/Art/Backgrounds/Themes/bg_foreground.png", 0.9f, -2f, 40.96f)
            };
            
            foreach (var (path, scrollSpeed, zDepth, width) in layers)
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null)
                {
                    Debug.LogWarning($"[AdventureSetup] Could not load sprite: {path}");
                    continue;
                }
                
                string layerName = Path.GetFileNameWithoutExtension(path);
                
                // Create 3 tiled copies for seamless coverage
                for (int i = -1; i <= 1; i++)
                {
                    string tileName = $"{layerName}_Tile{i}";
                    GameObject layerObj = GameObject.Find(tileName);
                    
                    if (layerObj == null)
                    {
                        layerObj = new GameObject(tileName);
                    }
                    
                    layerObj.transform.SetParent(bgContainer.transform);
                    
                    // Position based on layer type and tile index
                    float yPos = layerName.Contains("ground") ? GROUND_Y : 0f;
                    if (layerName.Contains("foreground"))
                    {
                        yPos = 3f; // Position cables near top
                    }
                    
                    float xPos = i * width;
                    layerObj.transform.position = new Vector3(xPos, yPos, zDepth);
                    
                    // Add sprite renderer
                    SpriteRenderer sr = layerObj.GetComponent<SpriteRenderer>();
                    if (sr == null)
                    {
                        sr = layerObj.AddComponent<SpriteRenderer>();
                    }
                    sr.sprite = sprite;
                    sr.sortingOrder = -(int)(zDepth * 10);
                    
                    // Only add parallax to center tile
                    if (i == 0)
                    {
                        var parallax = layerObj.GetComponent<Game.Modes.ParallaxLayer>();
                        if (parallax == null)
                        {
                            parallax = layerObj.AddComponent<Game.Modes.ParallaxLayer>();
                        }
                        
                        SerializedObject parallaxSO = new SerializedObject(parallax);
                        parallaxSO.FindProperty("_scrollSpeed").floatValue = scrollSpeed;
                        parallaxSO.FindProperty("_layerWidth").floatValue = width;
                        parallaxSO.ApplyModifiedProperties();
                    }
                }
                
                Debug.Log($"[AdventureSetup] Created tiled parallax layer: {layerName} (speed: {scrollSpeed}, width: {width})");
            }
        }
        
        private static void SetupGameController()
        {
            Debug.Log("[AdventureSetup] Setting up game controller...");
            
            GameObject controllerObj = GameObject.Find("GameController");
            if (controllerObj == null)
            {
                controllerObj = new GameObject("GameController");
            }
            
            // Remove old components if they exist
            var oldMode = controllerObj.GetComponent<Game.Modes.AdventureMode>();
            if (oldMode != null)
            {
                Object.DestroyImmediate(oldMode);
            }
            
            var oldStarter = controllerObj.GetComponent<Game.Modes.AdventureStarter>();
            if (oldStarter != null)
            {
                Object.DestroyImmediate(oldStarter);
            }
            
            // Add restructured components
            var adventureMode = controllerObj.GetComponent<Game.Modes.AdventureModeRestructured>();
            if (adventureMode == null)
            {
                adventureMode = controllerObj.AddComponent<Game.Modes.AdventureModeRestructured>();
            }
            
            var encounterController = controllerObj.GetComponent<Game.Modes.EncounterController>();
            if (encounterController == null)
            {
                encounterController = controllerObj.AddComponent<Game.Modes.EncounterController>();
            }
            
            var patternManager = controllerObj.GetComponent<Game.Pattern.PatternManager>();
            if (patternManager == null)
            {
                patternManager = controllerObj.AddComponent<Game.Pattern.PatternManager>();
            }
            
            var inputManager = controllerObj.GetComponent<Game.Input.InputManager>();
            if (inputManager == null)
            {
                inputManager = controllerObj.AddComponent<Game.Input.InputManager>();
            }
            
            var sequencePlayer = controllerObj.GetComponent<Game.Pattern.SequencePlayer>();
            if (sequencePlayer == null)
            {
                sequencePlayer = controllerObj.AddComponent<Game.Pattern.SequencePlayer>();
            }
            
            var visualsController = controllerObj.GetComponent<Game.Visuals.BoardVisualsController>();
            if (visualsController == null)
            {
                visualsController = controllerObj.AddComponent<Game.Visuals.BoardVisualsController>();
            }
            
            // Load hero prefab
            GameObject heroPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Hero/Hacker_Hero_Rig.prefab");
            
            // Wire up AdventureMode
            SerializedObject adventureSO = new SerializedObject(adventureMode);
            adventureSO.FindProperty("_heroPrefab").objectReferenceValue = heroPrefab;
            adventureSO.FindProperty("_walkSpeed").floatValue = 2f;
            adventureSO.FindProperty("_groundY").floatValue = GROUND_Y;
            adventureSO.FindProperty("_mainCamera").objectReferenceValue = Camera.main;
            adventureSO.FindProperty("_cameraFollowSpeed").floatValue = 3f;
            adventureSO.FindProperty("_interactionDistance").floatValue = 0.5f;
            adventureSO.FindProperty("_encounterController").objectReferenceValue = encounterController;
            adventureSO.FindProperty("_patternManager").objectReferenceValue = patternManager;
            adventureSO.ApplyModifiedProperties();
            
            // Wire up EncounterController
            SerializedObject encounterSO = new SerializedObject(encounterController);
            encounterSO.FindProperty("_patternManager").objectReferenceValue = patternManager;
            encounterSO.FindProperty("_inputManager").objectReferenceValue = inputManager;
            encounterSO.FindProperty("_playerMaxHP").intValue = 100;
            encounterSO.FindProperty("_playerEnergy").intValue = 100;
            encounterSO.ApplyModifiedProperties();
            
            // Wire up PatternManager
            SerializedObject patternSO = new SerializedObject(patternManager);
            patternSO.FindProperty("_sequencePlayer").objectReferenceValue = sequencePlayer;
            patternSO.FindProperty("_inputManager").objectReferenceValue = inputManager;
            patternSO.FindProperty("_visualsController").objectReferenceValue = visualsController;
            patternSO.FindProperty("_initialPatternLength").intValue = 3;
            patternSO.FindProperty("_patternLengthIncrement").intValue = 1;
            patternSO.ApplyModifiedProperties();
            
            Debug.Log("[AdventureSetup] Game controller configured");
        }
        
        private static void CreateInteractionPoints()
        {
            Debug.Log("[AdventureSetup] Creating interaction points...");
            
            GameObject pointsContainer = GameObject.Find("InteractionPoints");
            if (pointsContainer == null)
            {
                pointsContainer = new GameObject("InteractionPoints");
            }
            
            // Clear existing points
            while (pointsContainer.transform.childCount > 0)
            {
                GameObject.DestroyImmediate(pointsContainer.transform.GetChild(0).gameObject);
            }
            
            // Create 4 interaction points
            var points = new List<Game.Modes.InteractionPoint>();
            
            // Gate at x=10
            points.Add(CreateInteractionPoint(pointsContainer.transform, "Gate_1", 
                Game.Modes.EncounterType.Gate, 10f, "Security Gate", "Gate locked", 4, 0, null));
            
            // Platform at x=20
            points.Add(CreateInteractionPoint(pointsContainer.transform, "Platform_1", 
                Game.Modes.EncounterType.Platform, 20f, "Neon Bridge", "Cross the bridge", 5, 0, null));
            
            // Drone at x=30
            var droneAbilities = new Game.Modes.AbilityData[]
            {
                new Game.Modes.AbilityData { abilityName = "Quick Strike", patternLength = 3, damage = 10 },
                new Game.Modes.AbilityData { abilityName = "Power Strike", patternLength = 5, damage = 25 }
            };
            points.Add(CreateInteractionPoint(pointsContainer.transform, "Drone_1", 
                Game.Modes.EncounterType.DroneEnemy, 30f, "Security Drone", "Drone engaged", 0, 30, droneAbilities));
            
            // Boss at x=45
            var bossAbilities = new Game.Modes.AbilityData[]
            {
                new Game.Modes.AbilityData { abilityName = "Quick Strike", patternLength = 3, damage = 10 },
                new Game.Modes.AbilityData { abilityName = "Power Strike", patternLength = 6, damage = 30 },
                new Game.Modes.AbilityData { abilityName = "Burst Attack", patternLength = 8, damage = 45 }
            };
            points.Add(CreateInteractionPoint(pointsContainer.transform, "Boss_1", 
                Game.Modes.EncounterType.BossEnemy, 45f, "Neon Sentinel", "Boss fight!", 0, 100, bossAbilities));
            
            // Wire points to AdventureMode
            var adventureMode = GameObject.Find("GameController")?.GetComponent<Game.Modes.AdventureModeRestructured>();
            if (adventureMode != null)
            {
                SerializedObject adventureSO = new SerializedObject(adventureMode);
                SerializedProperty pointsProp = adventureSO.FindProperty("_interactionPoints");
                pointsProp.ClearArray();
                
                for (int i = 0; i < points.Count; i++)
                {
                    pointsProp.InsertArrayElementAtIndex(i);
                    pointsProp.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
                }
                
                adventureSO.ApplyModifiedProperties();
            }
            
            Debug.Log($"[AdventureSetup] Created {points.Count} interaction points");
        }
        
        private static Game.Modes.InteractionPoint CreateInteractionPoint(Transform parent, string name, 
            Game.Modes.EncounterType type, float xPos, string encounterName, string prompt, 
            int patternLength, int enemyHP, Game.Modes.AbilityData[] abilities)
        {
            GameObject pointObj = new GameObject(name);
            pointObj.transform.SetParent(parent);
            pointObj.transform.position = new Vector3(xPos, GROUND_Y, 0f);
            
            var point = pointObj.AddComponent<Game.Modes.InteractionPoint>();
            
            SerializedObject pointSO = new SerializedObject(point);
            pointSO.FindProperty("_encounterType").enumValueIndex = (int)type;
            pointSO.FindProperty("_encounterName").stringValue = encounterName;
            pointSO.FindProperty("_promptText").stringValue = prompt;
            pointSO.FindProperty("_patternLength").intValue = patternLength;
            pointSO.FindProperty("_enemyHP").intValue = enemyHP;
            
            // Set abilities if combat
            if (abilities != null && abilities.Length > 0)
            {
                SerializedProperty abilitiesProp = pointSO.FindProperty("_abilities");
                abilitiesProp.arraySize = abilities.Length;
                
                for (int i = 0; i < abilities.Length; i++)
                {
                    SerializedProperty abilityProp = abilitiesProp.GetArrayElementAtIndex(i);
                    abilityProp.FindPropertyRelative("abilityName").stringValue = abilities[i].abilityName;
                    abilityProp.FindPropertyRelative("patternLength").intValue = abilities[i].patternLength;
                    abilityProp.FindPropertyRelative("damage").intValue = abilities[i].damage;
                }
            }
            
            pointSO.ApplyModifiedProperties();
            
            return point;
        }
        
        private static void SetupDualViewSystem()
        {
            Debug.Log("[AdventureSetup] Setting up dual-view system (walk + puzzle)...");
            
            // Find or create Canvas
            Canvas canvas = GameObject.FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasObj = new GameObject("Canvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
                canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            }
            
            // Create Walk View Group (hero, backgrounds visible)
            GameObject walkView = new GameObject("WalkView");
            walkView.transform.SetParent(canvas.transform, false);
            CanvasGroup walkGroup = walkView.AddComponent<CanvasGroup>();
            walkGroup.alpha = 1f;
            walkGroup.blocksRaycasts = true;
            
            // Create Puzzle View Group (tile grid, full screen)
            GameObject puzzleView = new GameObject("PuzzleView");
            puzzleView.transform.SetParent(canvas.transform, false);
            CanvasGroup puzzleGroup = puzzleView.AddComponent<CanvasGroup>();
            puzzleGroup.alpha = 0f;
            puzzleGroup.blocksRaycasts = false;
            
            RectTransform puzzleRect = puzzleView.GetComponent<RectTransform>();
            if (puzzleRect != null)
            {
                puzzleRect.anchorMin = Vector2.zero;
                puzzleRect.anchorMax = Vector2.one;
                puzzleRect.sizeDelta = Vector2.zero;
                puzzleRect.anchoredPosition = Vector2.zero;
            }
            
            // Wire to AdventureMode
            var adventureMode = GameObject.Find("GameController")?.GetComponent<Game.Modes.AdventureModeRestructured>();
            if (adventureMode != null)
            {
                SerializedObject adventureSO = new SerializedObject(adventureMode);
                adventureSO.FindProperty("_walkViewGroup").objectReferenceValue = walkGroup;
                adventureSO.FindProperty("_puzzleViewGroup").objectReferenceValue = puzzleGroup;
                adventureSO.FindProperty("_puzzleCanvas").objectReferenceValue = canvas;
                adventureSO.ApplyModifiedProperties();
            }
            
            // Set up BoardSpawner under puzzle view
            GameObject boardSpawner = GameObject.Find("BoardSpawner");
            if (boardSpawner == null)
            {
                boardSpawner = new GameObject("BoardSpawner");
            }
            boardSpawner.transform.SetParent(puzzleView.transform, false);
            boardSpawner.transform.localPosition = Vector3.zero;
            
            var spawner = boardSpawner.GetComponent<Game.Board.BoardSpawner>();
            if (spawner == null)
            {
                spawner = boardSpawner.AddComponent<Game.Board.BoardSpawner>();
            }
            
            // Try to find tile prefab
            string[] tilePrefabGUIDs = AssetDatabase.FindAssets("t:Prefab Tile");
            if (tilePrefabGUIDs.Length > 0)
            {
                string tilePath = AssetDatabase.GUIDToAssetPath(tilePrefabGUIDs[0]);
                GameObject tilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(tilePath);
                
                if (tilePrefab != null)
                {
                    SerializedObject spawnerSO = new SerializedObject(spawner);
                    spawnerSO.FindProperty("_tilePrefab").objectReferenceValue = tilePrefab;
                    spawnerSO.ApplyModifiedProperties();
                }
            }
            
            // Wire to AdventureMode
            if (adventureMode != null)
            {
                SerializedObject adventureSO = new SerializedObject(adventureMode);
                adventureSO.FindProperty("_boardSpawner").objectReferenceValue = spawner;
                adventureSO.ApplyModifiedProperties();
            }
            
            Debug.Log("[AdventureSetup] Dual-view system configured");
        }
        
        private static void SetupAdventureHUD()
        {
            Debug.Log("[AdventureSetup] Setting up Adventure HUD...");
            
            Canvas canvas = GameObject.FindObjectOfType<Canvas>();
            if (canvas == null) return;
            
            GameObject hudObj = GameObject.Find("AdventureHUD");
            if (hudObj == null)
            {
                hudObj = new GameObject("AdventureHUD");
                hudObj.transform.SetParent(canvas.transform, false);
            }
            
            var hud = hudObj.GetComponent<UI.AdventureHUD>();
            if (hud == null)
            {
                hud = hudObj.AddComponent<UI.AdventureHUD>();
            }
            
            // Wire to EncounterController
            var encounterController = GameObject.Find("GameController")?.GetComponent<Game.Modes.EncounterController>();
            if (encounterController != null)
            {
                SerializedObject encounterSO = new SerializedObject(encounterController);
                encounterSO.FindProperty("_adventureHUD").objectReferenceValue = hud;
                encounterSO.ApplyModifiedProperties();
            }
            
            Debug.Log("[AdventureSetup] HUD configured");
        }
    }
}
