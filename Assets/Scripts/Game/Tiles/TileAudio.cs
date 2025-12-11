using System.Collections;
using NeonRecall.Game.Audio;
using UnityEngine;

namespace NeonRecall.Game.Tiles
{
    /// <summary>
    /// Handles musical pitch generation and playback for tiles.
    /// Generates pitches programmatically and maps tile indices to musical notes.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class TileAudio : MonoBehaviour
    {
        [Header("Audio Settings")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private float baseVolume = 0.5f;
        [SerializeField] private float noteDuration = 0.15f;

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
        /// </summary>
        public void PlayNote()
        {
            if (audioSource == null || _tileIndex < 0)
            {
                Debug.LogWarning($"[TileAudio] Cannot play note - AudioSource is null or tile index not assigned.");
                return;
            }

            Debug.Log($"[TileAudio] Playing tile {_tileIndex} with pitch {_assignedFrequency:F2} Hz");

            // Stop any existing playback
            if (_playNoteCoroutine != null)
            {
                StopCoroutine(_playNoteCoroutine);
            }

            // Start the coroutine
            _playNoteCoroutine = StartCoroutine(PlayNoteCoroutine());
        }

        /// <summary>
        /// Coroutine that plays the note for the specified duration.
        /// </summary>
        private IEnumerator PlayNoteCoroutine()
        {
            // Ensure we have an audio clip
            if (audioSource.clip == null)
            {
                Debug.Log($"[TileAudio] No AudioClip assigned — generating procedural tone.");
                GenerateProceduralClip();
            }

            // Play the audio
            if (audioSource.clip != null)
            {
                audioSource.Play();
            }

            // Wait for note duration
            yield return new WaitForSeconds(noteDuration);

            // Stop after duration (do NOT use looping)
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }

            _playNoteCoroutine = null;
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
