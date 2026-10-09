using UnityEngine;

namespace NeonRecall.Game.Audio
{
    /// <summary>
    /// Centralized tile-to-pitch mapping shared by PatternAudioController and TileAudio.
    /// Ensures consistent pitch and volume between playback and player input.
    /// Uses pentatonic scale wrapping within 2 octaves to avoid Unity's 3.0 pitch clamp.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioPitchMapper", menuName = "Neon Recall/Audio/Audio Pitch Mapper")]
    public class AudioPitchMapper : ScriptableObject
    {
        [Header("Pitch Configuration")]
        [Tooltip("Global pitch multiplier. Lower values = deeper tones.")]
        [Range(0.5f, 2.0f)]
        [SerializeField] private float _basePitch = 0.75f;

        [Tooltip("Starting octave offset (negative = lower, 0 = middle C, positive = higher).")]
        [Range(-2, 2)]
        [SerializeField] private int _startingOctaveOffset = -1;

        [Tooltip("Maximum octaves to span (2 octaves recommended to avoid clamping).")]
        [Range(1, 3)]
        [SerializeField] private int _maxOctaves = 2;

        [Tooltip("Enable random pitch detune for variety (disabled by default for consistency).")]
        [SerializeField] private bool _useDetune = false;

        [Tooltip("Detune percentage (±1-2% recommended if enabled).")]
        [Range(0f, 3f)]
        [SerializeField] private float _detunePercent = 1.5f;

        [Header("Volume")]
        [Tooltip("Volume for all tile notes (0.0-1.0).")]
        [Range(0f, 1f)]
        [SerializeField] private float _noteVolume = 0.5f;

        // Pentatonic scale: C, D, E, G, A (semitone offsets from C: 0, 2, 4, 7, 9)
        private static readonly int[] PENTATONIC_SEMITONES = { 0, 2, 4, 7, 9 };
        private const int PENTATONIC_NOTES = 5;

        /// <summary>
        /// Calculates musical pitch for a tile index using pentatonic scale mapping.
        /// Wraps within maxOctaves to avoid Unity's 3.0 pitch clamp.
        /// </summary>
        public float CalculateMusicalPitch(int tileIndex)
        {
            // Determine which pentatonic note (0-4: C, D, E, G, A)
            int pentatonicNote = tileIndex % PENTATONIC_NOTES;
            
            // Calculate octave - wrap within maxOctaves instead of clamping
            int octave = (tileIndex / PENTATONIC_NOTES) % _maxOctaves;
            
            // Apply starting octave offset
            int totalOctave = octave + _startingOctaveOffset;
            
            // Get semitone offset for this pentatonic note
            int semitoneOffset = PENTATONIC_SEMITONES[pentatonicNote];
            
            // Total semitones = octave offset + pentatonic note offset
            int totalSemitones = (totalOctave * 12) + semitoneOffset;
            
            // Calculate pitch multiplier: 2^(semitones/12)
            float musicalPitch = Mathf.Pow(2f, totalSemitones / 12f);
            
            return musicalPitch;
        }

        /// <summary>
        /// Calculates final pitch with base multiplier and optional detune.
        /// </summary>
        public float CalculateFinalPitch(int tileIndex)
        {
            float musicalPitch = CalculateMusicalPitch(tileIndex);
            
            // Apply base pitch multiplier
            float finalPitch = _basePitch * musicalPitch;
            
            // Apply random detune if enabled
            if (_useDetune && _detunePercent > 0f)
            {
                float detuneMultiplier = 1f + Random.Range(-_detunePercent / 100f, _detunePercent / 100f);
                finalPitch *= detuneMultiplier;
            }
            
            // Clamp to Unity's AudioSource.pitch range (should never hit 3.0 with 2 octaves)
            return Mathf.Clamp(finalPitch, 0.5f, 3.0f);
        }

        /// <summary>
        /// Gets the configured note volume (same for playback and player input).
        /// </summary>
        public float GetNoteVolume()
        {
            return _noteVolume;
        }

        /// <summary>
        /// Gets the base pitch multiplier.
        /// </summary>
        public float GetBasePitch()
        {
            return _basePitch;
        }

        /// <summary>
        /// Gets whether detune is enabled.
        /// </summary>
        public bool IsDetuneEnabled()
        {
            return _useDetune;
        }

        /// <summary>
        /// Gets the detune percentage.
        /// </summary>
        public float GetDetunePercent()
        {
            return _detunePercent;
        }

        private void OnValidate()
        {
            // Ensure values stay in valid ranges
            _basePitch = Mathf.Clamp(_basePitch, 0.5f, 2.0f);
            _startingOctaveOffset = Mathf.Clamp(_startingOctaveOffset, -2, 2);
            _maxOctaves = Mathf.Clamp(_maxOctaves, 1, 3);
            _detunePercent = Mathf.Clamp(_detunePercent, 0f, 3f);
            _noteVolume = Mathf.Clamp01(_noteVolume);
        }
    }
}
