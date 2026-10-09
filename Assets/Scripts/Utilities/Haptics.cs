using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace NeonRecall.Utilities
{
    /// <summary>
    /// Cross-platform haptic feedback helper.
    /// iOS: light impact via native UIImpactFeedbackGenerator plugin (Assets/Plugins/iOS/HapticFeedback.mm).
    /// Android: falls back to the standard device vibration.
    /// Editor and other platforms: no-op.
    /// </summary>
    public static class Haptics
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void _PlayHapticLight();
#endif

        /// <summary>
        /// Plays a light "button press" haptic tick.
        /// </summary>
        public static void LightTap()
        {
#if UNITY_IOS && !UNITY_EDITOR
            _PlayHapticLight();
#elif UNITY_ANDROID && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}
