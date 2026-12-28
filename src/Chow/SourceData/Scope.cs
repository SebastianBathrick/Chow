using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Chow.Bytecode;

namespace Chow.SourceData
{
    /// <summary>
    /// A flat variable-binding store linked to an optional parent for LEGB chain walking. Used for both
    /// module-level
    /// scope (no parent) and per-function-call scope (parent = the closure's captured enclosing scope).
    /// Block bodies
    /// share their enclosing scope — Chow matches Python's function-level scoping.
    /// <para>
    /// The scope of a function call keeps its variables in slots numbered by the function's
    /// <see cref="LocalSlotTable"/>, which the VM reads and assigns by number. Any other scope keeps
    /// them in a dictionary. The members that take a name work on both, which is how a closure reaches
    /// the variables of the call that made it.
    /// </para>
    /// </summary>
    sealed class Scope
    {
        // Null when the variables are kept in slots.
        readonly Dictionary<string, SourceValue> _varMap;

        // Both null when the variables are kept in _varMap.
        readonly LocalSlotTable _slotTable;
        readonly SourceValue[] _slots;

        // Bit n is set once slot n has been assigned. An unassigned slot holds the default value, which
        // can't be told apart from None.
        ulong _assignedSlots;

        // What only a module-level scope has: null until it is run or takes part in an import. It is
        // kept in an object of its own because a scope is made for every function call, so that a
        // call's scope carries this one null reference and nothing else.
        ModuleLevelData _moduleLevel;

        /// <summary>
        /// The settings of the most recent run against this scope, or <c>null</c> if it has never
        /// been run. An imported module has those of the program that imported it. Only meaningful on
        /// a module-level scope.
        /// </summary>
        public ChowRunSettings? RunSettings
        {
            get
            {
                if (_moduleLevel?.SettingsSource != null)
                {
                    return _moduleLevel.SettingsSource.RunSettings;
                }

                return _moduleLevel != null && _moduleLevel.HasRunSettings
                    ? _moduleLevel.RunSettings
                    : (ChowRunSettings?)null;
            }
            set
            {
                var moduleLevel = GetOrCreateModuleLevelData();
                moduleLevel.RunSettings = value.GetValueOrDefault();
                moduleLevel.HasRunSettings = value.HasValue;
                moduleLevel.SettingsSource = null;
                moduleLevel.HasBuiltIns = value.HasValue && !value.Value.ExcludeBuiltIns;
            }
        }

        /// <summary>
        /// Whether code defined in this scope can use the built-in functions. False until the scope's
        /// first run or import. Only meaningful on a module-level scope.
        /// </summary>
        public bool HasBuiltIns => _moduleLevel != null && _moduleLevel.HasBuiltIns;

        /// <summary>
        /// What this scope needs for imports, or <see langword="null"/> if it isn't a module and has had
        /// none added to it.
        /// </summary>
        public ModuleState ModuleState => _moduleLevel?.ModuleState;

        /// <summary>The number of variables bound in this scope. Does not consult <see cref="Parent"/>.</summary>
        public int Count => HasSlots ? CountAssignedSlots() : _varMap.Count;

        /// <summary>
        /// Whether this scope keeps its variables in slots. A name with no slot is then never bound in
        /// it.
        /// </summary>
        public bool HasSlots => _slots != null;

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

        /// <summary>Creates the scope of a class body, which is known to bind about this many names.</summary>
        public Scope(Scope parent, int variableCount)
        {
            Parent = parent;
            _varMap = new Dictionary<string, SourceValue>(variableCount);
        }

        /// <summary>Creates the scope of one function call.</summary>
        /// <param name="parent">The closure's captured enclosing scope.</param>
        /// <param name="slotTable">
        /// The slots of the function's locals, or <see langword="null"/> to keep them by name.
        /// </param>
        public Scope(Scope parent, LocalSlotTable slotTable)
        {
            Parent = parent;

            if (slotTable == null)
            {
                _varMap = new Dictionary<string, SourceValue>();
                return;
            }

            _slotTable = slotTable;
            _slots = slotTable.Count == 0 ? Array.Empty<SourceValue>() : new SourceValue[slotTable.Count];
        }

        /// <summary>
        /// The scope at the top of the chain, which is this one when it has no <see cref="Parent"/>.
        /// For the scope of a function call it is the module-level scope the function was defined in.
        /// </summary>
        public Scope FindRoot()
        {
            var scope = this;

            while (scope.Parent != null)
            {
                scope = scope.Parent;
            }

            return scope;
        }

        #region Module Methods

        /// <summary>Returns <see cref="ModuleState"/>, creating it if this scope has none yet.</summary>
        public ModuleState GetOrCreateModuleState()
        {
            var moduleLevel = GetOrCreateModuleLevelData();
            return moduleLevel.ModuleState ?? (moduleLevel.ModuleState = new ModuleState());
        }

        /// <summary>
        /// Gives this module the settings of the program importing it, unless it already has some. They
        /// are shared, so it keeps up with the settings of that program's later runs.
        /// </summary>
        /// <param name="importer">The module-level scope of the code that imports this module.</param>
        public void ShareRunSettings(Scope importer)
        {
            var moduleLevel = GetOrCreateModuleLevelData();

            if (moduleLevel.HasRunSettings || moduleLevel.SettingsSource != null)
            {
                return;
            }

            moduleLevel.SettingsSource = importer._moduleLevel?.SettingsSource ?? importer;
            moduleLevel.HasBuiltIns = importer.HasBuiltIns;
        }

