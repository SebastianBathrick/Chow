using System;
using Chow.Bytecode;
using Chow.Interpreter.Exceptions;
using Chow.StandardLibrary.BuiltIns;

namespace Chow.SourceData
{
    /// <summary>
    /// A module-level scope as a value: one the host made to run code in, or a module. Both hold their
    /// variables in a <see cref="Scope"/>. A module also has a name to import it by, and scripts read
    /// and assign its variables as attributes.
    /// </summary>
    sealed class SourceScope : SourceObject
    {
        const char ModuleNameSeparator = '.';
        public const string ModuleTypeName = "module";

        // An attribute error raised here has no instruction to take a line number from. The Processor
        // adds it.
        const int NoLineNumber = -1;

        public override DataType Type => DataType.Scope;

        public override string TypeName => IsModule ? ModuleTypeName : base.TypeName;

        public override bool HasLength => true;

        public override int Length => InternalInternalScope.Count;

        internal Scope InternalInternalScope
        {
            get;
        }

        /// <summary>Whether this is a module, and not a plain scope.</summary>
        public bool IsModule => InternalInternalScope.ModuleState?.Module != null;

        /// <summary>
        /// Whether other modules can be imported from this one. As in Python, what decides is that it
        /// has a <c>__path__</c>.
        /// </summary>
        public bool IsPackage => IsModule
            && InternalInternalScope.ContainsVariable(SourceObjectConsts.ModulePathVariable);

        /// <summary>
        /// The module's <c>__name__</c>, for error messages. Null if it isn't a string.
        /// </summary>
        string DisplayName => TryGetText(SourceObjectConsts.ModuleNameVariable, out var name)
            ? name
            : InternalInternalScope.ContainsVariable(SourceObjectConsts.ModuleNameVariable)
                ? null
                : SourceObjectConsts.MainModuleName;

        public SourceScope(Scope internalScope)
        {
            InternalInternalScope = internalScope;
        }

        /// <summary>Turns this scope into a module that hasn't been imported yet.</summary>
        /// <param name="program">
        /// The code an import runs, or <see langword="null"/> if the host fills the module in.
        /// </param>
        public void MakeModule(BytecodeChunk program)
        {
            var state = InternalInternalScope.GetOrCreateModuleState();
            state.Module = this;
            state.Program = program;

            SetVariable(SourceObjectConsts.ModuleDocVariable, SourceValue.None);
        }

        /// <summary>Turns this module into a package called <paramref name="name"/>.</summary>
        public void MakePackage(string name)
        {
            ThrowIfNotImportable(name);
            SetVariable(SourceObjectConsts.ModulePathVariable, new SourceValue(new SourceList()));
            SetModuleName(name, string.Empty);
        }

        /// <summary>
        /// Gives the module the name it is imported by, and sets <c>__name__</c> and
        /// <c>__package__</c> to match.
        /// </summary>
        /// <param name="name">The last part of its name.</param>
        /// <param name="packageName">
        /// The full name of the package it is in, or an empty string for none.
        /// </param>
        public void SetModuleName(string name, string packageName)
        {
            var fullName = packageName.Length == 0 ? name : packageName + ModuleNameSeparator + name;

            InternalInternalScope.ModuleState.FullName = fullName;
            SetVariable(SourceObjectConsts.ModuleNameVariable, new SourceValue(fullName));

            // A package counts as being in itself.
            SetVariable(
                SourceObjectConsts.ModulePackageVariable,
                new SourceValue(IsPackage ? fullName : packageName));
        }

        /// <summary>
        /// Sets <c>__name__</c> and <c>__package__</c> as <c>python -m package</c> does for the
        /// package's <c>__main__</c> module.
        /// </summary>
        public void SetMainModuleName(string packageName)
        {
            SetVariable(SourceObjectConsts.ModuleNameVariable, new SourceValue(SourceObjectConsts.MainModuleName));
            SetVariable(SourceObjectConsts.ModulePackageVariable, new SourceValue(packageName));
        }

