using System.Collections.Generic;
using AdventureLens.Core.Content;
using AdventureLens.Core.Puzzles;

namespace AdventureLens.Core.Editor.Import
{
    public static partial class ForgeV3Importer
    {
        private sealed partial class Run
        {
            /// <summary>
            /// Step 4 definition bake: copy each encounter's tuning params onto the encounter as module
            /// params, and let the puzzle module check them, so a typo fails here and not mid-battle.
            /// Encounters whose module has no Unity runtime yet (for example hover_test) are baked unchecked.
            /// </summary>
            private void BakeModuleParams()
            {
                var index = 0;
                foreach (var e in Objects("encounters"))
                {
                    if (index >= Db.encounters.Count)
                    {
                        break;
                    }

                    var rec = Db.encounters[index++];
                    var tuning = string.IsNullOrEmpty(rec.tuningProfileId) ? null : Db.FindTuningProfile(rec.tuningProfileId);
                    rec.moduleParams = tuning != null ? new List<TuningParam>(tuning.parameters) : new List<TuningParam>();

                    if (rec.moduleId == null || !PuzzleModuleRegistry.TryCreate(rec.moduleId, out var module))
                    {
                        continue;
                    }

                    if (tuning == null)
                    {
                        Error(e.Path + ".tuningProfileId", $"a {rec.moduleId} encounter needs a tuning profile with its module params");
                        continue;
                    }

                    var sink = new Sink(this, e.Path + " (tuning profile \"" + tuning.name + "\").params");
                    module.Validate(new ModuleParams(rec.moduleParams), sink);
                    rec.moduleParamsBaked = !sink.HadError;
                }
            }

            private sealed class Sink : IValidationSink
            {
                private readonly Run _run;
                private readonly string _prefix;

                public bool HadError { get; private set; }

                public Sink(Run run, string prefix)
                {
                    _run = run;
                    _prefix = prefix;
                }

                public void Error(string path, string message)
                {
                    HadError = true;
                    _run.Error(Rebase(path), message);
                }

                public void Warn(string path, string message) => _run.Warn(Rebase(path), message);

                private string Rebase(string path)
                {
                    // Module paths start with "params"; show them under the encounter and its tuning profile.
                    return path != null && path.StartsWith("params") ? _prefix + path.Substring("params".Length) : _prefix + "." + path;
                }
            }
        }
    }
}
