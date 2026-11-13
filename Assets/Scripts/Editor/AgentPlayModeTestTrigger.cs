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
        private const string MainMenuFlag = "TestResults/run-mainmenu-playmode.flag";
        private const string MainMenuCaptureFlag = "TestResults/run-mainmenu-capture.flag";
        private const string MainMenuConsoleFlag = "TestResults/run-mainmenu-console.flag";
        private const string GateDroneFlag = "TestResults/run-gatedrone-playmode.flag";
        private const string BattleIntroCaptureFlag = "TestResults/run-battleintro-capture.flag";
        private const string BattleStoryIntroFlag = "TestResults/run-battlestoryintro-capture.flag";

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
                return;
            }

            if (File.Exists(MainMenuFlag))
            {
                try { File.Delete(MainMenuFlag); } catch { /* ignore */ }
                Debug.Log("[AgentPlayModeTestTrigger] Running Main Menu PlayMode tests…");
                RunShellTests.RunMainMenuPlayMode();
                return;
            }

            if (File.Exists(MainMenuCaptureFlag))
            {
                try { File.Delete(MainMenuCaptureFlag); } catch { /* ignore */ }
                Debug.Log("[AgentPlayModeTestTrigger] Capturing Main Menu screenshots…");
                MainMenuScreenCapture.Run();
                return;
            }

            if (File.Exists(MainMenuConsoleFlag))
            {
                try { File.Delete(MainMenuConsoleFlag); } catch { /* ignore */ }
                Debug.Log("[AgentPlayModeTestTrigger] Main Menu console playthrough…");
                MainMenuConsolePlaythrough.Run();
                return;
            }

            if (File.Exists(GateDroneFlag))
            {
                try { File.Delete(GateDroneFlag); } catch { /* ignore */ }
                Debug.Log("[AgentPlayModeTestTrigger] Running Gate Drone PlayMode tests…");
                RunShellTests.RunGateDronePlayMode();
                return;
            }

            if (File.Exists(BattleIntroCaptureFlag))
            {
                try { File.Delete(BattleIntroCaptureFlag); } catch { /* ignore */ }
                Debug.Log("[AgentPlayModeTestTrigger] Capturing Battle Intro VS card…");
                BattleIntroCapture.Run();
                return;
            }

            if (File.Exists(BattleStoryIntroFlag))
            {
                try { File.Delete(BattleStoryIntroFlag); } catch { /* ignore */ }
                Debug.Log("[AgentPlayModeTestTrigger] Capturing Battle Story Intro…");
                BattleStoryIntroCapture.Run();
            }
        }
    }
}