        /// <summary>
        /// The <c>__main__</c> module added to this one, which runs after it when the host runs a
        /// package. Null if there is none, or this isn't a package.
        /// </summary>
        public SourceScope FindMainModule()
        {
            return IsPackage
                && InternalInternalScope.ModuleState.TryGetAddedModule(SourceObjectConsts.MainModuleName, out var main)
                    ? main.Module
                    : null;
        }

        /// <summary>
        /// Sets <c>__doc__</c> to the string the module's code starts with, if it starts with one.
        /// </summary>
        public void SetDocstring()
        {
            var docstring = InternalInternalScope.ModuleState.Program?.Docstring;

            if (docstring != null)
            {
                SetVariable(SourceObjectConsts.ModuleDocVariable, new SourceValue(docstring));
            }
        }

        #region Item Methods

        // The host's view of the variables. It also reaches the modules added to this scope, which
        // scripts only see once they have imported them.

        public override SourceValue GetItem(SourceValue key)
        {
            var name = GetVariableName(key);

            // Raises KeyNotFoundException for a name that isn't set.
            return TryGetItem(name, out var value) ? value : InternalInternalScope.GetVariableValue(name);
        }

        /// <summary>
        /// Looks up the variable called <paramref name="name"/>, or the module added under that name.
        /// </summary>
        public bool TryGetItem(string name, out SourceValue value)
        {
            if (InternalInternalScope.TryGetVariableValue(name, out value))
            {
                return true;
            }

            var state = InternalInternalScope.ModuleState;

            if (state == null || !state.TryGetAddedModule(name, out var addedModule))
            {
                return false;
            }

            value = new SourceValue(addedModule.Module);
            return true;
        }

        public override void SetItem(SourceValue key, SourceValue value)
        {
            var name = GetVariableName(key);

            if (value.DataType == DataType.Scope && ((SourceScope)value.ToObject()).IsModule)
            {
                AddModule(name, (SourceScope)value.ToObject());
                return;
            }

            InternalInternalScope.ModuleState?.RemoveModule(name);
            InternalInternalScope.AssignVariableValue(name, ref value);
        }

        void AddModule(string name, SourceScope module)
        {
            ThrowIfNotImportable(name);

            var importRoot = ModuleState.FindImportRoot(InternalInternalScope);

            if (importRoot == module.InternalInternalScope)
            {
                throw new ArgumentException($"The module '{name}' can't be added to itself or to a module in it.");
            }

            var moduleState = module.InternalInternalScope.ModuleState;
            moduleState.ImportParent = importRoot;

            // A module that has been imported keeps the name its code ran with.
            if (moduleState.Status == ModuleStatus.NotImported || moduleState.FullName == null)
            {
                module.SetModuleName(
                    name,
                    IsPackage ? InternalInternalScope.ModuleState.FullName ?? string.Empty : string.Empty);
            }

            InternalInternalScope.GetOrCreateModuleState().AddModule(name, module);

            // What had this name before is replaced, and the module isn't visible until it is imported.
            InternalInternalScope.RemoveVariable(name);
        }

        static string GetVariableName(SourceValue key)
        {
            return key.DataType == DataType.Str
                ? key.ToString()
                : throw new DataTypeException($"The key '{key}' is not a str");
        }

