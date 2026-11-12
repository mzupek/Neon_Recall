using UnityEngine;
using UnityEngine.Events;

namespace NeonRecall.Shell
{
    /// <summary>
    /// Keyboard fallback for a 3x3 pad (keys 1-9 / numpad) plus Esc/P pause.
    /// Mouse/touch on pad tiles is handled by the active battle view.
    /// </summary>
    public class ShellPadInput : MonoBehaviour
    {
        public readonly UnityEvent<int> OnPadPressed = new UnityEvent<int>();
        public readonly UnityEvent OnPausePressed = new UnityEvent();

        private bool _enabled = true;

        public void SetInputEnabled(bool enabled) => _enabled = enabled;

        private void Update()
        {
            if (WasPausePressed())
            {
                OnPausePressed.Invoke();
            }

            if (!_enabled) return;
            if (Time.timeScale <= 0f) return;

            int pad = ReadPadKey();
            if (pad >= 1 && pad <= 9)
            {
                OnPadPressed.Invoke(pad);
            }
        }

        private static bool WasPausePressed()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            // Project uses the legacy input manager; kept for safety.
            return false;
#else
            return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
#endif
        }

        private static int ReadPadKey()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return -1;
#else
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) return 1;
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) return 2;
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) return 3;
            if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) return 4;
            if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) return 5;
            if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) return 6;
            if (Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7)) return 7;
            if (Input.GetKeyDown(KeyCode.Alpha8) || Input.GetKeyDown(KeyCode.Keypad8)) return 8;
            if (Input.GetKeyDown(KeyCode.Alpha9) || Input.GetKeyDown(KeyCode.Keypad9)) return 9;
            return -1;
#endif
        }
    }
}
