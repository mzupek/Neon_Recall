using UnityEngine;
using NeonRecall.Game.Audio;

namespace NeonRecall.Shell
{
    /// <summary>
    /// Single owner for music/SFX volume. Persists via PlayerPrefs and applies
    /// through AudioManager when present, otherwise AudioListener.
    /// </summary>
    public static class AudioVolumeService
    {
        public const string MusicPrefsKey = "Shell.MusicVolume";
        public const string SfxPrefsKey = "Shell.SfxVolume";
        public const float DefaultMusic = 0.7f;
        public const float DefaultSfx = 1f;

        private static bool _loaded;
        private static float _music = DefaultMusic;
        private static float _sfx = DefaultSfx;

        public static float MusicVolume
        {
            get
            {
                EnsureLoaded();
                return _music;
            }
        }

        public static float SfxVolume
        {
            get
            {
                EnsureLoaded();
                return _sfx;
            }
        }

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicPrefsKey, DefaultMusic));
            _sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxPrefsKey, DefaultSfx));
            _loaded = true;
            Apply();
        }

        public static void SetMusicVolume(float volume)
        {
            _music = Mathf.Clamp01(volume);
            _loaded = true;
            PlayerPrefs.SetFloat(MusicPrefsKey, _music);
            PlayerPrefs.Save();
            Apply();
        }

        public static void SetSfxVolume(float volume)
        {
            _sfx = Mathf.Clamp01(volume);
            _loaded = true;
            PlayerPrefs.SetFloat(SfxPrefsKey, _sfx);
            PlayerPrefs.Save();
            Apply();
        }

        public static void Apply()
        {
            EnsureLoaded();

            var audio = AudioManager.Instance;
            if (audio != null)
            {
                audio.SetBackgroundVolume(_music);
                audio.SetSFXVolume(_sfx);
                return;
            }

            // Fallback when Classic AudioManager is not in the scene.
            AudioListener.volume = Mathf.Clamp01(Mathf.Max(_music, _sfx));
        }

        /// <summary>
        /// Test helper: clears in-memory cache so next read reloads PlayerPrefs.
        /// </summary>
        public static void ResetForTests()
        {
            _loaded = false;
            _music = DefaultMusic;
            _sfx = DefaultSfx;
        }
    }
}
