using UnityEngine;
using NeonRecall.Game.Board;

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
        
        [Header("Theme Visual Properties")]
        [Tooltip("Glow intensity curve for tiles. X-axis = depth/round, Y-axis = glow intensity multiplier.")]
        [SerializeField] private AnimationCurve _glowIntensityCurve = AnimationCurve.Linear(0f, 1f, 100f, 1f);
        
        [Tooltip("Pulse scale curve for tiles. X-axis = depth/round, Y-axis = pulse scale multiplier.")]
        [SerializeField] private AnimationCurve _pulseScaleCurve = AnimationCurve.Linear(0f, 1f, 100f, 1f);
        
        [Tooltip("Background material for this theme.")]
        [SerializeField] private Material _backgroundMaterial;

        [Tooltip("Background image for this theme (swapped onto the BackgroundImage UI element by ThemeManager).")]
        [SerializeField] private Sprite _backgroundSprite;
        
        [Tooltip("Pattern speed modifier for this theme (multiplies base playback speed).")]
        [Range(0.5f, 2.0f)]
        [SerializeField] private float _patternSpeedModifier = 1.0f;

        [Header("Theme Audio Properties")]
        [Tooltip("SFX pitch table - array of pitch multipliers for different SFX types. Index 0 = tile tap, Index 1 = pattern pulse, etc.")]
        [SerializeField] private float[] _sfxPitchTable = new float[] { 1.0f, 1.0f };

        [Header("Difficulty")]
        [SerializeField] private float _difficultyMultiplier = 1f;
        [SerializeField] private float _playbackSpeedMultiplier = 1f;

        [Header("Layout Generation")]
        [Tooltip("Procedural layout generation settings for this world")]
        [SerializeField] private WorldLayoutSettings _layoutSettings = null;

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
        public AnimationCurve GlowIntensityCurve => _glowIntensityCurve;
        public AnimationCurve PulseScaleCurve => _pulseScaleCurve;
        public Material BackgroundMaterial => _backgroundMaterial;
        public Sprite BackgroundSprite => _backgroundSprite;
        public float PatternSpeedModifier => _patternSpeedModifier;
        public float[] SfxPitchTable => _sfxPitchTable;
        public float DifficultyMultiplier => _difficultyMultiplier;
        public float PlaybackSpeedMultiplier => _playbackSpeedMultiplier;
        public WorldLayoutSettings LayoutSettings => _layoutSettings;

        public void Unlock()
        {
            _isUnlocked = true;
        }
    }
}

