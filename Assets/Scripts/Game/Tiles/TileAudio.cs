using System.Collections;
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

        // Musical note frequencies (C3 to F6 range)
        // C3 = 130.81 Hz, F6 = 1396.91 Hz
        // We'll distribute 81 tiles across this range
        private const float C3_FREQUENCY = 130.81f;
        private const float F6_FREQUENCY = 1396.91f;
        private const int TOTAL_TILES = 81;

        private float _assignedFrequency;
        private int _tileIndex = -1;
        private Coroutine _playNoteCoroutine;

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
        /// Plays the assigned musical note using coroutine-based playback.
        /// Allows the audio clip to play its full natural length without cutting it off.
        /// </summary>
        public void PlayNote()
        {
            if (audioSource == null || _tileIndex < 0)
            {
                Debug.LogWarning($"[TileAudio] Cannot play note - AudioSource is null or tile index not assigned.");
                return;
            }

            // Stop any existing playback on THIS tile only (allow other tiles to play simultaneously)
            // But only stop if we're starting a new note (don't interrupt if already playing the same note)
            if (_playNoteCoroutine != null)
            {
                StopCoroutine(_playNoteCoroutine);
                _playNoteCoroutine = null;
            }
            
            // Stop audio on this tile's AudioSource (but don't stop other tiles)
            if (audioSource.isPlaying)
            {
                audioSource.Stop();
            }

            // Start the coroutine
            _playNoteCoroutine = StartCoroutine(PlayNoteCoroutine());
        }

        /// <summary>
        /// Coroutine that plays the note for the specified duration.
        /// Uses pulse audio clip with pitch mapping if available, otherwise falls back to procedural generation.
        /// </summary>
        private IEnumerator PlayNoteCoroutine()
        {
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
                    // Use reflection or add a public getter - for now use default
                    // We'll add a public getter method to PatternAudioController
                    basePitch = patternAudio.GetBasePitch();
                }
                
                // Final pitch = basePitch * musicalPitch (matching PatternAudioController formula)
                float finalPitch = basePitch * musicalPitch;
                
                // Stop any currently playing audio
                if (audioSource.isPlaying)
                {
                    audioSource.Stop();
                }
                
                // Set pitch and play directly (PlayOneShot doesn't respect pitch)
                audioSource.pitch = Mathf.Clamp(finalPitch, 0.5f, 3.0f);
                audioSource.clip = _duneToneClip;
                audioSource.volume = baseVolume;
                
                // Small delay to ensure AudioSource is ready
                yield return null;
                
                audioSource.Play();
                
                Debug.Log($"[TileAudio] Playing pulse clip for tile {_tileIndex} at pitch {finalPitch:F3}x (musical: {musicalPitch:F3}x, base: {basePitch:F3}x), clip length={_duneToneClip.length:F3}s");
                
                // Calculate actual clip duration accounting for pitch
                // Higher pitch = shorter duration, lower pitch = longer duration
                float clipDuration = _duneToneClip.length / finalPitch;
                
                // If noteDuration is set (> 0), use it; otherwise play full clip length
                float playDuration = noteDuration > 0f ? Mathf.Min(noteDuration, clipDuration) : clipDuration;
                
                Debug.Log($"[TileAudio] Waiting {playDuration:F3}s for clip to finish (pitch-adjusted duration)");
                
                // Wait for the audio to finish playing naturally
                // Use WaitWhile to wait until audio stops (more reliable than WaitForSeconds)
                float startTime = Time.time;
                while (audioSource != null && audioSource.isPlaying && (Time.time - startTime) < playDuration + 0.1f) // Small buffer
                {
                    yield return null; // Wait one frame
                }
                
                // Audio should have finished naturally by now
                Debug.Log($"[TileAudio] Audio playback complete for tile {_tileIndex} (played for {Time.time - startTime:F3}s)");
            }
            else if (audioSource.clip == null)
            {
                Debug.Log($"[TileAudio] No pulse clip assigned — generating procedural tone for tile {_tileIndex}.");
                GenerateProceduralClip();
                
                if (audioSource.clip != null)
                {
                    audioSource.Play();
                    // For procedural clips, use noteDuration or clip length
                    float playDuration = noteDuration > 0f ? noteDuration : audioSource.clip.length;
                    yield return new WaitForSeconds(playDuration);
                    if (audioSource != null && audioSource.isPlaying)
                    {
                        audioSource.Stop();
                    }
                }
            }
            else
            {
                // Use existing clip (procedural)
                Debug.Log($"[TileAudio] Playing procedural tone for tile {_tileIndex} with pitch {_assignedFrequency:F2} Hz");
                audioSource.Play();
                float playDuration = noteDuration > 0f ? noteDuration : audioSource.clip.length;
                yield return new WaitForSeconds(playDuration);
                if (audioSource != null && audioSource.isPlaying)
                {
                    audioSource.Stop();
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
        private void GenerateProceduralClip()
        {
            int sampleRate = AudioSettings.outputSampleRate;
            int samples = Mathf.RoundToInt(noteDuration * sampleRate);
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
            
            audioSource.clip = clip;
        }

        /// <summary>
        /// Stops the currently playing note.
        /// </summary>
        public void StopNote()
        {
            if (_playNoteCoroutine != null)
            {
                StopCoroutine(_playNoteCoroutine);
                _playNoteCoroutine = null;
            }

            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }
        }

        /// <summary>
        /// Sets the base volume for tile audio.
        /// </summary>
        public void SetVolume(float newVolume)
        {
            baseVolume = Mathf.Clamp01(newVolume);
            ApplyVolume();
        }

        /// <summary>
        /// Applies master volume settings from AudioManager.
        /// </summary>
        public void ApplyVolume()
        {
            if (audioSource == null) return;

            var mgr = AudioManager.Instance;
            audioSource.volume = baseVolume * (mgr != null ? mgr.sfxVolume : 1f);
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
