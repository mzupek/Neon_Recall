using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Runs shell EditMode/PlayMode tests and writes a results file for agents.
    /// </summary>
    public static class RunShellTests
    {
        private const string ResultsPath = "TestResults/shell-tests.txt";
        private static StringBuilder _buffer;
        private static TestRunnerApi _api;
        private static Sink _sink;

        [MenuItem("Neon Recall/Shell/Run EditMode Tests")]
        public static void RunEditMode()
        {
            Run(TestMode.EditMode, "NeonRecall.EditModeTests");
        }

        [MenuItem("Neon Recall/Shell/Run PlayMode Tests")]
        public static void RunPlayMode()
        {
            Run(TestMode.PlayMode, "NeonRecall.PlayModeTests");
        }

        /// <summary>Batch/agent entry: PlayMode ResultsScreen* tests only.</summary>
        public static void RunResultsPlayMode()
        {
            Run(TestMode.PlayMode, "NeonRecall.PlayModeTests",
                testNames: new[]
                {
                    "NeonRecall.Tests.PlayMode.ResultsScreenPlayModeTests"
                });
        }

        /// <summary>Batch/agent entry: PlayMode MainMenu* tests only.</summary>
        public static void RunMainMenuPlayMode()
        {
            Run(TestMode.PlayMode, "NeonRecall.PlayModeTests",
                groupNames: new[]
                {
                    "NeonRecall.Tests.PlayMode.MainMenuPlayModeTests"
                });
        }

        /// <summary>Batch/agent entry: PlayMode Gate Drone encounter / battle-flow tests.</summary>
        public static void RunGateDronePlayMode()
        {
            Run(TestMode.PlayMode, "NeonRecall.PlayModeTests",
                groupNames: new[]
                {
                    "NeonRecall.Tests.PlayMode.GateDroneEncounterPlayModeTests"
                });
        }

        public static void Run(TestMode mode, string assemblyName, string[] groupNames = null, string[] testNames = null)
        {
            if (_api != null && _sink != null)
            {
                _api.UnregisterCallbacks(_sink);
            }

            _buffer = new StringBuilder();
            _buffer.AppendLine($"mode={mode} assembly={assemblyName} started={System.DateTime.Now:O}");
            if (groupNames != null) _buffer.AppendLine("groups=" + string.Join(",", groupNames));
            if (testNames != null) _buffer.AppendLine("tests=" + string.Join(",", testNames));
            File.WriteAllText(ResultsPath, _buffer.ToString());

            _api = ScriptableObject.CreateInstance<TestRunnerApi>();
            _sink = new Sink();
            _api.RegisterCallbacks(_sink);
            var filter = new Filter
            {
                testMode = mode,
                assemblyNames = new[] { assemblyName }
            };
            if (groupNames != null && groupNames.Length > 0)
            {
                filter.groupNames = groupNames;
            }
            if (testNames != null && testNames.Length > 0)
            {
                filter.testNames = testNames;
            }
            _api.Execute(new ExecutionSettings(filter));
            Debug.Log($"[RunShellTests] Started {mode} / {assemblyName}");
        }

        private class Sink : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun)
            {
                _buffer?.AppendLine("runStarted");
                Flush();
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                _buffer?.AppendLine($"finished status={result.TestStatus} pass={result.PassCount} fail={result.FailCount} skip={result.SkipCount}");
                Flush();
                Debug.Log($"[RunShellTests] Finished\n{_buffer}");
            }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.HasChildren) return;
                _buffer?.AppendLine($"{result.Test.FullName} => {result.TestStatus} :: {result.Message}");
                Flush();
            }

            private static void Flush()
            {
                if (_buffer == null) return;
                var dir = Path.GetDirectoryName(ResultsPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(ResultsPath, _buffer.ToString());
            }
        }
    }
}

