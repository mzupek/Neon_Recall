using System.Collections;
using System.Collections.Generic;
using NeonRecall.Game.Audio;
using UnityEngine;

namespace NeonRecall.Game.Tiles
{
    /// <summary>
    /// Handles musical pitch generation and playback for tiles.
    /// Uses pulse audio clip (e.g., Soft_xylophone_ping_with_gentle_attack_and_rounded_variation3)
    /// with pitch mapping for touch input feedback.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class TileAudio : MonoBehaviour
    {
        [Header("Audio Settings")]
        [SerializeField] private AudioSource audioSource;
        [Tooltip("Pulse audio clip for touch input feedback (e.g., Soft_xylophone_ping_with_gentle_attack_and_rounded_variation3). Auto-assigned from PatternAudioController if not set.")]
        [SerializeField] private AudioClip _duneToneClip;
        [SerializeField] private float baseVolume = 0.5f;
        [Tooltip("Maximum duration to play the note (0 = play full clip length). Set to 0 to let the clip play naturally.")]
        [SerializeField] private float noteDuration = 0f; // 0 = play full clip length
        
        [Header("Instrument Settings")]
        [Tooltip("Number of AudioSources for overlapping notes (allows notes to ring out like an instrument). Default 2 allows the same tile to play overlapping notes.")]
        [Range(1, 4)]
        [SerializeField] private int _audioSourcePoolSize = 2; // Allow 2 simultaneous notes per tile

        // Musical note frequencies (C3 to F6 range)
        // C3 = 130.81 Hz, F6 = 1396.91 Hz
        // We'll distribute 81 tiles across this range
        private const float C3_FREQUENCY = 130.81f;
        private const float F6_FREQUENCY = 1396.91f;
        private const int TOTAL_TILES = 81;

        private float _assignedFrequency;
        private int _tileIndex = -1;
        private Coroutine _playNoteCoroutine;
        private List<AudioSource> _audioSourcePool = new List<AudioSource>(); // Pool for overlapping notes
        private int _currentSourceIndex = 0; // Round-robin index

        private void Awake()
        {
            // Auto-assign AudioSource if missing
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();

            if (audioSource != null)
            {
                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.spatialBlend = 0f; // 2D audio
                audioSource.volume = baseVolume;
                
                // CRITICAL: Stop any audio that might be playing (defensive cleanup)
                if (audioSource.isPlaying)
                {
                    audioSource.Stop();
                    Debug.LogWarning($"[TileAudio] Stopped audio that was playing during Awake for tile {_tileIndex}!");
                }
            }
            
            // Create pool of AudioSources for overlapping notes (instrument feel)
            if (_audioSourcePoolSize > 1)
            {
                for (int i = 0; i < _audioSourcePoolSize; i++)
                {
                    GameObject sourceObj = new GameObject($"TileAudioSource_{i}");
                    sourceObj.transform.SetParent(transform);
                    AudioSource source = sourceObj.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.loop = false;
                    source.spatialBlend = 0f; // 2D audio
                    source.volume = baseVolume;
                    _audioSourcePool.Add(source);
                }
            }
        }

        private void Start()
        {
            // Try to auto-assign pulse clip from PatternAudioController if not assigned
            // Do this in Start() instead of Awake() to ensure PatternAudioController is initialized
            if (_duneToneClip == null)
            {
                PatternAudioController patternAudio = FindObjectOfType<PatternAudioController>();
                if (patternAudio != null)
                {
                    _duneToneClip = patternAudio.GetPulseClip();
                    if (_duneToneClip != null)
                    {
                        Debug.Log($"[TileAudio] Auto-assigned pulse clip from PatternAudioController for tile {_tileIndex}");
                    }
                    else
                    {
                        Debug.LogWarning($"[TileAudio] PatternAudioController found but pulse clip is null. Assign Soft_xylophone_ping_with_gentle_attack_and_rounded_variation3 (or your pulse clip) to PatternAudioController.");
                    }
                }
                else
                {
                    Debug.LogWarning($"[TileAudio] PatternAudioController not found. Assign Soft_xylophone_ping_with_gentle_attack_and_rounded_variation3 (or your pulse clip) directly to TileAudio or create PatternAudioController GameObject.");
                }
            }
        }

        /// <summary>
        /// Assigns a musical pitch to this tile based on its index.
        /// Pitch is evenly distributed across C3 to F6 range.
        /// </summary>
        public void AssignPitch(int tileIndex)
        {
            _tileIndex = tileIndex;
            
            // Calculate frequency: linear interpolation across the range
            float t = (float)tileIndex / (TOTAL_TILES - 1);
            _assignedFrequency = Mathf.Lerp(C3_FREQUENCY, F6_FREQUENCY, t);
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
                return audioSource;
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

            // All sources playing, use round-robin (will allow overlap - oldest note continues ringing)
            _currentSourceIndex = (_currentSourceIndex + 1) % _audioSourcePool.Count;
            return _audioSourcePool[_currentSourceIndex];
        }

        /// <summary>
        /// Plays the assigned musical note using coroutine-based playback.
        /// Uses AudioSource pool to allow notes to ring out and overlap (instrument feel).
        /// Allows the audio clip to play its full natural length without cutting it off.
        /// </summary>
        public void PlayNote()
        {
            if (audioSource == null || _tileIndex < 0)
            {
                Debug.LogWarning($"[TileAudio] Cannot play note - AudioSource is null or tile index not assigned.");
                return;
            }

            // Stop any existing playback coroutine (but don't stop audio - let it ring out)
            if (_playNoteCoroutine != null)
            {
                StopCoroutine(_playNoteCoroutine);
                _playNoteCoroutine = null;
            }

            // INSTRUMENT FIX: Don't stop previous audio - allow notes to overlap and ring out
            // The AudioSource pool handles multiple simultaneous notes

            // Start the coroutine
            _playNoteCoroutine = StartCoroutine(PlayNoteCoroutine());
        }

        /// <summary>
        /// Coroutine that plays the note for the specified duration.
        /// Uses AudioSource pool to allow notes to overlap and ring out (instrument feel).
        /// Uses pulse audio clip with pitch mapping if available, otherwise falls back to procedural generation.
        /// </summary>
        private IEnumerator PlayNoteCoroutine()
        {
            // Get an available AudioSource from the pool (allows overlapping notes)
            AudioSource sourceToUse = GetAvailableAudioSource();
            bool isTemporarySource = false;
            
            // CRITICAL FIX: If all sources are playing, create a temporary AudioSource
            // This ensures notes never get cut off - they always ring out fully
            if (sourceToUse.isPlaying)
            {
                // Create a temporary AudioSource for this note
                GameObject tempSourceObj = new GameObject($"TileAudioTemp_{_tileIndex}_{Time.time}");
                tempSourceObj.transform.SetParent(transform);
                sourceToUse = tempSourceObj.AddComponent<AudioSource>();
                sourceToUse.playOnAwake = false;
                sourceToUse.loop = false;
                sourceToUse.spatialBlend = 0f; // 2D audio
                sourceToUse.volume = baseVolume;
                isTemporarySource = true;
                Debug.Log($"[TileAudio] All AudioSources busy for tile {_tileIndex} - created temporary source for overlapping note");
            }
            
            // Use pulse clip if assigned, otherwise generate procedural tone
            if (_duneToneClip != null)
            {
                // Calculate musical pitch based on tile index (same as PatternAudioController)
                float musicalPitch = CalculatePitchFromTileIndex(_tileIndex);
                
                // Apply base pitch multiplier from PatternAudioController if available
                float basePitch = 0.75f; // Default base pitch (lowered for deeper tones)
                PatternAudioController patternAudio = FindObjectOfType<PatternAudioController>();
                if (patternAudio != null)
                {
                    basePitch = patternAudio.GetBasePitch();
                }
                
                // Final pitch = basePitch * musicalPitch (matching PatternAudioController formula)
                float finalPitch = basePitch * musicalPitch;
                
                // Set pitch and play directly (PlayOneShot doesn't respect pitch)
                sourceToUse.pitch = Mathf.Clamp(finalPitch, 0.5f, 3.0f);
                sourceToUse.clip = _duneToneClip;
                sourceToUse.volume = baseVolume;
                
                // Small delay to ensure AudioSource is ready
                yield return null;
                
                // Play the note - it will ring out fully without being cut off
                sourceToUse.Play();
                
                Debug.Log($"[TileAudio] Playing pulse clip for tile {_tileIndex} at pitch {finalPitch:F3}x (musical: {musicalPitch:F3}x, base: {basePitch:F3}x) using source {(_audioSourcePoolSize > 1 ? sourceToUse.name : "main")}, clip length={_duneToneClip.length:F3}s");
                
                // Calculate actual clip duration accounting for pitch
                // Higher pitch = shorter duration, lower pitch = longer duration
                float clipDuration = _duneToneClip.length / finalPitch;
                
                // INSTRUMENT FIX: For instrument feel, always play full clip length
                // Don't limit by noteDuration - let notes ring out fully
                float playDuration = clipDuration; // Always use full clip duration
                
                Debug.Log($"[TileAudio] Waiting {playDuration:F3}s for clip to finish (pitch-adjusted duration)");
                
                // Wait for the audio to finish playing naturally
                // INSTRUMENT FIX: Wait until audio naturally stops, not based on time limit
                // This ensures notes ring out fully like an instrument
                float startTime = Time.time;
                // Remove time limit - only wait while audio is playing
                while (sourceToUse != null && sourceToUse.isPlaying)
                {
                    yield return null; // Wait one frame
                }
                
                // Audio should have finished naturally by now
                Debug.Log($"[TileAudio] Audio playback complete for tile {_tileIndex} (played for {Time.time - startTime:F3}s)");
                
                // Clean up temporary source if we created one
                if (isTemporarySource && sourceToUse != null && sourceToUse.gameObject != null)
                {
                    Destroy(sourceToUse.gameObject);
                }
            }
            else if (sourceToUse.clip == null)
            {
                Debug.Log($"[TileAudio] No pulse clip assigned — generating procedural tone for tile {_tileIndex}.");
                GenerateProceduralClip(sourceToUse);
                
                if (sourceToUse.clip != null)
                {
                    sourceToUse.Play();
                    // For procedural clips, use noteDuration or clip length
                    float playDuration = noteDuration > 0f ? noteDuration : sourceToUse.clip.length;
                    yield return new WaitForSeconds(playDuration);
                    // Don't stop - let it ring out naturally
                }
                
                // Clean up temporary source if we created one
                if (isTemporarySource && sourceToUse != null && sourceToUse.gameObject != null)
                {
                    Destroy(sourceToUse.gameObject);
                }
            }
            else
            {
                // Use existing clip (procedural)
                Debug.Log($"[TileAudio] Playing procedural tone for tile {_tileIndex} with pitch {_assignedFrequency:F2} Hz");
                sourceToUse.Play();
                float playDuration = noteDuration > 0f ? noteDuration : sourceToUse.clip.length;
                yield return new WaitForSeconds(playDuration);
                // Don't stop - let it ring out naturally
                
                // Clean up temporary source if we created one
                if (isTemporarySource && sourceToUse != null && sourceToUse.gameObject != null)
                {
                    Destroy(sourceToUse.gameObject);
                }
            }

            _playNoteCoroutine = null;
        }

        /// <summary>
        /// Calculates pitch for tile index using pentatonic scale (matching PatternAudioController).
        /// Gets pitch calculation parameters from PatternAudioController if available.
        /// </summary>
        private float CalculatePitchFromTileIndex(int tileIndex)
        {
            // Try to get pitch from PatternAudioController to ensure consistency
            PatternAudioController patternAudio = FindObjectOfType<PatternAudioController>();
            if (patternAudio != null)
            {
                return patternAudio.CalculateMusicalPitch(tileIndex);
            }
            
            // Fallback: use same calculation as PatternAudioController with default values
            // Pentatonic scale: C, D, E, G, A (semitone offsets: 0, 2, 4, 7, 9)
            int[] pentatonicSemitones = { 0, 2, 4, 7, 9 };
            const int pentatonicNotes = 5;
            const int maxOctaves = 4; // Match PatternAudioController default
            const int startingOctaveOffset = -1; // Match PatternAudioController default
            
            // Determine which pentatonic note (0-4: C, D, E, G, A)
            int pentatonicNote = tileIndex % pentatonicNotes;
            
            // Calculate octave (every 5 tiles = one octave, clamped to max octaves)
            int octave = Mathf.Min(tileIndex / pentatonicNotes, maxOctaves - 1);
            
            // Apply starting octave offset
            int totalOctave = octave + startingOctaveOffset;
            
            // Get semitone offset for this pentatonic note
            int semitoneOffset = pentatonicSemitones[pentatonicNote];
            
            // Total semitones = octave offset + pentatonic note offset
            int totalSemitones = (totalOctave * 12) + semitoneOffset;
            
            // Calculate pitch multiplier: 2^(semitones/12)
            return Mathf.Pow(2f, totalSemitones / 12f);
        }

        /// <summary>
        /// Generates a procedural sine wave AudioClip at the assigned frequency.
        /// </summary>
        private void GenerateProceduralClip(AudioSource targetSource)
        {
            int sampleRate = AudioSettings.outputSampleRate;
            float duration = noteDuration > 0f ? noteDuration : 1.0f; // Default 1 second if not set
            int samples = Mathf.RoundToInt(duration * sampleRate);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                data[i] = Mathf.Sin(2f * Mathf.PI * _assignedFrequency * t) * baseVolume;
                
                // Apply envelope to avoid clicks
                float envelope = 1f;
                if (i < samples * 0.1f)
                    envelope = i / (samples * 0.1f); // Fade in
                else if (i > samples * 0.9f)
                    envelope = (samples - i) / (samples * 0.1f); // Fade out
                
                data[i] *= envelope;
            }

            AudioClip clip = AudioClip.Create($"TileTone_{_tileIndex}", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            
            if (targetSource != null)
            {
                targetSource.clip = clip;
            }
        }

        /// <summary>
        /// Stops the currently playing note(s).
        /// Stops all AudioSources in the pool.
        /// </summary>
        public void StopNote()
        {
            if (_playNoteCoroutine != null)
            {
                StopCoroutine(_playNoteCoroutine);
                _playNoteCoroutine = null;
            }

            // Stop main AudioSource
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }
            
            // Stop all AudioSources in pool
            foreach (var source in _audioSourcePool)
            {
                if (source != null && source.isPlaying)
                {
                    source.Stop();
                }
            }
        }

        /// <summary>
        /// Sets the base volume for tile audio (all AudioSources).
        /// </summary>
        public void SetVolume(float newVolume)
        {
            baseVolume = Mathf.Clamp01(newVolume);
            ApplyVolume();
        }

        /// <summary>
        /// Applies master volume settings from AudioManager to all AudioSources.
        /// </summary>
        public void ApplyVolume()
        {
            var mgr = AudioManager.Instance;
            float masterVolume = mgr != null ? mgr.sfxVolume : 1f;
            
            // Update main AudioSource
            if (audioSource != null)
            {
                audioSource.volume = baseVolume * masterVolume;
            }
            
            // Update all AudioSources in pool
            foreach (var source in _audioSourcePool)
            {
                if (source != null)
                {
                    source.volume = baseVolume * masterVolume;
                }
            }
        }

        /// <summary>
        /// Gets the assigned frequency for this tile.
        /// </summary>
        public float GetFrequency()
        {
            return _assignedFrequency;
        }
    }
}
