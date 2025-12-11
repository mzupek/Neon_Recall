using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Audio
{
    /// <summary>
    /// Object pool for AudioSource components.
    /// Efficiently manages audio playback for 81 potential simultaneous tile sounds.
    /// </summary>
    public class AudioPool : MonoBehaviour
    {
        [SerializeField] private int _poolSize = 20;
        [SerializeField] private GameObject _audioSourcePrefab;

        private ObjectPool<AudioSource> _pool;

        private void Awake()
        {
            if (_audioSourcePrefab == null)
            {
                GameObject prefab = new GameObject("AudioSource");
                AudioSource source = prefab.AddComponent<AudioSource>();
                source.playOnAwake = false;
                _audioSourcePrefab = prefab;
            }

            _pool = new ObjectPool<AudioSource>(_audioSourcePrefab.GetComponent<AudioSource>(), transform, _poolSize, 100);
        }

        public AudioSource GetAudioSource()
        {
            return _pool.Get();
        }

        public void ReturnAudioSource(AudioSource source)
        {
            source.Stop();
            _pool.Return(source);
        }

        public void PlayClip(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;

            AudioSource source = GetAudioSource();
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.Play();

            StartCoroutine(ReturnWhenFinished(source, clip.length));
        }

        private System.Collections.IEnumerator ReturnWhenFinished(AudioSource source, float duration)
        {
            yield return new WaitForSeconds(duration);
            ReturnAudioSource(source);
        }
    }
}

