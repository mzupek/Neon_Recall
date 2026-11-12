using UnityEngine;

namespace NeonRecall.Shell
{
    public enum InputContext
    {
        Menu,
        World,
        Battle,
        Dialogue
    }

    /// <summary>
    /// MVP: Menu + Battle live. World/Dialogue are stubs for M2.
    /// </summary>
    public static class InputContextService
    {
        public static InputContext Current { get; private set; } = InputContext.Menu;

        public static void SetContext(InputContext context)
        {
            Current = context;
            Debug.Log($"[InputContextService] Context → {context}");
        }

        public static bool AllowsPadInput => Current == InputContext.Battle;

        public static bool AllowsMenuNavigation =>
            Current == InputContext.Menu || Current == InputContext.Dialogue;

        public static void ResetForTests() => Current = InputContext.Menu;
    }
}
