using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NeonRecall.Game.Pattern;
using NeonRecall.Game.Input;
using NeonRecall.Game.Tiles;
using NeonRecall.UI;

namespace NeonRecall.Game.Modes
{
    public enum EncounterType
    {
        Gate,
        Platform,
        DroneEnemy,
        BossEnemy
    }
    
    [System.Serializable]
    public class EncounterData
    {
        public EncounterType encounterType;
        public string encounterName;
        public float encounterPosition; // X position where encounter triggers
        public int patternLength;
        public int enemyHP;
        public AbilityData[] abilities; // For combat encounters
    }
    
    [System.Serializable]
    public class AbilityData
    {
        public string abilityName;
        public int patternLength;
        public int damage;
    }
    
    /// <summary>
    /// Manages encounters in Adventure mode. Each encounter pauses scrolling,
    /// presents a pattern through PatternManager, and resumes based on success/failure.
    /// </summary>
    public class EncounterController : MonoBehaviour
    {
        [Header("Encounter Sequence")]
        [SerializeField] private List<EncounterData> _encounters = new List<EncounterData>();
        
        [Header("References")]
        [SerializeField] private PatternManager _patternManager;
        [SerializeField] private InputManager _inputManager;
        [SerializeField] private AdventureMode _adventureMode;
        [SerializeField] private AdventureHUD _adventureHUD;
        
        [Header("Player Stats")]
        [SerializeField] private int _playerMaxHP = 100;
        [SerializeField] private int _playerEnergy = 100;
        
        private int _currentEncounterIndex = 0;
        private int _playerCurrentHP;
        private int _currentEnemyHP;
        private EncounterData _currentEncounter;
        private AbilityData _selectedAbility;
        private bool _isInCombat = false;
        
        private void Awake()
        {
            if (_patternManager == null)
            {
                _patternManager = FindObjectOfType<PatternManager>();
            }
            
            if (_inputManager == null)
            {
                _inputManager = FindObjectOfType<InputManager>();
            }
            
            if (_adventureMode == null)
            {
                _adventureMode = FindObjectOfType<AdventureMode>();
            }
            
            _playerCurrentHP = _playerMaxHP;
        }
        
        private void OnEnable()
        {
            if (_patternManager != null)
            {
                _patternManager.OnRoundComplete += OnPatternCompleted;
                _patternManager.OnPatternFailed += OnPatternFailed;
            }
        }
        
        private void OnDisable()
        {
            if (_patternManager != null)
            {
                _patternManager.OnRoundComplete -= OnPatternCompleted;
                _patternManager.OnPatternFailed -= OnPatternFailed;
            }
        }
        
        public void StartNextEncounter()
        {
            if (_currentEncounterIndex >= _encounters.Count)
            {
                // All encounters complete - show victory
                ShowResults(true);
                return;
            }
            
            _currentEncounter = _encounters[_currentEncounterIndex];
            
            // Stop walking
            if (_adventureMode != null)
            {
                _adventureMode.StopWalking();
            }
            
            Debug.Log($"[EncounterController] Starting encounter: {_currentEncounter.encounterName}");
            
            // Initialize encounter based on type
            switch (_currentEncounter.encounterType)
            {
                case EncounterType.Gate:
                case EncounterType.Platform:
                    StartGateOrPlatformEncounter();
                    break;
                    
                case EncounterType.DroneEnemy:
                case EncounterType.BossEnemy:
                    StartCombatEncounter();
                    break;
            }
        }
        
        private void StartGateOrPlatformEncounter()
        {
            _isInCombat = false;
            
            // Show encounter UI
            if (_adventureHUD != null)
            {
                _adventureHUD.ShowEncounterStart(_currentEncounter.encounterName);
            }
            
            StartCoroutine(StartEncounterPattern(_currentEncounter.patternLength));
        }
        
        private void StartCombatEncounter()
        {
            _isInCombat = true;
            _currentEnemyHP = _currentEncounter.enemyHP;
            
            // Show combat UI
            if (_adventureHUD != null)
            {
                _adventureHUD.ShowCombatStart(_currentEncounter.encounterName, _currentEnemyHP, _currentEncounter.abilities);
            }
            
            // Wait for player to select ability
            // For now, auto-select first ability
            if (_currentEncounter.abilities != null && _currentEncounter.abilities.Length > 0)
            {
                SelectAbility(0);
            }
        }
        
        public void SelectAbility(int abilityIndex)
        {
            if (_currentEncounter.abilities == null || abilityIndex >= _currentEncounter.abilities.Length)
            {
                Debug.LogError($"[EncounterController] Invalid ability index: {abilityIndex}");
                return;
            }
            
            _selectedAbility = _currentEncounter.abilities[abilityIndex];
            Debug.Log($"[EncounterController] Selected ability: {_selectedAbility.abilityName}");
            
            // Start pattern for this ability
            StartCoroutine(StartEncounterPattern(_selectedAbility.patternLength));
        }
        
        private IEnumerator StartEncounterPattern(int patternLength)
        {
            yield return new WaitForSeconds(0.5f);
            
            // Generate and start pattern through PatternManager
            // We'll use a custom pattern of the specified length
            if (_patternManager != null)
            {
                // Clear existing pattern
                _patternManager.ResetPattern();
                
                // Register tiles (assuming they're already spawned)
                var tiles = FindObjectsOfType<TileController>();
                foreach (var tile in tiles)
                {
                    _patternManager.RegisterTile(tile);
                }
                
                // Start the round - PatternManager will generate pattern
                _patternManager.StartNewRound();
            }
        }
        
