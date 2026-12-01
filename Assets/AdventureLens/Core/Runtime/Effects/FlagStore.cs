using System;
using System.Collections.Generic;
using AdventureLens.Core.Content;

namespace AdventureLens.Core.Effects
{
    /// <summary>
    /// Flag values by Forge flag id, typed by the flag's declared type, starting at the declared default.
    /// Kept across a continue (earned flags are never lost). Saving to disk arrives with Step 6.
    /// </summary>
    public sealed class FlagStore
    {
        private readonly Dictionary<string, FlagRecord> _declared = new Dictionary<string, FlagRecord>(StringComparer.Ordinal);
        private readonly Dictionary<string, FlagValue> _values = new Dictionary<string, FlagValue>(StringComparer.Ordinal);

        public event Action<string> Changed;

        public FlagStore(ContentDatabase db)
        {
            if (db?.flags == null) return;
            foreach (var f in db.flags)
            {
                if (f == null) continue;
                if (!string.IsNullOrEmpty(f.id)) _declared[f.id] = f;
                if (!string.IsNullOrEmpty(f.key) && !_declared.ContainsKey(f.key)) _declared[f.key] = f;
            }
        }

        public bool IsDeclared(string idOrKey) => idOrKey != null && _declared.ContainsKey(idOrKey);

        public FlagRecord Declaration(string idOrKey) => idOrKey != null && _declared.TryGetValue(idOrKey, out var f) ? f : null;

        public bool GetBool(string idOrKey)
        {
            var v = Get(idOrKey);
            return v != null && (v.type == FlagType.Bool ? v.boolValue : v.intValue != 0);
        }

        public int GetInt(string idOrKey)
        {
            var v = Get(idOrKey);
            return v == null ? 0 : (v.type == FlagType.Int ? v.intValue : (v.boolValue ? 1 : 0));
        }

        /// <summary>Current value, or the declared default when never set.</summary>
        public FlagValue Get(string idOrKey)
        {
            var decl = Require(idOrKey);
            return _values.TryGetValue(decl.id, out var v) ? v : Copy(decl.defaultValue, decl.type);
        }

        public void Set(string idOrKey, FlagValue value)
        {
            var decl = Require(idOrKey);
            if (value == null || value.type != decl.type)
            {
                throw new InvalidOperationException($"setFlag {decl.key}: value type must be {decl.type}");
            }

            _values[decl.id] = Copy(value, decl.type);
            Changed?.Invoke(decl.id);
        }

        public void Inc(string idOrKey, int by)
        {
            var decl = Require(idOrKey);
            if (decl.type != FlagType.Int)
            {
                throw new InvalidOperationException($"incFlag {decl.key}: only int flags can be incremented");
            }

            var current = GetInt(decl.id);
            _values[decl.id] = new FlagValue { type = FlagType.Int, intValue = current + by };
            Changed?.Invoke(decl.id);
        }

        /// <summary>Back to the declared default.</summary>
        public void Clear(string idOrKey)
        {
            var decl = Require(idOrKey);
            _values.Remove(decl.id);
            Changed?.Invoke(decl.id);
        }

        private FlagRecord Require(string idOrKey)
        {
            if (idOrKey == null || !_declared.TryGetValue(idOrKey, out var decl))
            {
                throw new InvalidOperationException($"Flag \"{idOrKey}\" is not declared in the baked content");
            }

            return decl;
        }

        private static FlagValue Copy(FlagValue v, FlagType type)
        {
            if (v == null) return new FlagValue { type = type };
            return new FlagValue { type = v.type, boolValue = v.boolValue, intValue = v.intValue };
        }
    }
}
