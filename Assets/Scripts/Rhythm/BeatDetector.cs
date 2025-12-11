using NeonRecall.Utilities;
using UnityEngine;

namespace NeonRecall.Rhythm
{
    /// <summary>
    /// Optional audio-based beat detection for rhythm synchronization.
    /// Can be used to align gameplay with music beats.
    /// </summary>
    public class BeatDetector : MonoBehaviour
    {
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private float _beatThreshold = 0.5f;
        [SerializeField] private float _beatCooldown = 0.3f;

        private float _lastBeatTime = 0f;
        private float[] _spectrumData = new float[1024];

        public event System.Action OnBeatDetected;

        private void Update()
        {
            if (_audioSource == null || !_audioSource.isPlaying) return;

            _audioSource.GetSpectrumData(_spectrumData, 0, FFTWindow.BlackmanHarris);

            float sum = 0f;
            for (int i = 0; i < _spectrumData.Length; i++)
            {
                sum += _spectrumData[i];
            }

            float average = sum / _spectrumData.Length;

            if (average > _beatThreshold && Time.time - _lastBeatTime > _beatCooldown)
            {
                _lastBeatTime = Time.time;
                OnBeatDetected?.Invoke();
                EventBus.PublishBeatDetected();
            }
        }
    }
}

