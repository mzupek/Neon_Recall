using UnityEngine;
using UnityEngine.Events;

namespace NeonRecall.Shell
{
    /// <summary>
    /// Legacy alias — prefer <see cref="PadInput"/>. Kept so existing hosts keep compiling.
    /// </summary>
    public class ShellPadInput : PadInput
    {
        // Inherits enable gate, keyboard 1-9, pause, and RaisePadPressed.
    }
}

