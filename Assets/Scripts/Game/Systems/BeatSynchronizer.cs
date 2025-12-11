using UnityEngine;

namespace NeonRecall.Game.Systems
{
    /// <summary>
    /// Maintains global BPM (beats per minute) and provides beat interval timing.
    /// Used by SequencePlayer to synchronize pattern playback with rhythm.
    /// </summary>
    public class BeatSynchronizer : MonoBehaviour
    {
        [SerializeField] private float _bpm = 120f;
        [SerializeField] private bool _useMetronome = false;

        private float _beatInterval;
        private float _nextBeatTime;
        private int _currentBeat = 0;

        public float BPM => _bpm;
        public float BeatInterval => _beatInterval;
        public int CurrentBeat => _currentBeat;

        public event System.Action OnBeat;

        private void Awake()
        {
            CalculateBeatInterval();
        }

        private void Start()
        {
            if (_useMetronome)
            {
                _nextBeatTime = Time.time;
            }
        }

        private void Update()
        {
            if (_useMetronome && Time.time >= _nextBeatTime)
            {
                _nextBeatTime += _beatInterval;
                _currentBeat++;
                OnBeat?.Invoke();
            }
        }

        /// <summary>
        /// Calculates the beat interval in seconds based on current BPM.
        /// </summary>
        public void CalculateBeatInterval()
        {
            _beatInterval = 60f / _bpm;
        }

        /// <summary>
        /// Sets the BPM and recalculates beat interval.
        /// </summary>
        public void SetBPM(float bpm)
        {
            _bpm = Mathf.Clamp(bpm, 60f, 200f);
            CalculateBeatInterval();
        }

        /// <summary>
        /// Gets the time until the next beat.
        /// </summary>
        public float GetTimeUntilNextBeat()
        {
            if (!_useMetronome)
                return _beatInterval;

            float timeUntilBeat = _nextBeatTime - Time.time;
            return timeUntilBeat > 0 ? timeUntilBeat : _beatInterval;
        }

        /// <summary>
        /// Waits for the next beat, then returns the beat interval.
        /// Useful for coroutines that need to sync with beats.
        /// </summary>
        public float WaitForNextBeat()
        {
            if (!_useMetronome)
                return _beatInterval;

            float waitTime = GetTimeUntilNextBeat();
            _nextBeatTime += _beatInterval;
            _currentBeat++;
            OnBeat?.Invoke();
            return waitTime;
        }

        /// <summary>
        /// Resets the beat counter and timing.
        /// </summary>
        public void ResetBeat()
        {
            _currentBeat = 0;
            _nextBeatTime = Time.time;
        }
    }
}