        /// <summary>
        /// Hands over the variables themselves, with no copy made. Only for a scope that nothing will
        /// use again, as a class body's is once the class is made of them. Not for a scope with slots.
        /// </summary>
        public Dictionary<string, SourceValue> TakeVariables()
        {
            return _varMap;
        }

        /// <summary>Copies the variables, for <see cref="RestoreVariables"/>. Not for a scope with slots.</summary>
        public Dictionary<string, SourceValue> CopyVariables()
        {
            return new Dictionary<string, SourceValue>(_varMap);
        }

        /// <summary>
        /// Puts the variables back to what they were when <see cref="CopyVariables"/> returned
        /// <paramref name="variables"/>.
        /// </summary>
        public void RestoreVariables(Dictionary<string, SourceValue> variables)
        {
            _varMap.Clear();

            foreach (var variable in variables)
            {
                _varMap.Add(variable.Key, variable.Value);
            }
        }

        /// <summary>Unbinds <paramref name="name"/>, if it is bound. Not for a scope with slots.</summary>
        public void RemoveVariable(string name)
        {
            _varMap.Remove(name);
        }

        ModuleLevelData GetOrCreateModuleLevelData()
        {
            return _moduleLevel ?? (_moduleLevel = new ModuleLevelData());
        }

        #endregion

        #region Slot Methods

        /// <summary>
        /// Whether the local in <paramref name="slot"/> has been assigned. Only for a scope that
        /// <see cref="HasSlots"/>.
        /// </summary>
        public bool IsSlotAssigned(int slot)
        {
            return (_assignedSlots & (1UL << slot)) != 0UL;
        }

        /// <summary>
        /// The value of the local in <paramref name="slot"/>, which must have been assigned: ask
        /// <see cref="IsSlotAssigned"/> first.
        /// </summary>
        public ref readonly SourceValue GetSlotValue(int slot)
        {
            return ref _slots[slot];
        }

        /// <summary>
        /// Whether <paramref name="name"/> is a local of the function this scope is for, assigned or
        /// not. Always false for a scope without slots, which only knows the names bound in it.
        /// </summary>
        public bool HasSlotFor(string name)
        {
            return _slotTable != null && _slotTable.TryGetSlot(name, out _);
        }

        /// <summary>Binds the local in <paramref name="slot"/> to <paramref name="value"/>.</summary>
        public void AssignSlotValue(int slot, ref SourceValue value)
        {
            _slots[slot] = value;
            _assignedSlots |= 1UL << slot;
        }

        int CountAssignedSlots()
        {
            var count = 0;

            // Clears the lowest set bit each time round.
            for (var bits = _assignedSlots; bits != 0UL; bits &= bits - 1UL)
            {
                count++;
            }

            return count;
        }

        bool TryGetAssignedSlot(string name, out int slot)
        {
            return _slotTable.TryGetSlot(name, out slot) && IsSlotAssigned(slot);
        }

        #endregion

        #region Name Methods

        // AssignVariableValue and TryGetVariableValue run for every variable that module code assigns
        // or reads, so each is kept small enough to inline and does its work on slots in a method of
        // its own. Written as one method each, they made module-level loops up to 12% slower on
        // WebAssembly.

        /// <summary>
        /// True if <paramref name="name"/> is bound in this scope. Does not consult
        /// <see cref="Parent"/>.
        /// </summary>
        public bool ContainsVariable(string name)
        {
            return HasSlots ? TryGetAssignedSlot(name, out _) : _varMap.ContainsKey(name);
        }

        /// <summary>
        /// Binds <paramref name="name"/> to <paramref name="value"/> in this scope. Creates the
        /// binding if it does not exist; otherwise overwrites it in place.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AssignVariableValue(string name, ref SourceValue value)
        {
            if (_varMap != null)
            {
                _varMap[name] = value;
                return;
            }

            AssignSlotByName(name, ref value);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void AssignSlotByName(string name, ref SourceValue value)
        {
            // Every name a function binds has a slot, so this is an interpreter bug and not a script's.
            if (!_slotTable.TryGetSlot(name, out var slot))
            {
                throw new InvalidOperationException($"'{name}' has no slot in this scope.");
            }

            AssignSlotValue(slot, ref value);
        }

        /// <summary>
        /// Returns the value bound to <paramref name="name"/> in this scope. Throws if undefined.
        /// </summary>
        public SourceValue GetVariableValue(string name)
        {
            if (!HasSlots)
            {
                return _varMap[name];
            }

            return TryGetAssignedSlot(name, out var slot) ? _slots[slot] : throw new KeyNotFoundException();
        }

        /// <summary>
        /// Looks up <paramref name="name"/> in this scope. Does not consult <see cref="Parent"/>.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetVariableValue(string name, out SourceValue value)
        {
            return _varMap != null
                ? _varMap.TryGetValue(name, out value)
                : TryGetSlotValueByName(name, out value);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool TryGetSlotValueByName(string name, out SourceValue value)
        {
            if (TryGetAssignedSlot(name, out var slot))
            {
                value = _slots[slot];
                return true;
            }

            value = default(SourceValue);
            return false;
        }

        #endregion

        sealed class ModuleLevelData
        {
            public ChowRunSettings RunSettings { get; set; }

            public bool HasRunSettings { get; set; }

            // The scope whose settings an imported module uses in place of its own.
            public Scope SettingsSource { get; set; }

            public ModuleState ModuleState { get; set; }

            // Kept beside the settings because every use of a built-in asks for it, and reading
            // RunSettings copies them all.
            public bool HasBuiltIns { get; set; }
        }
    }
}