        // An import statement couldn't name such a module.
        static void ThrowIfNotImportable(string name)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOf(ModuleNameSeparator) >= 0)
            {
                throw new ArgumentException(
                    $"'{name}' can't be the name of a module: it has to be one name with no '.' in it. "
                    + "Add a module to a package to import it as package.module.");
            }
        }

        #endregion

        #region Attribute Methods

        // A module's attributes are its variables. A plain scope has none.

        public override SourceValue GetAttribute(SourceValue name)
        {
            var attrName = name.ToString();

            return TryGetAttribute(attrName, out var value)
                ? value
                : throw CreateMissingAttributeError(attrName);
        }

        // Checked by length and first character before the text is compared, because every read and
        // assignment of a module's attribute asks.
        static bool IsClassAttribute(string attrName)
        {
            return attrName.Length == TypeObjects.ClassAttribute.Length
                && attrName[0] == '_'
                && attrName == TypeObjects.ClassAttribute;
        }

        public bool TryGetAttribute(string name, out SourceValue value)
        {
            // (CPython: object.__class__) A module's type comes before its variables, as it does for
            // a class. `from m import __class__` reads it here too.
            if (IsClassAttribute(name))
            {
                value = TypeObjects.Of(new SourceValue(this));
                return true;
            }

            if (IsModule)
            {
                return InternalInternalScope.TryGetVariableValue(name, out value);
            }

            value = SourceValue.None;
            return false;
        }

        public override void SetAttribute(SourceValue name, SourceValue value)
        {
            var attrName = name.ToString();

            // Only an instance of a class that a script made can be given another class.
            if (IsClassAttribute(attrName))
            {
                throw TypeObjects.CreateClassAssignmentError(value);
            }

            if (!IsModule)
            {
                throw CreateMissingAttributeError(attrName);
            }

            InternalInternalScope.AssignVariableValue(attrName, ref value);
        }

        // Worded as CPython's module_getattro words it.
        AttributeException CreateMissingAttributeError(string attrName)
        {
            if (!IsModule)
            {
                return new AttributeException(TypeName, attrName, NoLineNumber);
            }

            var name = DisplayName;
            var state = InternalInternalScope.ModuleState;
            string message;

            if (name == null)
            {
                message = $"module has no attribute '{attrName}'";
            }
            else if (state.Status == ModuleStatus.Importing)
            {
                message = $"partially initialized module '{name}' has no attribute '{attrName}' "
                    + "(most likely due to a circular import)";
            }
            else if (state.TryGetAddedModule(attrName, out var addedModule)
                && !addedModule.IsLoaded
                && addedModule.IsLoadedOrLoading)
            {
                message = $"cannot access submodule '{attrName}' of module '{name}' "
                    + "(most likely due to a circular import)";
            }
            else
            {
                message = $"module '{name}' has no attribute '{attrName}'";
            }

            return new AttributeException(TypeName, attrName, NoLineNumber, message);
        }

        #endregion

        /// <summary>
        /// The error for <c>from module import name</c> when there is no such name, worded as CPython's
        /// <c>import_from</c> words it.
        /// </summary>
        public ImportErrorException CreateCannotImportNameError(string name)
        {
            var moduleName = DisplayName ?? "<unknown module name>";

            if (!TryGetText(SourceObjectConsts.ModuleFileVariable, out var file))
            {
                return new ImportErrorException($"cannot import name '{name}' from '{moduleName}' (unknown location)");
            }

            return InternalInternalScope.ModuleState.Status == ModuleStatus.Importing
                ? new ImportErrorException($"cannot import name '{name}' from partially initialized module "
                    + $"'{moduleName}' (most likely due to a circular import) ({file})")
                : new ImportErrorException($"cannot import name '{name}' from '{moduleName}' ({file})");
        }

        public override string ToRepresentation()
        {
            if (!IsModule)
            {
                return base.ToRepresentation();
            }

            // Not its __name__, which a script can change: CPython goes by the name in __spec__.
            var name = InternalInternalScope.ModuleState.FullName ?? DisplayName ?? "?";

            return TryGetText(SourceObjectConsts.ModuleFileVariable, out var file)
                ? $"<module '{name}' from '{file}'>"
                : $"<module '{name}'>";
        }

        void SetVariable(string name, SourceValue value)
        {
            InternalInternalScope.AssignVariableValue(name, ref value);
        }

        bool TryGetText(string variableName, out string text)
        {
            if (InternalInternalScope.TryGetVariableValue(variableName, out var value)
                && value.DataType == DataType.Str)
            {
                text = value.ToString();
                return true;
            }

            text = null;
            return false;
        }
    }
}
