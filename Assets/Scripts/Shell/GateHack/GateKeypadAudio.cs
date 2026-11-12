using System;
using UnityEngine;

namespace NeonRecall.Shell.GateHack
{
    /// <summary>
    /// Device-safe keypad tones + press SFX via Resources (no Editor AssetDatabase).
    /// Files live at Resources/Audio/GateKeypad/Tone_01..09 and Keypad_Press.
    /// </summary>
    public static class GateKeypadAudio
    {
        public const string ResourcesFolder = "Audio/GateKeypad";

        public static AudioClip LoadToneOrThrow(int buttonNumber)
        {
            if (buttonNumber < 1 || buttonNumber > 9)
            {
                throw new ArgumentOutOfRangeException(nameof(buttonNumber), buttonNumber, "Expected 1..9");
            }

            string path = $"{ResourcesFolder}/Tone_0{buttonNumber}";
            var clip = Resources.Load<AudioClip>(path);
            if (clip == null)
            {
                throw new InvalidOperationException($"Missing keypad tone Resources/{path}");
            }
            return clip;
        }

        public static AudioClip LoadPressOrThrow()
        {
            string path = $"{ResourcesFolder}/Keypad_Press";
            var clip = Resources.Load<AudioClip>(path);
            if (clip == null)
            {
                throw new InvalidOperationException($"Missing keypad press Resources/{path}");
            }
            return clip;
        }

        public static AudioClip TryLoadTone(int buttonNumber)
        {
            if (buttonNumber < 1 || buttonNumber > 9) return null;
            return Resources.Load<AudioClip>($"{ResourcesFolder}/Tone_0{buttonNumber}");
        }

        public static AudioClip TryLoadPress()
        {
            return Resources.Load<AudioClip>($"{ResourcesFolder}/Keypad_Press");
        }
    }
}
