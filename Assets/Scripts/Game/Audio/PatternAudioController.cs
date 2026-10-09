using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.Game.Audio
{
    /// <summary>
    /// Handles rhythmic pattern pulse playback with pentatonic pitch mapping.
    /// Uses a reusable pulse audio clip (e.g., Soft_xylophone_ping_with_gentle_attack_and_rounded_variation3)
    /// with pitch variation per tile for melodic pattern playback.
    /// Uses shared AudioPitchMapper for consistent pitch/volume with TileAudio.
    /// </summary>
    public class PatternAudioController : MonoBehaviour
    {
        [Header("Audio Clip")]
        [Tooltip("Pulse audio clip for pattern playback (e.g., Soft_xylophone_ping_with_gentle_attack_and_rounded_variation3). Assign in Inspector.")]
        [SerializeField] private AudioClip _pulseClip;

        [Header("Pitch Mapping")]
        [Tooltip("Shared pitch mapper for consistent pitch/volume between playback and player input.")]
        [SerializeField] private AudioPitchMapper _pitchMapper;

        [Header("Melody Settings")]
        [Tooltip("Number of AudioSources for overlapping notes (allows melody feel - notes ring out without cutting off). Default 4 allows up to 4 simultaneous notes.")]
        [Range(1, 8)]
        [SerializeField] private int _audioSourcePoolSize = 4;

        private AudioSource _audioSource;
        private List<AudioSource> _audioSourcePool = new List<AudioSource>();
        private int _currentSourceIndex = 0;
        private bool _isPlayingSequence = false;
        private Coroutine _activePulseCoroutine = null;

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

            // Validate pitch mapper
            if (_pitchMapper == null)
            {
                Debug.LogWarning("[PatternAudioController] No AudioPitchMapper assigned! Pitch/volume will not work correctly. Assign AudioPitchMapper asset in Inspector.");
            }

            // Create AudioSource if not assigned
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.loop = false;
                _audioSource.spatialBlend = 0f;
                _audioSource.outputAudioMixerGroup = null;
            }
            
            // Set volume from pitch mapper
            if (_pitchMapper != null)
            {
                _audioSource.volume = _pitchMapper.GetNoteVolume();
            }
            
            // CRITICAL: Stop any audio that might be playing (defensive cleanup)
            if (_audioSource.isPlaying)
            {
                _audioSource.Stop();
                Debug.LogWarning("[PatternAudioController] Stopped audio that was playing during Awake!");
            }

            // Create pool of AudioSources for overlapping notes
            if (_audioSourcePoolSize > 1)
            {
                float volume = _pitchMapper != null ? _pitchMapper.GetNoteVolume() : 0.5f;
                for (int i = 0; i < _audioSourcePoolSize; i++)
                {
                    GameObject sourceObj = new GameObject($"PatternAudioSource_{i}");
                    sourceObj.transform.SetParent(transform);
                    AudioSource source = sourceObj.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.loop = false;
                    source.spatialBlend = 0f;
                    source.volume = volume;
                    source.outputAudioMixerGroup = null;
                    _audioSourcePool.Add(source);
                }
                Debug.Log($"[PatternAudioController] Created AudioSource pool with {_audioSourcePoolSize} sources.");
            }

            if (_pulseClip == null)
            {
                Debug.LogWarning("[PatternAudioController] No pulse clip assigned! Assign Soft_xylophone_ping_with_gentle_attack_and_rounded_variation3 (or your pulse clip) in Inspector. Pattern audio will not play.");
            }
        }

        /// <summary>
        /// Calculates musical pitch for a tile index using the shared AudioPitchMapper.
        /// </summary>
        public float CalculateMusicalPitch(int tileIndex)
        {
            if (_pitchMapper == null)
            {
                Debug.LogWarning("[PatternAudioController] No AudioPitchMapper assigned! Using default pitch 1.0");
                return 1.0f;
            }
            return _pitchMapper.CalculateMusicalPitch(tileIndex);
        }

        /// <summary>
        /// Calculates final pitch using the shared AudioPitchMapper.
        /// </summary>
        private float CalculateFinalPitch(int tileIndex)
        {
            if (_pitchMapper == null)
            {
                Debug.LogWarning("[PatternAudioController] No AudioPitchMapper assigned! Using default pitch 1.0");
                return 1.0f;
            }
            return _pitchMapper.CalculateFinalPitch(tileIndex);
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
            
            // Get an available AudioSource from the pool
            AudioSource sourceToUse = GetAvailableAudioSource();
            
            // Set volume from pitch mapper
            float volume = _pitchMapper != null ? _pitchMapper.GetNoteVolume() : 0.5f;
            sourceToUse.volume = volume;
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
        /// Gets the pulse clip (for sharing with TileAudio components).
        /// </summary>
        public AudioClip GetPulseClip()
        {
            return _pulseClip;
        }

        /// <summary>
        /// Gets the shared AudioPitchMapper (for sharing with TileAudio components).
        /// </summary>
        public AudioPitchMapper GetPitchMapper()
        {
            return _pitchMapper;
        }
    }
}