        private void OnPatternCompleted(int roundNumber)
        {
            Debug.Log($"[EncounterController] Pattern completed for encounter: {_currentEncounter.encounterName}");
            
            if (_isInCombat)
            {
                // Apply damage to enemy
                int damage = _selectedAbility != null ? _selectedAbility.damage : 10;
                _currentEnemyHP -= damage;
                
                if (_adventureHUD != null)
                {
                    _adventureHUD.UpdateEnemyHP(_currentEnemyHP);
                }
                
                Debug.Log($"[EncounterController] Dealt {damage} damage. Enemy HP: {_currentEnemyHP}");
                
                if (_currentEnemyHP <= 0)
                {
                    // Enemy defeated
                    StartCoroutine(CompleteEncounter());
                }
                else
                {
                    // Continue combat - enemy attacks or next turn
                    StartCoroutine(ContinueCombat());
                }
            }
            else
            {
                // Gate/Platform - complete immediately
                StartCoroutine(CompleteEncounter());
            }
        }
        
        private void OnPatternFailed()
        {
            Debug.Log($"[EncounterController] Pattern failed for encounter: {_currentEncounter.encounterName}");
            
            if (_isInCombat)
            {
                // Player takes damage
                int damage = 10; // Fixed damage for failed pattern
                _playerCurrentHP -= damage;
                
                if (_adventureHUD != null)
                {
                    _adventureHUD.UpdatePlayerHP(_playerCurrentHP, _playerMaxHP);
                }
                
                Debug.Log($"[EncounterController] Player took {damage} damage. HP: {_playerCurrentHP}/{_playerMaxHP}");
                
                if (_playerCurrentHP <= 0)
                {
                    // Player defeated
                    ShowResults(false);
                    return;
                }
                
                // Reset pattern and try again
                StartCoroutine(RetryPattern());
            }
            else
            {
                // Gate/Platform - must succeed, retry
                StartCoroutine(RetryPattern());
            }
        }
        
        private IEnumerator RetryPattern()
        {
            yield return new WaitForSeconds(1f);
            
            // Retry the same pattern
            int patternLength = _isInCombat ? _selectedAbility.patternLength : _currentEncounter.patternLength;
            StartCoroutine(StartEncounterPattern(patternLength));
        }
        
        private IEnumerator ContinueCombat()
        {
            yield return new WaitForSeconds(1f);
            
            // Show ability selection again
            if (_adventureHUD != null)
            {
                _adventureHUD.ShowAbilitySelection(_currentEncounter.abilities);
            }
            
            // For now, auto-select first ability
            if (_currentEncounter.abilities != null && _currentEncounter.abilities.Length > 0)
            {
                SelectAbility(0);
            }
        }
        
        private IEnumerator CompleteEncounter()
        {
            yield return new WaitForSeconds(1f);
            
            Debug.Log($"[EncounterController] Encounter complete: {_currentEncounter.encounterName}");
            
            if (_adventureHUD != null)
            {
                _adventureHUD.HideEncounter();
            }
            
            // Move to next encounter
            _currentEncounterIndex++;
            
            if (_currentEncounterIndex >= _encounters.Count)
            {
                // All encounters complete
                ShowResults(true);
            }
            else
            {
                // Resume walking to next encounter
                if (_adventureMode != null)
                {
                    _adventureMode.StartWalkingToNextEncounter();
                }
                
                // Start next encounter after walking for a bit
                yield return new WaitForSeconds(2f);
                StartNextEncounter();
            }
        }
        
        private void ShowResults(bool victory)
        {
            Debug.Log($"[EncounterController] Adventure complete! Victory: {victory}");
            
            if (_adventureHUD != null)
            {
                _adventureHUD.ShowResults(victory, Time.timeSinceLevelLoad, _playerCurrentHP, _playerMaxHP);
            }
        }
        
        public void SetupDefaultEncounters()
        {
            _encounters.Clear();
            
            // Gate encounter
            _encounters.Add(new EncounterData
            {
                encounterType = EncounterType.Gate,
                encounterName = "Security Gate",
                encounterPosition = 10f,
                patternLength = 4,
                enemyHP = 0,
                abilities = null
            });
            
            // Platform crossing
            _encounters.Add(new EncounterData
            {
                encounterType = EncounterType.Platform,
                encounterName = "Neon Bridge",
                encounterPosition = 20f,
                patternLength = 5,
                enemyHP = 0,
                abilities = null
            });
            
            // Drone fight
            _encounters.Add(new EncounterData
            {
                encounterType = EncounterType.DroneEnemy,
                encounterName = "Security Drone",
                encounterPosition = 30f,
                patternLength = 0, // Uses abilities
                enemyHP = 30,
                abilities = new AbilityData[]
                {
                    new AbilityData { abilityName = "Quick Strike", patternLength = 3, damage = 10 },
                    new AbilityData { abilityName = "Power Strike", patternLength = 5, damage = 25 }
                }
            });
            
            // Boss fight
            _encounters.Add(new EncounterData
            {
                encounterType = EncounterType.BossEnemy,
                encounterName = "Neon Sentinel",
                encounterPosition = 40f,
                patternLength = 0,
                enemyHP = 100,
                abilities = new AbilityData[]
                {
                    new AbilityData { abilityName = "Quick Strike", patternLength = 3, damage = 10 },
                    new AbilityData { abilityName = "Power Strike", patternLength = 6, damage = 30 },
                    new AbilityData { abilityName = "Burst Attack", patternLength = 8, damage = 45 }
                }
            });
            
            Debug.Log($"[EncounterController] Set up {_encounters.Count} default encounters");
        }
    }
}
