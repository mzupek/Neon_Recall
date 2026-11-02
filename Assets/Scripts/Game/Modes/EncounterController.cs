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
        // Event fired when encounter completes (success or failure)
        public event System.Action<bool> OnEncounterComplete;
        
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
        private int _playerCurrentEnergy;
        private int _currentEnemyHP;
        private EncounterData _currentEncounter;
        private AbilityData _selectedAbility;
        private bool _isInCombat = false;
        private InteractionPoint _currentInteractionPoint;
        private List<int> _playerInputSequence = new List<int>();
        private int _correctInputCount = 0;
        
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
            _playerCurrentEnergy = _playerEnergy;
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
            Debug.Log($"[EncounterController] Pattern completed for encounter: {(_currentEncounter != null ? _currentEncounter.encounterName : _currentInteractionPoint?.EncounterName ?? "Unknown")}");
            
            if (_isInCombat)
            {
                // Apply damage to enemy (full damage on perfect completion)
                int damage = _selectedAbility != null ? _selectedAbility.damage : 10;
                
                // Drain energy
                int energyCost = _selectedAbility != null ? Mathf.CeilToInt(_selectedAbility.patternLength * 2f) : 5;
                _playerCurrentEnergy = Mathf.Max(0, _playerCurrentEnergy - energyCost);
                
                if (_adventureHUD != null)
                {
                    _adventureHUD.UpdateEnergy(_playerCurrentEnergy, _playerEnergy);
                }
                
                _currentEnemyHP -= damage;
                
                if (_adventureHUD != null)
                {
                    _adventureHUD.UpdateEnemyHP(_currentEnemyHP);
                }
                
                Debug.Log($"[EncounterController] Dealt {damage} damage. Enemy HP: {_currentEnemyHP}, Energy: {_playerCurrentEnergy}/{_playerEnergy}");
                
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
            Debug.Log($"[EncounterController] Pattern failed for encounter: {(_currentEncounter != null ? _currentEncounter.encounterName : _currentInteractionPoint?.EncounterName ?? "Unknown")}");
            
            if (_isInCombat)
            {
                // PARTIAL CREDIT: Calculate damage based on correct inputs before failure
                int damage = 0;
                if (_selectedAbility != null && _correctInputCount > 0)
                {
                    float completionRatio = (float)_correctInputCount / _selectedAbility.patternLength;
                    damage = Mathf.RoundToInt(_selectedAbility.damage * completionRatio);
                    Debug.Log($"[EncounterController] Partial credit: {_correctInputCount}/{_selectedAbility.patternLength} correct = {damage} damage (full: {_selectedAbility.damage})");
                }
                
                // Still drain energy even on failure
                int energyCost = _selectedAbility != null ? Mathf.CeilToInt(_selectedAbility.patternLength * 2f) : 5;
                _playerCurrentEnergy = Mathf.Max(0, _playerCurrentEnergy - energyCost);
                
                if (_adventureHUD != null)
                {
                    _adventureHUD.UpdateEnergy(_playerCurrentEnergy, _playerEnergy);
                }
                
                // Apply partial damage if any
                if (damage > 0)
                {
                    _currentEnemyHP -= damage;
                    
                    if (_adventureHUD != null)
                    {
                        _adventureHUD.UpdateEnemyHP(_currentEnemyHP);
                    }
                }
                
                // Player takes counter damage for failed attack
                int counterDamage = 10;
                _playerCurrentHP -= counterDamage;
                
                if (_adventureHUD != null)
                {
                    _adventureHUD.UpdatePlayerHP(_playerCurrentHP, _playerMaxHP);
                }
                
                Debug.Log($"[EncounterController] Player took {counterDamage} counter damage. HP: {_playerCurrentHP}/{_playerMaxHP}, Energy: {_playerCurrentEnergy}/{_playerEnergy}");
                
                if (_playerCurrentHP <= 0)
                {
                    // Player defeated
                    ShowResults(false);
                    return;
                }
                
                if (_currentEnemyHP <= 0)
                {
                    // Enemy defeated by partial damage
                    StartCoroutine(CompleteEncounter());
                    return;
                }
                
                // Continue combat
                StartCoroutine(ContinueCombat());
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
            
            string encounterName = _currentEncounter != null ? _currentEncounter.encounterName : 
                                  (_currentInteractionPoint != null ? _currentInteractionPoint.EncounterName : "Unknown");
            Debug.Log($"[EncounterController] Encounter complete: {encounterName}");
            
            if (_adventureHUD != null)
            {
                _adventureHUD.HideEncounter();
            }
            
            // Notify AdventureModeRestructured that encounter is complete
            Debug.Log("[EncounterController] Firing OnEncounterComplete event");
            OnEncounterComplete?.Invoke(true); // true = success
            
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
        
        /// <summary>
        /// Start encounter from an InteractionPoint.
        /// </summary>
        /// <summary>
        /// Start pattern ONLY - called by AdventureModeRestructured after view transition.
        /// Does NOT handle view transitions or stopping/starting walking.
        /// </summary>
        public void StartPattern(InteractionPoint interactionPoint)
        {
            _currentInteractionPoint = interactionPoint;
            
            Debug.Log($"[EncounterController] StartPattern: {interactionPoint.EncounterName}");
            
            // Simple pattern - start immediately
            if (interactionPoint.EncounterType == EncounterType.Gate || interactionPoint.EncounterType == EncounterType.Platform)
            {
                _isInCombat = false;
                StartCoroutine(StartEncounterPattern(interactionPoint.PatternLength));
            }
            else
            {
                // Combat - show ability selection
                _isInCombat = true;
                _currentEnemyHP = interactionPoint.EnemyHP;
                
                if (_adventureHUD != null && interactionPoint.Abilities != null && interactionPoint.Abilities.Length > 0)
                {
                    _adventureHUD.ShowCombatStart(interactionPoint.EncounterName, _currentEnemyHP, interactionPoint.Abilities);
                }
            }
        }
        
        public void StartEncounter(InteractionPoint interactionPoint)
        {
            _currentInteractionPoint = interactionPoint;
            
            // Stop walking
            var adventureMode = FindObjectOfType<AdventureModeRestructured>();
            if (adventureMode != null)
            {
                adventureMode.StopWalking();
            }
            
            Debug.Log($"[EncounterController] Starting encounter: {interactionPoint.EncounterName}");
            
            // Initialize based on type
            switch (interactionPoint.EncounterType)
            {
                case EncounterType.Gate:
                case EncounterType.Platform:
                    StartGateOrPlatformFromPoint(interactionPoint);
                    break;
                    
                case EncounterType.DroneEnemy:
                case EncounterType.BossEnemy:
                    StartCombatFromPoint(interactionPoint);
                    break;
            }
        }
        
        private void StartGateOrPlatformFromPoint(InteractionPoint point)
        {
            _isInCombat = false;
            
            // Show encounter UI
            if (_adventureHUD != null)
            {
                _adventureHUD.ShowEncounterStart(point.EncounterName);
            }
            
            StartCoroutine(StartEncounterPattern(point.PatternLength));
        }
        
        private void StartCombatFromPoint(InteractionPoint point)
        {
            _isInCombat = true;
            _currentEnemyHP = point.EnemyHP;
            
            // Show combat UI
            if (_adventureHUD != null)
            {
                _adventureHUD.ShowCombatStart(point.EncounterName, _currentEnemyHP, point.Abilities);
            }
            
            // Initialize energy
            if (_adventureHUD != null)
            {
                _adventureHUD.UpdateEnergy(_playerCurrentEnergy, _playerEnergy);
            }
        }
        
        /// <summary>
        /// Track correct inputs for partial credit calculation.
        /// Should be called by PatternManager when a tile is correctly tapped.
        /// </summary>
        public void OnCorrectInput(int inputIndex)
        {
            _correctInputCount = inputIndex + 1;
        }
        
        /// <summary>
        /// Reset input tracking when starting a new pattern.
        /// </summary>
        public void ResetInputTracking()
        {
            _correctInputCount = 0;
            _playerInputSequence.Clear();
        }
    }
}

