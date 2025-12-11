namespace NeonRecall.Audio
{
    /// <summary>
    /// Interface for audio playback systems.
    /// </summary>
    public interface IAudioPlayer
    {
        void PlaySFX(UnityEngine.AudioClip clip, float volume = 1f);
        void PlayMusic(UnityEngine.AudioClip clip, bool loop = true);
        void StopMusic();
        void SetVolume(float volume);
    }
}

