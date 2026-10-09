using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.Game.Audio
{
    /// <summary>
    /// Handles rhythmic pattern pulse playback with pentatonic pitch mapping.
    /// Uses a reusable pulse audio clip (e.g., Soft_xylophone_ping_with_gentle_attack_and_rounded_variation3)
    /// with pitch variation per tile for melodic pattern playback.
    /// </summary>
    public class PatternAudioController : MonoBehaviour
    {
        [Header("Audio Clip")]
        [Tooltip("Pulse audio clip for pattern playback (e.g., Soft_xylophone_ping_with_gentle_attack_and_rounded_variation3). Assign in Inspector.")]
        [SerializeField] private AudioClip _pulseClip;

        [Header("Pitch Configuration")]
        [Tooltip("Global pitch multiplier (separate from musical pitch mapping). Lower values = deeper tones. Final pitch = basePitch * musicalPitch * variance")]
        [Range(0.5f, 2.0f)]
        [SerializeField] private float _basePitch = 0.75f; // Lowered from 1.0f to reduce overall pitch

        [Tooltip("Starting octave offset (negative = lower starting pitch, 0 = middle C, positive = higher).")]
        [Range(-2, 2)]
        [SerializeField] private int _startingOctaveOffset = -1; // Start one octave lower for deeper, more melodic range

        [Tooltip("Maximum octaves to span (more = wider pitch range, more melodic variation)")]
        [Range(2, 5)]
        [SerializeField] private int _maxOctaves = 4; // Increased from 2 to 4 for more variation

        [Tooltip("Enable random pitch variance for musical interest")]
        [SerializeField] private bool _usePitchVariance = true;

        [Tooltip("Pitch variance percentage (±2-3% recommended for more variation)")]
        [Range(0f, 5f)]
        [SerializeField] private float _pitchVariancePercent = 2.5f; // Increased from 1.5f for more variation

        [Header("Volume")]
        [Tooltip("Volume for pattern pulses (0.0-1.0). Lower if pulses are too loud.")]
        [Range(0f, 1f)]
        [SerializeField] private float _pulseVolume = 0.5f; // Reduced default from 0.7 to 0.5

        [Header("Melody Settings")]
        [Tooltip("Number of AudioSources for overlapping notes (allows melody feel - notes ring out without cutting off). Default 4 allows up to 4 simultaneous notes.")]
        [Range(1, 8)]
        [SerializeField] private int _audioSourcePoolSize = 4; // Allow up to 4 simultaneous notes

        // Pentatonic scale: C, D, E, G, A
        // Semitone offsets from C: 0, 2, 4, 7, 9
        private static readonly int[] PENTATONIC_SEMITONES = { 0, 2, 4, 7, 9 };
        private const int PENTATONIC_NOTES = 5;

        private AudioSource _audioSource; // Main/fallback AudioSource
        private List<AudioSource> _audioSourcePool = new List<AudioSource>(); // Pool for overlapping notes
        private int _currentSourceIndex = 0; // Round-robin index
        private bool _isPlayingSequence = false;
        private Coroutine _activePulseCoroutine = null; // Track active pulse coroutine to prevent overlap

        private static PatternAudioController _instance;

        private void Awake()
        {
            // Warn if multiple PatternAudioController instances exist (should only be one)
            if (_instance != null && _instance != this)
            {
                Debug.LogWarning($"[PatternAudioController] Multiple PatternAudioController instances found! Only one should exist. Destroying duplicate: {gameObject.name}");
                Destroy(gameObject);
                return;
            }
            _instance = this;

            // Create AudioSource if not assigned
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.loop = false;
                _audioSource.spatialBlend = 0f; // 2D audio
                _audioSource.volume = _pulseVolume; // Set initial volume
                _audioSource.outputAudioMixerGroup = null; // Ensure no mixer group that might affect volume
            }
            
            // Always ensure volume is set correctly (in case Inspector value changed after Awake)
            _audioSource.volume = _pulseVolume;
            
            // CRITICAL: Stop any audio that might be playing (defensive cleanup)
            if (_audioSource.isPlaying)
            {
                _audioSource.Stop();
                Debug.LogWarning("[PatternAudioController] Stopped audio that was playing during Awake!");
            }

            // Create pool of AudioSources for overlapping notes (melody feel)
            if (_audioSourcePoolSize > 1)
            {
                for (int i = 0; i < _audioSourcePoolSize; i++)
                {
                    GameObject sourceObj = new GameObject($"PatternAudioSource_{i}");
                    sourceObj.transform.SetParent(transform);
                    AudioSource source = sourceObj.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.loop = false;
                    source.spatialBlend = 0f; // 2D audio
                    source.volume = _pulseVolume;
                    source.outputAudioMixerGroup = null;
                    _audioSourcePool.Add(source);
                }
                Debug.Log($"[PatternAudioController] Created AudioSource pool with {_audioSourcePoolSize} sources for overlapping notes (melody feel).");
            }

            if (_pulseClip == null)
            {
                Debug.LogWarning("[PatternAudioController] No pulse clip assigned! Assign Soft_xylophone_ping_with_gentle_attack_and_rounded_variation3 (or your pulse clip) in Inspector. Pattern audio will not play.");
            }
        }

        /// <summary>
        /// Calculates musical pitch for a tile index using pentatonic scale mapping.
        /// Uses configurable starting octave offset and max octaves for wider melodic range.
        /// </summary>
        /// <param name="tileIndex">Tile index (0-based)</param>
        /// <returns>Musical pitch multiplier (1.0 = base frequency)</returns>
        public float CalculateMusicalPitch(int tileIndex)
        {
            // Determine which pentatonic note (0-4: C, D, E, G, A)
            int pentatonicNote = tileIndex % PENTATONIC_NOTES;
            
            // Calculate octave (every 5 tiles = one octave, clamped to max octaves)
            int octave = Mathf.Min(tileIndex / PENTATONIC_NOTES, _maxOctaves - 1);
            
            // Apply starting octave offset (negative = lower, positive = higher)
            int totalOctave = octave + _startingOctaveOffset;
            
            // Get semitone offset for this pentatonic note
            int semitoneOffset = PENTATONIC_SEMITONES[pentatonicNote];
            
            // Total semitones = octave offset + pentatonic note offset
            // Each octave = 12 semitones
            int totalSemitones = (totalOctave * 12) + semitoneOffset;
            
            // Calculate pitch multiplier: 2^(semitones/12)
            // This gives us the frequency multiplier for the musical note
            float musicalPitch = Mathf.Pow(2f, totalSemitones / 12f);
            
            return musicalPitch;
        }

        /// <summary>
        /// Calculates final pitch with base multiplier and optional variance.
        /// Formula: finalPitch = basePitch * musicalPitch * variance
        /// </summary>
        private float CalculateFinalPitch(int tileIndex)
        {
            float musicalPitch = CalculateMusicalPitch(tileIndex);
            
            // Apply base pitch multiplier (global, separate from musical mapping)
            float finalPitch = _basePitch * musicalPitch;
            
            // Apply random variance if enabled (±1-2% recommended)
            if (_usePitchVariance && _pitchVariancePercent > 0f)
            {
                float varianceMultiplier = 1f + Random.Range(-_pitchVariancePercent / 100f, _pitchVariancePercent / 100f);
                finalPitch *= varianceMultiplier;
            }
            
            // Clamp to Unity's AudioSource.pitch range (0.5-3.0)
            return Mathf.Clamp(finalPitch, 0.5f, 3.0f);
        }

        /// <summary>
        /// Gets an available AudioSource from the pool for overlapping notes.
        /// Returns the main AudioSource if pool is disabled (size = 1).
        /// </summary>
        private AudioSource GetAvailableAudioSource()
        {
            // If pool is disabled or not created, use main source
            if (_audioSourcePoolSize <= 1 || _audioSourcePool.Count == 0)
            {
                return _audioSource;
            }

            // Find an AudioSource that's not playing (preferred)
            for (int i = 0; i < _audioSourcePool.Count; i++)
            {
                int index = (_currentSourceIndex + i) % _audioSourcePool.Count;
                if (!_audioSourcePool[index].isPlaying)
                {
                    _currentSourceIndex = index;
                    return _audioSourcePool[index];
                }
            }

            // All sources playing, use round-robin (will allow overlap - oldest note continues)
            _currentSourceIndex = (_currentSourceIndex + 1) % _audioSourcePool.Count;
            return _audioSourcePool[_currentSourceIndex];
        }

        /// <summary>
        /// Plays a single pattern pulse at the mapped pitch for the given tile index.
        /// Uses AudioSource pool to allow notes to overlap and ring out (melody feel).
        /// </summary>
        /// <param name="tileIndex">Tile index to calculate pitch from</param>
        /// <param name="delay">Delay in seconds before playing (0 = immediate)</param>
        public void PlayPatternPulse(int tileIndex, float delay = 0f)
        {
            if (_pulseClip == null)
            {
                Debug.LogWarning($"[PatternAudioController] Cannot play pulse - pulse clip is null! Assign Soft_xylophone_ping_with_gentle_attack_and_rounded_variation3 (or your pulse clip) in Inspector.");
                return;
            }

            if (_audioSource == null)
            {
                Debug.LogError("[PatternAudioController] Cannot play pulse - AudioSource is null!");
                return;
            }

            // Stop any active pulse coroutine to prevent overlap
            if (_activePulseCoroutine != null)
            {
                StopCoroutine(_activePulseCoroutine);
                _activePulseCoroutine = null;
            }

            // MELODY FIX: Don't stop previous audio - allow notes to overlap and ring out
            // The AudioSource pool handles multiple simultaneous notes

            Debug.Log($"[PatternAudioController] PlayPatternPulse called for tile {tileIndex}, delay={delay} (using pool size: {_audioSourcePoolSize})");
            _activePulseCoroutine = StartCoroutine(PlayPulseCoroutine(tileIndex, delay));
        }

        /// <summary>
        /// Coroutine that plays a pulse with delay and pitch mapping.
        /// Uses AudioSource pool to allow notes to overlap and ring out (melody feel).
        /// </summary>
        private IEnumerator PlayPulseCoroutine(int tileIndex, float delay)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            float finalPitch = CalculateFinalPitch(tileIndex);
            
            // Get an available AudioSource from the pool (allows overlapping notes)
            AudioSource sourceToUse = GetAvailableAudioSource();
            
            // CRITICAL: Always set volume BEFORE setting clip and playing
            // This ensures volume is applied correctly, especially on first play
            sourceToUse.volume = _pulseVolume;
            sourceToUse.pitch = finalPitch;
            sourceToUse.clip = _pulseClip;
            
            // Small safety delay to ensure AudioSource is ready (especially for first pulse)
            yield return null; // Wait one frame
            
            // Play the note - if source was already playing, it will overlap (melody feel)
            sourceToUse.Play();

            Debug.Log($"[PatternAudioController] Played pulse for tile {tileIndex} at pitch {finalPitch:F3}x (musical: {CalculateMusicalPitch(tileIndex):F3}x) using source {(_audioSourcePoolSize > 1 ? sourceToUse.name : "main")}, clip length={_pulseClip.length:F3}s");

            // Clear the active coroutine reference when done
            _activePulseCoroutine = null;
        }

        /// <summary>
        /// Plays a full pattern sequence with fixed interval timing.
        /// </summary>
        /// <param name="tileIndices">List of tile indices in pattern order</param>
        /// <param name="bpm">Beats per minute (defaults to 120)</param>
        public void PlayPatternSequence(List<int> tileIndices, float? bpm = null)
        {
            if (_isPlayingSequence)
            {
                Debug.LogWarning("[PatternAudioController] Already playing a pattern sequence!");
                return;
            }

            if (tileIndices == null || tileIndices.Count == 0)
            {
                Debug.LogWarning("[PatternAudioController] Cannot play pattern - tile indices list is empty!");
                return;
            }

            float effectiveBPM = bpm ?? 120f;
            
            StartCoroutine(PlaySequenceCoroutine(tileIndices, effectiveBPM));
        }

        /// <summary>
        /// Coroutine that plays pattern pulses rhythmically.
        /// </summary>
        private IEnumerator PlaySequenceCoroutine(List<int> tileIndices, float bpm)
        {
            _isPlayingSequence = true;

            // Calculate delay between pulses based on BPM
            // Beat interval = 60 seconds / BPM
            float beatInterval = 60f / bpm;

            Debug.Log($"[PatternAudioController] Starting pattern sequence with {tileIndices.Count} pulses at {bpm} BPM (interval: {beatInterval:F3}s)");

            foreach (int tileIndex in tileIndices)
            {
                // Play pulse immediately (no delay for first, then wait for next)
                PlayPatternPulse(tileIndex, 0f);
                
                // Wait for next beat before playing next pulse
                yield return new WaitForSeconds(beatInterval);
            }

            _isPlayingSequence = false;
            Debug.Log("[PatternAudioController] Pattern sequence complete.");
        }

        /// <summary>
        /// Stops any currently playing pattern sequence.
        /// Also stops all AudioSources in the pool.
        /// </summary>
        public void StopPatternSequence()
        {
            if (_isPlayingSequence)
            {
                StopAllCoroutines();
                _isPlayingSequence = false;
                
                // Stop main AudioSource
                if (_audioSource != null && _audioSource.isPlaying)
                {
                    _audioSource.Stop();
                }
                
                // Stop all AudioSources in pool
                foreach (var source in _audioSourcePool)
                {
                    if (source != null && source.isPlaying)
                    {
                        source.Stop();
                    }
                }
                
                Debug.Log("[PatternAudioController] Stopped pattern sequence and all audio sources.");
            }
        }

        /// <summary>
        /// Sets the base pitch multiplier (global, separate from musical pitch mapping).
        /// </summary>
        public void SetBasePitch(float basePitch)
        {
            _basePitch = Mathf.Clamp(basePitch, 0.5f, 3.0f);
            Debug.Log($"[PatternAudioController] Set base pitch to {_basePitch:F2}x");
        }

        /// <summary>
        /// Enables or disables pitch variance and sets the variance percentage.
        /// </summary>
        public void SetPitchVariance(bool enabled, float variancePercent = 1.5f)
        {
            _usePitchVariance = enabled;
            _pitchVariancePercent = Mathf.Clamp(variancePercent, 0f, 5f);
            Debug.Log($"[PatternAudioController] Pitch variance: {(_usePitchVariance ? "enabled" : "disabled")}, variance: {_pitchVariancePercent:F1}%");
        }

        /// <summary>
        /// Sets the pulse volume for all AudioSources (main and pool).
        /// </summary>
        public void SetPulseVolume(float volume)
        {
            _pulseVolume = Mathf.Clamp01(volume);
            
            // Update main AudioSource
            if (_audioSource != null)
            {
                _audioSource.volume = _pulseVolume;
            }
            
            // Update all AudioSources in pool
            foreach (var source in _audioSourcePool)
            {
                if (source != null)
                {
                    source.volume = _pulseVolume;
                }
            }
        }

        /// <summary>
        /// Gets the pulse clip (for sharing with TileAudio components).
        /// </summary>
        public AudioClip GetPulseClip()
        {
            return _pulseClip;
        }

        /// <summary>
        /// Gets the base pitch multiplier (for sharing with TileAudio components).
        /// </summary>
        public float GetBasePitch()
        {
            return _basePitch;
        }
    }
}

