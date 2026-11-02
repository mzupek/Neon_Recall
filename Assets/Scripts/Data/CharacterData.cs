using UnityEngine;
using System.Collections.Generic;

namespace NeonRecall.Data
{
    [CreateAssetMenu(fileName = "CharacterData", menuName = "Neon Recall/Character Data")]
    public class CharacterData : ScriptableObject
    {
        public string characterId;
        public string displayName;
        public Dictionary<string, Sprite> poseSprites = new Dictionary<string, Sprite>();
        
        // Serialized version for Inspector
        public List<PoseEntry> poses = new List<PoseEntry>();
        
        private void OnEnable()
        {
            // Build dictionary from list
            poseSprites.Clear();
            foreach (var entry in poses)
            {
                if (!string.IsNullOrEmpty(entry.poseId) && entry.sprite != null)
                {
                    poseSprites[entry.poseId] = entry.sprite;
                }
            }
        }
        
        public Sprite GetPose(string poseId)
        {
            if (poseSprites.TryGetValue(poseId, out Sprite sprite))
            {
                return sprite;
            }
            
            // Try to load from Resources as fallback
            string resourcePath = $"Characters/{characterId}/{poseId}";
            sprite = Resources.Load<Sprite>(resourcePath);
            
            if (sprite != null)
            {
                poseSprites[poseId] = sprite;
            }
            
            return sprite;
        }
    }
    
    [System.Serializable]
    public class PoseEntry
    {
        public string poseId;
        public Sprite sprite;
    }
}
