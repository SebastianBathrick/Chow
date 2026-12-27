using System;
using System.Collections.Generic;
using Chow.Bytecode;

namespace Chow.SourceData
{
    enum ModuleStatus : byte
    {
        NotImported,

        /// <summary>
        /// Its code is running. An import that reaches the module again gets it as it is, which is what
        /// lets modules import each other.
        /// </summary>
        Importing,

        Imported
    }

    /// <summary>
    /// What a module-level <see cref="Scope"/> needs for imports: the modules added to it and, when it
    /// is a module itself, how far its own import has got. A scope only has one once either applies.
    /// </summary>
    sealed class ModuleState
    {
        /// <summary>
        /// A module added to a scope or a package. Scripts can't see it until they import it, so it is
        /// kept here and not among the variables.
        /// </summary>
        public sealed class AddedModule
        {
            public SourceScope Module { get; }

            /// <summary>
            /// Whether it has been imported from the package it was added to, which is when it became
            /// an attribute of that package. Kept per package, because one module can be added to
            /// several.
            /// </summary>
            public bool IsLoaded { get; set; }

            /// <summary>
            /// Whether an import finds it without having to load it: it is what Python has in
            /// <c>sys.modules</c>, which includes a module whose code is still running.
            /// </summary>
            public bool IsLoadedOrLoading => IsLoaded
                || Module.InternalInternalScope.ModuleState.Status == ModuleStatus.Importing;

            public AddedModule(SourceScope module)
            {
                Module = module;
            }
        }

        // Null until a module is added.
        Dictionary<string, AddedModule> _addedModules;

        /// <summary>
        /// The module whose variables the scope holds, or <see langword="null"/> for a plain scope that
        /// modules were added to.
        /// </summary>
        public SourceScope Module { get; set; }

        /// <summary>
        /// The code that runs when the module is imported, or <see langword="null"/> for a module the
        /// host fills in.
        /// </summary>
        public BytecodeChunk Program { get; set; }

        public ModuleStatus Status { get; set; }

        /// <summary>
        /// The full name the module is imported by. Its <c>__name__</c> usually matches, but a script
        /// can change that one. Null until the module is added to something.
        /// </summary>
        public string FullName { get; set; }

        /// <summary>
        /// The next scope on the way to the one this module's imports search. Null at the end of the
        /// way. Follow it with <see cref="FindImportRoot"/>.
        /// </summary>
        public Scope ImportParent { get; set; }

        public bool TryGetAddedModule(string name, out AddedModule addedModule)
        {
            addedModule = null;
            return _addedModules != null && _addedModules.TryGetValue(name, out addedModule);
        }

        public void AddModule(string name, SourceScope module)
        {
            if (_addedModules == null)
            {
                _addedModules = new Dictionary<string, AddedModule>();
            }

            _addedModules[name] = new AddedModule(module);
        }

        public void RemoveModule(string name)
        {
            _addedModules?.Remove(name);
        }

        /// <summary>
        /// The scope that imports made by code in <paramref name="scope"/> search: the outermost one it
        /// was added to, or itself.
        /// </summary>
        // ImportParent is only ever pointed at the end of such a chain, and never at the scope that
        // chain starts from, so following it can't go in circles.
        public static Scope FindImportRoot(Scope scope)
        {
            while (scope.ModuleState?.ImportParent != null)
            {
                scope = scope.ModuleState.ImportParent;
            }

            return scope;
        }
    }
}
