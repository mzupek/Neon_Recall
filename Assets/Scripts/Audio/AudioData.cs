using UnityEngine;

namespace NeonRecall.Audio
{
    /// <summary>
    /// ScriptableObject for organizing audio clips by world theme.
    /// Contains tile notes, UI sounds, and power-up audio.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioData", menuName = "Neon Recall/Audio/Audio Data")]
    public class AudioData : ScriptableObject
    {
        [Header("Tile Notes")]
        [SerializeField] private AudioClip[] _tileNotes = new AudioClip[81];

        [Header("UI Sounds")]
        [SerializeField] private AudioClip _buttonClick;
        [SerializeField] private AudioClip _buttonHover;
        [SerializeField] private AudioClip _successSound;
        [SerializeField] private AudioClip _failureSound;

        [Header("Power-Up Sounds")]
        [SerializeField] private AudioClip _powerUpCollect;
        [SerializeField] private AudioClip _powerUpActivate;
        [SerializeField] private AudioClip _shieldActivate;

        public AudioClip[] TileNotes => _tileNotes;
        public AudioClip ButtonClick => _buttonClick;
        public AudioClip ButtonHover => _buttonHover;
        public AudioClip SuccessSound => _successSound;
        public AudioClip FailureSound => _failureSound;
        public AudioClip PowerUpCollect => _powerUpCollect;
        public AudioClip PowerUpActivate => _powerUpActivate;
        public AudioClip ShieldActivate => _shieldActivate;

        public AudioClip GetTileNote(int tileIndex)
        {
            if (tileIndex < 0 || tileIndex >= _tileNotes.Length)
                return null;
            return _tileNotes[tileIndex];
        }
    }
}

