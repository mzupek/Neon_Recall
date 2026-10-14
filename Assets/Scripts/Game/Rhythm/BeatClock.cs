using UnityEngine;

namespace NeonRecall.Game.Rhythm
{
    /// <summary>
    /// Audio-locked beat clock using DSP time for sample-accurate timing.
    /// Provides current beat, phase, and time-to-next-beat from DSP time.
    /// Integrates with AudioManager for synchronized music playback.
    /// </summary>
    public class BeatClock : MonoBehaviour
    {
        [Header("Beat Configuration")]
        [SerializeField] private float _bpm = 120f;
        [Tooltip("Time offset in seconds to align first beat with music (negative = beat comes before music start)")]
        [SerializeField] private float _firstBeatOffset = 0f;
        
        [Header("Debug")]
        [SerializeField] private bool _showDebugLogs = false;

        private double _musicStartDspTime = 0.0;
        private bool _isRunning = false;
        private int _lastBeatIndex = -1;

        // Public properties
        public float BPM => _bpm;
        public bool IsRunning => _isRunning;
        public float BeatInterval => 60f / _bpm;
        
        // Events
        public event System.Action<int> OnBeat; // Fired on each beat with beat index
        public event System.Action OnDownbeat; // Fired on measure downbeats

        private void Update()
        {
            if (!_isRunning) return;

            // Check for beat crossing
            int currentBeatIndex = GetCurrentBeatIndex();
            if (currentBeatIndex != _lastBeatIndex && currentBeatIndex >= 0)
            {
                _lastBeatIndex = currentBeatIndex;
                OnBeat?.Invoke(currentBeatIndex);
                
                // Fire downbeat every 4 beats (assumes 4/4 time)
                if (currentBeatIndex % 4 == 0)
                {
                    OnDownbeat?.Invoke();
                }

                if (_showDebugLogs)
                {
                    Debug.Log($"[BeatClock] Beat {currentBeatIndex} at DSP time {AudioSettings.dspTime:F3}");
                }
            }
        }

        /// <summary>
        /// Starts the beat clock with the given BPM and first-beat offset.
        /// Returns the DSP time when music should start.
        /// </summary>
        public double StartClock(float bpm, float firstBeatOffset, double scheduledStartTime = 0.0)
        {
            _bpm = Mathf.Clamp(bpm, 60f, 240f);
            _firstBeatOffset = firstBeatOffset;
            
            // If no scheduled time provided, start immediately with a small buffer
            if (scheduledStartTime <= 0.0)
            {
                scheduledStartTime = AudioSettings.dspTime + 0.1; // 100ms buffer
            }
            
            _musicStartDspTime = scheduledStartTime;
            _isRunning = true;
            _lastBeatIndex = -1;

            if (_showDebugLogs)
            {
                Debug.Log($"[BeatClock] Started at DSP time {_musicStartDspTime:F3}, BPM={_bpm}, offset={_firstBeatOffset}s, interval={BeatInterval:F3}s");
            }

            return _musicStartDspTime;
        }

        /// <summary>
        /// Stops the beat clock.
        /// </summary>
        public void StopClock()
        {
            _isRunning = false;
            _lastBeatIndex = -1;
            
            if (_showDebugLogs)
            {
                Debug.Log("[BeatClock] Stopped");
            }
        }

        /// <summary>
        /// Gets the current beat index (0-based) since music start.
        /// Returns -1 if music hasn't started yet.
        /// </summary>
        public int GetCurrentBeatIndex()
        {
            if (!_isRunning) return -1;

            double currentTime = AudioSettings.dspTime;
            double timeIntoMusic = currentTime - _musicStartDspTime + _firstBeatOffset;
            
            if (timeIntoMusic < 0.0) return -1;

            return (int)(timeIntoMusic / BeatInterval);
        }

        /// <summary>
        /// Gets the current phase within the current beat (0.0 = on beat, 0.5 = halfway, etc.)
        /// </summary>
        public float GetCurrentBeatPhase()
        {
            if (!_isRunning) return 0f;

            double currentTime = AudioSettings.dspTime;
            double timeIntoMusic = currentTime - _musicStartDspTime + _firstBeatOffset;
            
            if (timeIntoMusic < 0.0) return 0f;

            float beatProgress = (float)((timeIntoMusic % BeatInterval) / BeatInterval);
            return beatProgress;
        }

        /// <summary>
        /// Gets the time in seconds until the next beat.
        /// </summary>
        public float GetTimeUntilNextBeat()
        {
            if (!_isRunning) return 0f;

            float phase = GetCurrentBeatPhase();
            return (1f - phase) * BeatInterval;
        }

        /// <summary>
        /// Gets the DSP time of a specific beat index.
        /// </summary>
        public double GetBeatDspTime(int beatIndex)
        {
            if (!_isRunning) return 0.0;
            
            return _musicStartDspTime + (beatIndex * BeatInterval) - _firstBeatOffset;
        }

        /// <summary>
        /// Gets the DSP time of the next beat.
        /// </summary>
        public double GetNextBeatDspTime()
        {
            int currentBeat = GetCurrentBeatIndex();
            if (currentBeat < 0) currentBeat = 0;
            return GetBeatDspTime(currentBeat + 1);
        }

        /// <summary>
        /// Gets the DSP time of the next downbeat (start of measure).
        /// </summary>
        public double GetNextDownbeatDspTime()
        {
            int currentBeat = GetCurrentBeatIndex();
            if (currentBeat < 0) currentBeat = 0;
            
            int nextDownbeat = ((currentBeat / 4) + 1) * 4;
            return GetBeatDspTime(nextDownbeat);
        }

        /// <summary>
        /// Gets distance in seconds from a given time to the nearest beat.
        /// Negative = before beat, positive = after beat.
        /// </summary>
        public float GetDistanceToNearestBeat(float time)
        {
            if (!_isRunning) return 0f;

            double dspTime = _musicStartDspTime + time;
            double timeIntoMusic = dspTime - _musicStartDspTime + _firstBeatOffset;
            
            if (timeIntoMusic < 0.0) return 0f;

            float timeSinceLastBeat = (float)(timeIntoMusic % BeatInterval);
            float timeUntilNextBeat = BeatInterval - timeSinceLastBeat;
            
            // Return the distance to whichever beat is closer
            if (timeSinceLastBeat < timeUntilNextBeat)
            {
                return -timeSinceLastBeat; // Before the beat (negative)
            }
            else
            {
                return timeUntilNextBeat; // After the beat (positive)
            }
        }

        /// <summary>
        /// Gets the absolute distance in seconds from current time to the nearest beat.
        /// Always positive.
        /// </summary>
        public float GetAbsoluteDistanceToNearestBeat()
        {
            float phase = GetCurrentBeatPhase();
            float distanceForward = (1f - phase) * BeatInterval;
            float distanceBackward = phase * BeatInterval;
            
            return Mathf.Min(distanceForward, distanceBackward);
        }
    }
}
