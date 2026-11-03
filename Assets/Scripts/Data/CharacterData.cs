using UnityEngine;
using System.Collections.Generic;

namespace NeonRecall.Data
{
    /// <summary>
    /// Character data with pose sprites and metadata for Adventure mode battles.
    /// Poses loaded at runtime from Assets/Art/Characters/<characterId>/<characterId>_<pose>.png
    /// or Assets/Art/Characters/Hero/Poses/<poseKey>.png for hero.
    /// </summary>
    [CreateAssetMenu(fileName = "CharacterData", menuName = "Neon Recall/Character Data")]
    public class CharacterData : ScriptableObject
    {
        [Header("Identity")]
        public string characterId = "hero";
        public string displayName = "Hero";
        public Color tintColor = Color.white;
        
        [Header("Pose Keys")]
        [Tooltip("Standard pose keys: ready, success, hurt, win, defeat")]
        public List<string> poseKeys = new List<string> { "ready", "success", "hurt", "win", "defeat" };
        
        [Header("Runtime Poses (auto-populated)")]
        [Tooltip("Loaded at runtime - do not assign in Inspector")]
        public Dictionary<string, Sprite> poses = new Dictionary<string, Sprite>();
        
        /// <summary>
        /// Load all poses for this character at runtime.
        /// Hero: Assets/Art/Characters/Hero/Poses/<poseKey>.png
        /// Enemy: Assets/Art/Characters/Enemies/<characterId>/<characterId>_<pose>.png
        /// </summary>
        public void LoadPoses()
        {
            poses.Clear();
            
            bool isHero = characterId.ToLower() == "hero";
            
            foreach (string poseKey in poseKeys)
            {
                Sprite sprite = null;
                
                if (isHero)
                {
                    // Hero: Assets/Art/Characters/Hero/Poses/hero_<pose>.png
                    string heroPath = $"hero_{poseKey}";
                    sprite = Resources.Load<Sprite>(heroPath);
                    
#if UNITY_EDITOR
                    if (sprite == null)
                    {
                        // Try direct asset path
                        sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Characters/Hero/Poses/hero_{poseKey}.png");
                    }
#endif
                    
                    if (sprite != null)
                    {
                        poses[poseKey] = sprite;
                        Debug.Log($"[CharacterData] Loaded hero pose: {poseKey} from {heroPath}");
                    }
                    else
                    {
                        Debug.LogWarning($"[CharacterData] Hero pose not found: hero_{poseKey}.png");
                    }
                }
                else
                {
                    // Enemy: Assets/Art/Characters/Enemies/<id>/<id>_<pose>.png
                    string enemyPath = $"Enemies/{characterId}/{characterId}_{poseKey}";
                    sprite = Resources.Load<Sprite>(enemyPath);
                    
#if UNITY_EDITOR
                    if (sprite == null)
                    {
                        sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Characters/Enemies/{characterId}/{characterId}_{poseKey}.png");
                    }
#endif
                    
                    if (sprite != null)
                    {
                        poses[poseKey] = sprite;
                        Debug.Log($"[CharacterData] Loaded enemy pose: {characterId}_{poseKey}");
                    }
                    else
                    {
                        // Create placeholder silhouette
                        sprite = CreatePlaceholderSprite(poseKey);
                        poses[poseKey] = sprite;
                        Debug.LogWarning($"[CharacterData] Enemy sprite not found, using placeholder: {characterId}_{poseKey}");
                    }
                }
            }
            
            Debug.Log($"[CharacterData] Loaded {poses.Count} poses for {displayName} ({characterId})");
        }
        
        /// <summary>
        /// Get sprite for a pose, with fallback to "ready" if not found.
        /// </summary>
        public Sprite GetPose(string poseKey)
        {
            if (poses.ContainsKey(poseKey))
            {
                return poses[poseKey];
            }
            
            // Fallback to ready
            if (poses.ContainsKey("ready"))
            {
                return poses["ready"];
            }
            
            // Last resort: create placeholder
            return CreatePlaceholderSprite(poseKey);
        }
        
        /// <summary>
        /// Create a placeholder sprite (colored rectangle with character name).
        /// </summary>
        private Sprite CreatePlaceholderSprite(string poseKey)
        {
            int width = 256;
            int height = 384;
            Texture2D texture = new Texture2D(width, height);
            
            // Fill with tint color (darker for silhouette effect)
            Color silhouetteColor = tintColor * 0.3f;
            silhouetteColor.a = 1f;
            
            Color[] pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = silhouetteColor;
            }
            
            texture.SetPixels(pixels);
            texture.Apply();
            
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = $"{characterId}_{poseKey}_placeholder";
            
            return sprite;
        }
    }
}
