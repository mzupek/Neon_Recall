using UnityEngine;

namespace NeonRecall.Game.Audio
{
    /// <summary>
    /// Simple configuration for a background music track.
    /// </summary>
    [CreateAssetMenu(fileName = "MusicTrackConfig", menuName = "Neon Recall/Audio/Music Track Config")]
    public class MusicTrackConfig : ScriptableObject
    {
        [Header("Music Track Info")]
        [Tooltip("The audio clip for this music track")]
        public AudioClip musicClip;
        
        [Tooltip("Display name for this track")]
        public string trackName = "Untitled Track";
        
        [Header("Beat Synchronization")]
        [Tooltip("Tempo in beats per minute (verify with actual track)")]
        [Range(60f, 240f)]
        public float bpm = 120f;
        
        [Tooltip("Time offset in seconds to first beat (negative = beat comes before music start)")]
        [Range(-2f, 2f)]
        public float firstBeatOffset = 0f;
    }
}

