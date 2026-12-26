using System.Collections.Generic;

namespace Chow.SourceData
{
    /// <summary>
    /// A flat variable-binding store linked to an optional parent for LEGB chain walking. Used for both
    /// module-level
    /// scope (no parent) and per-function-call scope (parent = the closure's captured enclosing scope).
    /// Block bodies
    /// share their enclosing scope — Chow matches Python's function-level scoping.
    /// </summary>
    sealed class Scope
    {
        readonly Dictionary<string, SourceValue> _varMap;

        // Null until this scope's first run. The settings are kept in an object of their own
        // because a scope is made for every function call and only the one a run executes
        // against is ever given any: a call's scope carries this one null reference, not the
        // settings themselves.
        RunSettingsHolder _runSettings;

        /// <summary>
        /// The settings of the most recent run against this scope, or <c>null</c> if it has never
        /// been run. Only meaningful on a module-level scope.
        /// </summary>
        public ChowRunSettings? RunSettings
        {
            get
            {
                return _runSettings == null ? (ChowRunSettings?)null : _runSettings.Value;
            }
            set
            {
                if (!value.HasValue)
                {
                    _runSettings = null;
                    return;
                }

                if (_runSettings == null)
                {
                    _runSettings = new RunSettingsHolder();
                }

                _runSettings.Value = value.Value;
            }
        }

        /// <summary>The number of variables bound in this scope. Does not consult <see cref="Parent"/>.</summary>
        public int Count => _varMap.Count;
        
        /// <summary>
        /// The enclosing scope used for LEGB chain walking, or <c>null</c> at the top of the chain.
        /// If there is no parent then the property will be <see langword="null"/>.
        /// </summary>
        public Scope Parent { get; }

        /// <summary>
        /// Creates a scope with the given parent (pass <c>null</c> for the module-level scope).
        /// </summary>
        public Scope(Scope parent = null)
        {
            Parent = parent;
            _varMap = new Dictionary<string, SourceValue>();
        }

        /// <summary>
        /// True if <paramref name="name"/> is bound in this scope. Does not consult
        /// <see cref="Parent"/>.
        /// </summary>
        public bool ContainsVariable(string name)
        {
            return _varMap.ContainsKey(name);
        }

        /// <summary>
        /// Binds <paramref name="name"/> to <paramref name="value"/> in this scope. Creates the
        /// binding if it does not exist; otherwise overwrites it in place.
        /// </summary>
        public void AssignVariableValue(string name, ref SourceValue value)
        {
            _varMap[name] = value;
        }

        /// <summary>
        /// Returns the value bound to <paramref name="name"/> in this scope. Throws if undefined.
        /// </summary>
        public SourceValue GetVariableValue(string name)
        {
            return _varMap[name];
        }

        /// <summary>
        /// Looks up <paramref name="name"/> in this scope with a single dictionary probe.
        /// Does not consult <see cref="Parent"/>.
        /// </summary>
        public bool TryGetVariableValue(string name, out SourceValue value)
        {
            return _varMap.TryGetValue(name, out value);
        }

        sealed class RunSettingsHolder
        {
            public ChowRunSettings Value { get; set; }
        }
    }
}
