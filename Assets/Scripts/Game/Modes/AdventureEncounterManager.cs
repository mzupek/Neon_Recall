using UnityEngine;
using NeonRecall.Data;
using NeonRecall.Game.Pattern;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Adventure-specific encounter manager that configures puzzle from EncounterConfig
    /// without touching Classic/Arcade world progression.
    /// </summary>
    public class AdventureEncounterManager : MonoBehaviour
    {
        private PatternManager _patternManager;
        private EncounterConfig _currentConfig;
        
        private void Start()
        {
            LogTimestamp("[AdventureEncounterManager] Start");
            
            _patternManager = FindFirstObjectByType<PatternManager>();
            
            if (_patternManager == null)
            {
                Debug.LogError("[AdventureEncounterManager] PatternManager not found in Adventure_Puzzle scene!");
                ReturnToAdventureFlow(false);
                return;
            }
            
            // Get encounter config from GameFlowManager
            var flowManager = GameFlowManager.Instance;
            if (flowManager == null)
            {
                Debug.LogError("[AdventureEncounterManager] GameFlowManager not found!");
                ReturnToAdventureFlow(false);
                return;
            }
            
            var encounter = flowManager.GetCurrentEncounter();
            if (encounter != null && encounter.encounterConfig != null)
            {
                _currentConfig = encounter.encounterConfig;
                ConfigurePuzzle();
            }
            else
            {
                Debug.LogWarning("[AdventureEncounterManager] No encounter config, using defaults");
                _currentConfig = UnityEngine.ScriptableObject.CreateInstance<EncounterConfig>();
                _currentConfig.sequenceLength = 4;
                _currentConfig.enemyHP = 30;
                _currentConfig.difficulty = 1;
                ConfigurePuzzle();
            }
        }
        
        private void ConfigurePuzzle()
        {
            LogTimestamp($"[AdventureEncounterManager] Configuring puzzle: length={_currentConfig.sequenceLength}, HP={_currentConfig.enemyHP}");
            
            // Configure PatternManager for Adventure mode without affecting Classic
            // This keeps Classic progression intact
            
            // Listen for puzzle completion
            // Note: Would need to add event to PatternManager or poll for completion
            StartCoroutine(MonitorPuzzleCompletion());
        }
        
        private System.Collections.IEnumerator MonitorPuzzleCompletion()
        {
            // Poll for puzzle completion (simplified for MVP)
            // In production, PatternManager should fire completion events
            
            float timeout = 300f; // 5 minute timeout
            float elapsed = 0f;
            
            while (elapsed < timeout)
            {
                yield return new WaitForSeconds(1f);
                elapsed += 1f;
                
                // Check if puzzle is complete (placeholder logic)
                // Would need actual completion detection from PatternManager
            }
            
            // Timeout or completion
            LogTimestamp("[AdventureEncounterManager] Puzzle session ended (timeout/completion)");
        }
        
        private void ReturnToAdventureFlow(bool success)
        {
            LogTimestamp($"[AdventureEncounterManager] Returning to Adventure flow, success={success}");
            
            var flowManager = GameFlowManager.Instance;
            if (flowManager != null)
            {
                int damageDealt = success ? _currentConfig.enemyHP : 0;
                flowManager.CompleteEncounter(success, damageDealt);
            }
        }
        
        private void LogTimestamp(string message)
        {
            Debug.Log($"[{System.DateTime.Now:HH:mm:ss.fff}] {message}");
        }
        
        // Public method that can be called by PatternManager or UI
        public void OnPuzzleComplete(bool success)
        {
            ReturnToAdventureFlow(success);
        }
    }
}
