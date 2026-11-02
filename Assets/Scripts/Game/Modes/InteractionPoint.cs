using UnityEngine;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// World-space position where hero stops for an encounter.
    /// Triggers when hero reaches this point.
    /// </summary>
    public class InteractionPoint : MonoBehaviour
    {
        [SerializeField] private EncounterType _encounterType;
        [SerializeField] private string _encounterName = "Encounter";
        [SerializeField] private string _promptText = "Interact";
        [SerializeField] private Sprite _visualSprite;
        [SerializeField] private int _patternLength;
        [SerializeField] private int _enemyHP;
        [SerializeField] private AbilityData[] _abilities;
        
        private bool _triggered = false;
        
        public EncounterType EncounterType => _encounterType;
        public string EncounterName => _encounterName;
        public string PromptText => _promptText;
        public Sprite VisualSprite => _visualSprite;
        public int PatternLength => _patternLength;
        public int EnemyHP => _enemyHP;
        public AbilityData[] Abilities => _abilities;
        public bool IsTriggered => _triggered;
        
        public void Trigger()
        {
            _triggered = true;
        }
        
        public void Reset()
        {
            _triggered = false;
        }
        
        private void OnDrawGizmos()
        {
            // Draw interaction point in editor
            Gizmos.color = _triggered ? Color.gray : Color.yellow;
            Gizmos.DrawWireSphere(transform.position, 0.5f);
            
            // Draw icon based on type
            Gizmos.color = Color.cyan;
            switch (_encounterType)
            {
                case EncounterType.Gate:
                    Gizmos.DrawLine(transform.position + Vector3.down * 2, transform.position + Vector3.up * 2);
                    break;
                case EncounterType.Platform:
                    Gizmos.DrawLine(transform.position + Vector3.left, transform.position + Vector3.right);
                    break;
                case EncounterType.DroneEnemy:
                case EncounterType.BossEnemy:
                    Gizmos.DrawWireCube(transform.position, Vector3.one * 1.5f);
                    break;
            }
        }
    }
}
