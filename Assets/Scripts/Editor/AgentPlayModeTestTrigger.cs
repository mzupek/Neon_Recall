using System.IO;
using UnityEditor;
using UnityEngine;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Agent hook: drop an empty flag file to start filtered PlayMode tests in the open Editor.
    /// Disarms itself; does not leave PlayMode harnesses armed.
    /// </summary>
    public static class AgentPlayModeTestTrigger
    {
        private const string ResultsFlag = "TestResults/run-results-playmode.flag";
        private const string CaptureFlag = "TestResults/run-results-capture.flag";

        [InitializeOnLoadMethod]
        private static void Boot()
        {
            EditorApplication.delayCall += PollOnce;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        private static double _nextPoll;

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5;
            PollOnce();
        }

        private static void PollOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (File.Exists(ResultsFlag))
            {
                try { File.Delete(ResultsFlag); } catch { /* ignore */ }
                Debug.Log("[AgentPlayModeTestTrigger] Running Results PlayMode tests…");
                RunShellTests.RunResultsPlayMode();
                return;
            }

            if (File.Exists(CaptureFlag))
            {
                try { File.Delete(CaptureFlag); } catch { /* ignore */ }
                Debug.Log("[AgentPlayModeTestTrigger] Capturing Results screenshots…");
                ResultsScreenCapture.Run();
            }
        }
    }
}
