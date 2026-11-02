using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using NeonRecall.Game.Modes;

namespace NeonRecall.UI
{
    /// <summary>
    /// HUD for Adventure mode: player HP, energy, encounter info, ability buttons.
    /// </summary>
    public class AdventureHUD : MonoBehaviour
    {
        [Header("Player Stats")]
        [SerializeField] private Slider _playerHPBar;
        [SerializeField] private TextMeshProUGUI _playerHPText;
        [SerializeField] private Slider _energyBar;
        [SerializeField] private TextMeshProUGUI _energyText;
        
        [Header("Encounter Info")]
        [SerializeField] private GameObject _encounterPanel;
        [SerializeField] private TextMeshProUGUI _encounterNameText;
        [SerializeField] private TextMeshProUGUI _encounterStatusText;
        
        [Header("Combat UI")]
        [SerializeField] private GameObject _combatPanel;
        [SerializeField] private Slider _enemyHPBar;
        [SerializeField] private TextMeshProUGUI _enemyHPText;
        [SerializeField] private TextMeshProUGUI _enemyNameText;
        [SerializeField] private Transform _abilityButtonContainer;
        [SerializeField] private Button _abilityButtonPrefab;
        
        [Header("Results")]
        [SerializeField] private GameObject _resultsPanel;
        [SerializeField] private TextMeshProUGUI _resultsTitle;
        [SerializeField] private TextMeshProUGUI _resultsStats;
        [SerializeField] private Button _retryButton;
        
        private EncounterController _encounterController;
        
        private void Awake()
        {
            _encounterController = FindObjectOfType<EncounterController>();
            
            // Hide panels initially
            if (_encounterPanel != null) _encounterPanel.SetActive(false);
            if (_combatPanel != null) _combatPanel.SetActive(false);
            if (_resultsPanel != null) _resultsPanel.SetActive(false);
        }
        
        public void UpdatePlayerHP(int currentHP, int maxHP)
        {
            if (_playerHPBar != null)
            {
                _playerHPBar.maxValue = maxHP;
                _playerHPBar.value = currentHP;
            }
            
            if (_playerHPText != null)
            {
                _playerHPText.text = $"{currentHP} / {maxHP}";
            }
        }
        
        public void UpdateEnergy(int current, int max)
        {
            if (_energyBar != null)
            {
                _energyBar.maxValue = max;
                _energyBar.value = current;
            }
            
            if (_energyText != null)
            {
                _energyText.text = $"{current} / {max}";
            }
        }
        
        public void ShowEncounterStart(string encounterName)
        {
            if (_encounterPanel != null)
            {
                _encounterPanel.SetActive(true);
                if (_encounterNameText != null)
                {
                    _encounterNameText.text = encounterName;
                }
                if (_encounterStatusText != null)
                {
                    _encounterStatusText.text = "Complete the pattern!";
                }
                
                // Auto-dismiss after 1.5s
                StartCoroutine(AutoDismissPrompt());
            }
            
            if (_combatPanel != null)
            {
                _combatPanel.SetActive(false);
            }
        }
        
        private System.Collections.IEnumerator AutoDismissPrompt()
        {
            yield return new WaitForSeconds(1.5f);
            if (_encounterPanel != null)
            {
                _encounterPanel.SetActive(false);
            }
        }
        
        public void ShowCombatStart(string enemyName, int enemyHP, AbilityData[] abilities)
        {
            if (_combatPanel != null)
            {
                _combatPanel.SetActive(true);
                
                if (_enemyNameText != null)
                {
                    _enemyNameText.text = enemyName;
                }
                
                UpdateEnemyHP(enemyHP);
                ShowAbilitySelection(abilities);
            }
            
            if (_encounterPanel != null)
            {
                _encounterPanel.SetActive(false);
            }
        }
        
        public void UpdateEnemyHP(int currentHP)
        {
            if (_enemyHPBar != null)
            {
                _enemyHPBar.value = currentHP;
            }
            
            if (_enemyHPText != null)
            {
                _enemyHPText.text = $"{currentHP}";
            }
        }
        
        public void ShowAbilitySelection(AbilityData[] abilities)
        {
            if (_abilityButtonContainer == null || _abilityButtonPrefab == null)
            {
                return;
            }
            
            // Clear existing buttons
            foreach (Transform child in _abilityButtonContainer)
            {
                Destroy(child.gameObject);
            }
            
            // Create buttons for each ability
            for (int i = 0; i < abilities.Length; i++)
            {
                int abilityIndex = i;
                AbilityData ability = abilities[i];
                
                Button btn = Instantiate(_abilityButtonPrefab, _abilityButtonContainer);
                
                // Set button text
                TextMeshProUGUI btnText = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (btnText != null)
                {
                    btnText.text = $"{ability.abilityName}\n{ability.patternLength}-tile\n{ability.damage} DMG";
                }
                
                // Add click handler
                btn.onClick.AddListener(() => OnAbilitySelected(abilityIndex));
            }
        }
        
        private void OnAbilitySelected(int abilityIndex)
        {
            Debug.Log($"[AdventureHUD] Ability selected: {abilityIndex}");
            
            if (_encounterController != null)
            {
                _encounterController.SelectAbility(abilityIndex);
            }
            
            // Hide ability buttons during pattern
            if (_abilityButtonContainer != null)
            {
                _abilityButtonContainer.gameObject.SetActive(false);
            }
        }
        
        public void HideEncounter()
        {
            if (_encounterPanel != null)
            {
                _encounterPanel.SetActive(false);
            }
            
            if (_combatPanel != null)
            {
                _combatPanel.SetActive(false);
            }
        }
        
        public void ShowResults(bool victory, float timeTaken, int finalHP, int maxHP)
        {
            if (_resultsPanel != null)
            {
                _resultsPanel.SetActive(true);
                
                if (_resultsTitle != null)
                {
                    _resultsTitle.text = victory ? "VICTORY!" : "DEFEAT";
                    _resultsTitle.color = victory ? Color.green : Color.red;
                }
                
                if (_resultsStats != null)
                {
                    _resultsStats.text = $"Time: {timeTaken:F1}s\nFinal HP: {finalHP}/{maxHP}";
                }
                
                // Setup retry button
                if (_retryButton != null)
                {
                    _retryButton.onClick.RemoveAllListeners();
                    _retryButton.onClick.AddListener(OnRetry);
                }
            }
        }
        
        private void OnRetry()
        {
            // Reload scene
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }
    }
}
