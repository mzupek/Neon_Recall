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
    }
}

