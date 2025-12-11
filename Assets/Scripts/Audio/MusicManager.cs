using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Audio
{
    /// <summary>
    /// Manages background music playback and crossfading.
    /// Handles music transitions between worlds and scenes.
    /// </summary>
    public class MusicManager : MonoBehaviour
    {
        [SerializeField] private AudioSource _musicSource;
        [SerializeField] private AudioSource _crossfadeSource;
        [SerializeField] private float _crossfadeDuration = 1f;
        [SerializeField] private float _musicVolume = 0.5f;

        private AudioClip _currentMusic;

        private void Awake()
        {
            if (_musicSource == null)
            {
                GameObject musicObj = new GameObject("MusicSource");
                musicObj.transform.SetParent(transform);
                _musicSource = musicObj.AddComponent<AudioSource>();
                _musicSource.loop = true;
                _musicSource.playOnAwake = false;
            }

            if (_crossfadeSource == null)
            {
                GameObject crossfadeObj = new GameObject("CrossfadeSource");
                crossfadeObj.transform.SetParent(transform);
                _crossfadeSource = crossfadeObj.AddComponent<AudioSource>();
                _crossfadeSource.loop = true;
                _crossfadeSource.playOnAwake = false;
            }
        }

        public void PlayMusic(AudioClip clip, bool loop = true, bool crossfade = true)
        {
            if (clip == _currentMusic && _musicSource.isPlaying) return;

            _currentMusic = clip;

            if (crossfade && _musicSource.isPlaying)
            {
                StartCoroutine(CrossfadeMusic(clip, loop));
            }
            else
            {
                _musicSource.clip = clip;
                _musicSource.loop = loop;
                _musicSource.volume = _musicVolume;
                _musicSource.Play();
            }

            EventBus.PublishMusicChanged();
        }

        public void StopMusic()
        {
            _musicSource.Stop();
            _crossfadeSource.Stop();
            _currentMusic = null;
        }

        public void SetVolume(float volume)
        {
            _musicVolume = Mathf.Clamp01(volume);
            _musicSource.volume = _musicVolume;
        }

        private System.Collections.IEnumerator CrossfadeMusic(AudioClip newClip, bool loop)
        {
            _crossfadeSource.clip = newClip;
            _crossfadeSource.loop = loop;
            _crossfadeSource.volume = 0f;
            _crossfadeSource.Play();

            float elapsed = 0f;
            while (elapsed < _crossfadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / _crossfadeDuration;

                _musicSource.volume = _musicVolume * (1f - t);
                _crossfadeSource.volume = _musicVolume * t;

                yield return null;
            }

            AudioSource temp = _musicSource;
            _musicSource = _crossfadeSource;
            _crossfadeSource = temp;

            _crossfadeSource.Stop();
            _musicSource.volume = _musicVolume;
        }
    }
}

