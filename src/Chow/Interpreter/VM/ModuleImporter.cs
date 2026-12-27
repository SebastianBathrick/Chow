using System.Collections.Generic;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.Interpreter.VM
{
    /// <summary>
    /// Finds and loads modules for the import instructions of one <see cref="Processor"/>. A module's
    /// code runs as a frame on the <see cref="CallStack"/>: whichever method starts one returns false,
    /// and the instruction that called it is executed again once that frame has ended. So nothing here
    /// calls itself or the processor, however deeply modules import each other.
    /// </summary>
    sealed class ModuleImporter
    {
        const char ModuleNameSeparator = '.';

        readonly CallStack _callStack;

        // The modules whose code is running, the innermost last.
        readonly Stack<UnfinishedImport> _unfinishedImports = new Stack<UnfinishedImport>();

        sealed class UnfinishedImport
        {
            public SourceScope Module;

            // Null for a module that isn't in a package.
            public SourceScope Package;
            public ModuleState.AddedModule AddedModule;
            public string Name;

            // Whether a `from package import name` asked for it.
            public bool IsFromImport;

            // What to put back if the module's code fails.
            public Dictionary<string, SourceValue> VariablesBefore;

            // The value of the last expression statement before the import, which one in the module's
            // code would otherwise replace.
            public SourceValue ExpressionResultBefore;
        }

        public ModuleImporter(CallStack callStack)
        {
            _callStack = callStack;
        }

        #region Import Methods

        /// <summary>
        /// Loads the module called <paramref name="fullName"/> if it isn't loaded, after each of the
        /// packages it is in that isn't loaded either.
        /// </summary>
        /// <param name="fullName">The name as the import statement gives it, such as <c>game.player</c>.</param>
        /// <param name="expressionResult">The value of the last expression statement to run.</param>
        /// <param name="module">The module, once it is loaded.</param>
        /// <returns>
        /// False if the code of the module, or of a package it is in, has been started and has to finish
        /// first.
        /// </returns>
        public bool TryImport(string fullName, ref SourceValue expressionResult, out SourceScope module)
        {
            var importRoot = ModuleState.FindImportRoot(_callStack.GlobalScope);
            var nameEnd = fullName.IndexOf(ModuleNameSeparator);
            var name = nameEnd < 0 ? fullName : fullName.Substring(0, nameEnd);

            if (!TryFindTopLevelModule(importRoot, name, out module, out var addedModule))
            {
                throw new ModuleNotFoundException($"No module named '{name}'");
            }

            if (nameEnd < 0)
            {
                return TryLoad(module, name, null, addedModule, ref expressionResult);
            }

            // A package isn't loaded for the sake of a module in it that already is, which happens once
            // the package has failed after importing that module.
            var loadedNameEnd = FindEndOfLoadedName(fullName, nameEnd, module, addedModule);

            if (loadedNameEnd < nameEnd && !TryLoad(module, name, null, addedModule, ref expressionResult))
            {
                return false;
            }

            while (nameEnd < fullName.Length)
            {
                var nameStart = nameEnd + 1;
                nameEnd = FindNameEnd(fullName, nameStart);
                name = fullName.Substring(nameStart, nameEnd - nameStart);

                var package = module;
                var isLoaded = nameEnd <= loadedNameEnd;

                if (!StateOf(package).TryGetAddedModule(name, out addedModule) || !isLoaded && !package.IsPackage)
                {
                    throw CreateModuleNotFoundError(fullName, nameStart, nameEnd, package);
                }

                module = addedModule.Module;

                if (!isLoaded && !TryLoad(module, name, package, addedModule, ref expressionResult))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Loads the module <paramref name="name"/> of <paramref name="package"/> for a
        /// <c>from package import name</c>, if the package has no attribute of that name yet and has
        /// such a module. If it has neither, <see cref="ImportFrom"/> raises the error.
        /// </summary>
        /// <returns>False if the module's code has been started and has to finish first.</returns>
        public bool TryImportSubmodule(SourceScope package, string name, ref SourceValue expressionResult)
        {
            if (!package.IsPackage
                || package.InternalInternalScope.ContainsVariable(name)
                || !StateOf(package).TryGetAddedModule(name, out var addedModule))
            {
                return true;
            }

            if (!TryLoad(addedModule.Module, name, package, addedModule, ref expressionResult))
            {
                _unfinishedImports.Peek().IsFromImport = true;
                return false;
            }

            return TryLoadOutermostPackage(package, ref expressionResult);
        }

        /// <summary>
        /// What <c>from module import name</c> assigns: the module's attribute of that name, or else a
        /// module in it that has been loaded, or is being loaded, without having become an attribute.
        /// </summary>
        public static SourceValue ImportFrom(SourceScope module, string name)
        {
            if (module.TryGetAttribute(name, out var value))
            {
                return value;
            }

            return StateOf(module).TryGetAddedModule(name, out var addedModule) && addedModule.IsLoadedOrLoading
                ? new SourceValue(addedModule.Module)
                : throw module.CreateCannotImportNameError(name);
        }

        #endregion

        #region Unfinished Import Methods

        /// <summary>
        /// Ends the import whose code has just run to its end, and goes back to the code that asked for
        /// it.
        /// </summary>
        /// <returns>False if no import is unfinished, which means that the run itself has ended.</returns>
        public bool TryFinishImport(ref SourceValue expressionResult)
        {
            if (_unfinishedImports.Count == 0)
            {
                return false;
            }

            var import = _unfinishedImports.Pop();
            _callStack.ExitFunctionCall();
            expressionResult = import.ExpressionResultBefore;

            StateOf(import.Module).Status = ModuleStatus.Imported;
            MarkLoaded(import.Module, import.Name, import.Package, import.AddedModule);

            if (import.IsFromImport)
            {
                TryLoadOutermostPackage(import.Package, ref expressionResult);
            }

            return true;
        }

        /// <summary>
        /// After an error, puts every module whose code hadn't finished back to how it was before its
        /// import, so that the next import starts it again. Modules that had finished stay loaded.
        /// </summary>
        public void UndoUnfinishedImports()
        {
            while (_unfinishedImports.Count != 0)
            {
                var import = _unfinishedImports.Pop();
                import.Module.InternalInternalScope.RestoreVariables(import.VariablesBefore);
                StateOf(import.Module).Status = ModuleStatus.NotImported;
            }
        }

        #endregion

        #region Loading Methods

        // For `from a.b import c`, CPython runs `__import__('a.b.c')`, which returns a, and so imports a
        // once c is loaded. It makes a difference only if a failed after it had imported a.b.
        bool TryLoadOutermostPackage(SourceScope package, ref SourceValue expressionResult)
        {
            var packageName = StateOf(package).FullName;
            var nameEnd = packageName.IndexOf(ModuleNameSeparator);

            if (nameEnd < 0)
            {
                return true;
            }

            var name = packageName.Substring(0, nameEnd);
            var importRoot = ModuleState.FindImportRoot(_callStack.GlobalScope);

            // There is none by that name if the host added the package under different ones.
            return !TryFindTopLevelModule(importRoot, name, out var module, out var addedModule)
                || TryLoad(module, name, null, addedModule, ref expressionResult);
        }

        // Gives no addedModule for the import root itself, which isn't added to anything.
        static bool TryFindTopLevelModule(
            Scope importRoot, string name, out SourceScope module, out ModuleState.AddedModule addedModule)
        {
            var rootState = importRoot.ModuleState;

            if (rootState != null)
            {
                // A module in a package can only be imported through the package.
                var isPackage = rootState.Module != null && rootState.Module.IsPackage;

                if (!isPackage && rootState.TryGetAddedModule(name, out addedModule))
                {
                    module = addedModule.Module;
                    return true;
                }

                if (rootState.Module != null && rootState.FullName == name)
                {
                    module = rootState.Module;
                    addedModule = null;
                    return true;
                }
            }

            module = null;
            addedModule = null;
            return false;
        }

        // The end of the longest name in fullName, from its start, that is the name of a loaded module, or
        // 0 if there is none. The first name ends at nameEnd.
        static int FindEndOfLoadedName(
            string fullName, int nameEnd, SourceScope module, ModuleState.AddedModule addedModule)
        {
            var loadedNameEnd = 0;

            while (true)
            {
                // Null for the import root, which has a status and nothing else to go by.
                if (addedModule != null ? addedModule.IsLoadedOrLoading : StateOf(module).Status != ModuleStatus.NotImported)
                {
                    loadedNameEnd = nameEnd;
                }

                if (nameEnd == fullName.Length)
                {
                    return loadedNameEnd;
                }

                var nameStart = nameEnd + 1;
                nameEnd = FindNameEnd(fullName, nameStart);

                if (!StateOf(module).TryGetAddedModule(
                    fullName.Substring(nameStart, nameEnd - nameStart), out addedModule))
                {
                    return loadedNameEnd;
                }

                module = addedModule.Module;
            }
        }

        static int FindNameEnd(string fullName, int nameStart)
        {
            var separatorIdx = fullName.IndexOf(ModuleNameSeparator, nameStart);
            return separatorIdx < 0 ? fullName.Length : separatorIdx;
        }

        // Returns false if the module's code has been started. A module that is still being imported
        // counts as loaded, which is what ends a circular import.
        bool TryLoad(
            SourceScope module,
            string name,
            SourceScope package,
            ModuleState.AddedModule addedModule,
            ref SourceValue expressionResult)
        {
            var state = StateOf(module);

            if (state.Status == ModuleStatus.Importing || addedModule != null && addedModule.IsLoadedOrLoading)
            {
                return true;
            }

            if (state.Status == ModuleStatus.NotImported)
            {
                Prepare(module, name, package);

                if (state.Program != null)
                {
                    Start(module, name, package, addedModule, ref expressionResult);
                    return false;
                }

                state.Status = ModuleStatus.Imported;
            }

            MarkLoaded(module, name, package, addedModule);
            return true;
        }

        void Prepare(SourceScope module, string name, SourceScope package)
        {
            var scope = module.InternalInternalScope;
            var importer = _callStack.GlobalScope;
            var importRoot = ModuleState.FindImportRoot(importer);

            // The names it was given when it was added are out of date if its package was renamed since.
            module.SetModuleName(name, package == null ? string.Empty : StateOf(package).FullName);
            scope.ShareRunSettings(importer);

            if (importRoot != scope)
            {
                StateOf(module).ImportParent = importRoot;
            }
        }

        void Start(
            SourceScope module,
            string name,
            SourceScope package,
            ModuleState.AddedModule addedModule,
            ref SourceValue expressionResult)
        {
            var scope = module.InternalInternalScope;
            var state = StateOf(module);

            _unfinishedImports.Push(new UnfinishedImport
            {
                Module = module,
                Package = package,
                AddedModule = addedModule,
                Name = name,
                VariablesBefore = scope.CopyVariables(),
                ExpressionResultBefore = expressionResult
            });

            state.Status = ModuleStatus.Importing;
            module.SetDocstring();
            _callStack.EnterModule(state.Program, scope);
        }

        // A module becomes an attribute of its package the first time it is loaded from it, and only
        // then: a later import doesn't undo what a script has assigned to that attribute.
        static void MarkLoaded(
            SourceScope module,
            string name,
            SourceScope package,
            ModuleState.AddedModule addedModule)
        {
            if (addedModule == null)
            {
                return;
            }

            addedModule.IsLoaded = true;

            if (package != null)
            {
                var value = new SourceValue(module);
                package.InternalInternalScope.AssignVariableValue(name, ref value);
            }
        }

        static ModuleState StateOf(SourceScope module)
        {
            return module.InternalInternalScope.ModuleState;
        }

        static ModuleNotFoundException CreateModuleNotFoundError(
            string fullName, int nameStart, int nameEnd, SourceScope package)
        {
            var missingName = fullName.Substring(0, nameEnd);

            return package.IsPackage
                ? new ModuleNotFoundException($"No module named '{missingName}'")
                : new ModuleNotFoundException(
                    $"No module named '{missingName}'; '{fullName.Substring(0, nameStart - 1)}' is not a package");
        }

        #endregion
    }
}
