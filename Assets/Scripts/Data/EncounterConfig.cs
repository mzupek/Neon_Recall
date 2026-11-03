using UnityEngine;

namespace NeonRecall.Data
{
    /// <summary>
    /// Configuration for an Adventure mode encounter (gate, drone, boss, etc.).
    /// Drives enemy identity, HP, pattern difficulty, and visual theming.
    /// </summary>
    [CreateAssetMenu(fileName = "EncounterConfig", menuName = "Neon Recall/Encounter Config")]
    public class EncounterConfig : ScriptableObject
    {
        [Header("Identity")]
        public string enemyId = "gate_drone";
        public string displayName = "Security Gate";
        
        [Header("Stats")]
        [Tooltip("Enemy HP (0 for non-combat encounters like gates)")]
        public int enemyHP = 0;
        
        [Header("Pattern Difficulty")]
        [Tooltip("Sequence length for gate/platform, or rounds for combat")]
        public int sequenceLength = 4;
        
        [Tooltip("Number of rounds for combat encounters (gates are 1 round)")]
        public int rounds = 1;

        public int difficulty = 1;
        public bool partialCreditEnabled = false;
        
        [Header("Visual Theme")]
        [Tooltip("Board tint color for this encounter")]
        public Color boardTintColor = new Color(0, 1, 1, 1); // Cyan default
        
        [Tooltip("Enemy character tint (used for placeholder sprites)")]
        public Color enemyTintColor = new Color(0.2f, 0.8f, 1f, 1); // Light cyan
        
        [Header("References")]
        [Tooltip("Character data for the enemy (loaded at runtime if null)")]
        public CharacterData enemyCharacter;
        
        /// <summary>
        /// Load or create enemy character data at runtime.
        /// </summary>
        public void EnsureCharacterData()
        {
            if (enemyCharacter == null)
            {
                // Try to load from Resources
                enemyCharacter = Resources.Load<CharacterData>($"Characters/{enemyId}");
                
                if (enemyCharacter == null)
                {
                    Debug.LogWarning($"[EncounterConfig] Character data not found for {enemyId}, creating runtime instance");
                    
                    // Create runtime instance
                    enemyCharacter = ScriptableObject.CreateInstance<CharacterData>();
                    enemyCharacter.characterId = enemyId;
                    enemyCharacter.displayName = displayName;
                    enemyCharacter.tintColor = enemyTintColor;
                    enemyCharacter.poseKeys = new System.Collections.Generic.List<string> 
                    { 
                        "ready", "success", "hurt", "win", "defeat" 
                    };
                }
            }
            
            // Load poses
            if (enemyCharacter != null)
            {
                enemyCharacter.LoadPoses();
            }
        }
    }
}
