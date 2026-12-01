using System.Collections.Generic;
using AdventureLens.Core.Content;

namespace AdventureLens.Core.Effects
{
    /// <summary>What one run of an effect list did.</summary>
    public sealed class EffectRunReport
    {
        public readonly List<EffectRecord> Applied = new List<EffectRecord>();

        /// <summary>Effects with no handler yet. Each is reported loudly by the caller, never dropped silently.</summary>
        public readonly List<EffectRecord> Deferred = new List<EffectRecord>();
    }

    /// <summary>
    /// A system that owns some effect kinds (the wrist comm: addPad, unlockPower, addPowerCharges,
    /// grantShard). Return true when the effect was applied; false leaves it to the next handler or Deferred.
    /// </summary>
    public interface IEffectHandler
    {
        bool TryApply(EffectRecord effect);
    }

    /// <summary>
    /// Runs an effect list in order through one queue. Step 4 handles the flag effects
    /// (setFlag, incFlag, clearFlag). The rest (stages, encounters, dialogue, scenes, regions,
    /// map, reveal tokens, life) get handlers in Step 6 and are reported as Deferred until then.
    /// </summary>
    public sealed class EffectRunner
    {
        private readonly FlagStore _flags;
        private readonly IEffectHandler[] _handlers;

        public EffectRunner(FlagStore flags, params IEffectHandler[] handlers)
        {
            _flags = flags;
            _handlers = handlers ?? new IEffectHandler[0];
        }

        public static bool IsFlagEffect(EffectKind kind) =>
            kind == EffectKind.SetFlag || kind == EffectKind.IncFlag || kind == EffectKind.ClearFlag;

        public EffectRunReport Run(IList<EffectRecord> effects)
        {
            var report = new EffectRunReport();
            if (effects == null) return report;
            foreach (var e in effects)
            {
                if (e == null) continue;
                if (TryHandlers(e))
                {
                    report.Applied.Add(e);
                    continue;
                }

                switch (e.kind)
                {
                    case EffectKind.SetFlag:
                        _flags.Set(e.targetId, e.value);
                        report.Applied.Add(e);
                        break;
                    case EffectKind.IncFlag:
                        _flags.Inc(e.targetId, e.amount);
                        report.Applied.Add(e);
                        break;
                    case EffectKind.ClearFlag:
                        _flags.Clear(e.targetId);
                        report.Applied.Add(e);
                        break;
                    default:
                        report.Deferred.Add(e);
                        break;
                }
            }

            return report;
        }

        private bool TryHandlers(EffectRecord e)
        {
            foreach (var h in _handlers)
            {
                if (h != null && h.TryApply(e)) return true;
            }

            return false;
        }
    }
}
