using UnityEngine;

namespace NeonRecall.Game.Audio
{
    /// <summary>
    /// Master audio controller for managing SFX volume across all tiles.
    /// Singleton pattern for easy access from anywhere.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Audio Settings")]
        [SerializeField] public float sfxVolume = 1f;

        private void Awake()
        {
            // Singleton pattern
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            Debug.Log($"[AudioManager] Initialized with SFX volume: {sfxVolume}");
        }

        /// <summary>
        /// Applies audio settings to all tile audio sources.
        /// Called when volume changes or board is spawned.
        /// </summary>
        public void ApplySettings()
        {
            Debug.Log($"[AudioManager] Applied SFX volume: {sfxVolume}");
            
            // Find all TileAudio components and apply volume
            var tileAudios = FindObjectsOfType<Tiles.TileAudio>();
            foreach (var tileAudio in tileAudios)
            {
                if (tileAudio != null)
                {
                    tileAudio.ApplyVolume();
                }
            }
        }

        /// <summary>
        /// Sets the SFX volume and applies to all tiles.
        /// </summary>
        public void SetSFXVolume(float volume)
        {
            sfxVolume = Mathf.Clamp01(volume);
            ApplySettings();
        }
    }
}

