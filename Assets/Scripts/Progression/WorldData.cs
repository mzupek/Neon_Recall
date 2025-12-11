using UnityEngine;

namespace NeonRecall.Progression
{
    /// <summary>
    /// ScriptableObject containing world/theme configuration data.
    /// Defines unlock requirements, aesthetic settings, and difficulty.
    /// </summary>
    [CreateAssetMenu(fileName = "WorldData", menuName = "Neon Recall/Progression/World Data")]
    public class WorldData : ScriptableObject
    {
        [Header("Basic Info")]
        [SerializeField] private string _worldName = "World 1";
        [SerializeField] private Sprite _worldIcon;
        [SerializeField] private int _worldIndex = 0;

        [Header("Unlock Requirements")]
        [SerializeField] private bool _isUnlocked = false;
        [SerializeField] private int _requiredScore = 0;
        [SerializeField] private int _requiredWorldIndex = -1;

        [Header("Aesthetic")]
        [SerializeField] private Color _primaryColor = Color.cyan;
        [SerializeField] private Color _secondaryColor = Color.magenta;
        [SerializeField] private Material _tileMaterial;
        [SerializeField] private AudioClip _backgroundMusic;

        [Header("Difficulty")]
        [SerializeField] private float _difficultyMultiplier = 1f;
        [SerializeField] private float _playbackSpeedMultiplier = 1f;

        public string WorldName => _worldName;
        public Sprite WorldIcon => _worldIcon;
        public int WorldIndex => _worldIndex;
        public bool IsUnlocked => _isUnlocked;
        public int RequiredScore => _requiredScore;
        public int RequiredWorldIndex => _requiredWorldIndex;
        public Color PrimaryColor => _primaryColor;
        public Color SecondaryColor => _secondaryColor;
        public Material TileMaterial => _tileMaterial;
        public AudioClip BackgroundMusic => _backgroundMusic;
        public float DifficultyMultiplier => _difficultyMultiplier;
        public float PlaybackSpeedMultiplier => _playbackSpeedMultiplier;

        public void Unlock()
        {
            _isUnlocked = true;
        }
    }
}

