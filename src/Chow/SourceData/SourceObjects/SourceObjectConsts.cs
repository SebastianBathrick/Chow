namespace Chow.SourceData
{
    class SourceObjectConsts
    {
        public const string ChunkAttribute = "chunk";
        public const string EnclosingScopeAttribute = "enclosing";

        // List constants
        public const string ListAppendMethodName = "append";
        public const string ListClearMethodName = "clear";
        public const string ListInsertMethodName = "insert";
        public const string ListPopMethodName = "pop";
        public const string ListRemoveMethodName = "remove";
        public const string ListReverseMethodName = "reverse";

        // Dictionary constants
        public const string DictGetMethodName = "get";
        public const string DictClearMethodName = "clear";
        public const string DictPopMethodName = "pop";
        public const string DictUpdateMethodName = "update";

        // The variables that hold a module's metadata
        public const string ModuleNameVariable = "__name__";
        public const string ModulePackageVariable = "__package__";
        public const string ModulePathVariable = "__path__";
        public const string ModuleDocVariable = "__doc__";
        public const string ModuleFileVariable = "__file__";

        // What a class body sets before its own statements run
        public const string ClassModuleAttribute = "__module__";
        public const string QualifiedNameAttribute = "__qualname__";

        /// <summary>
        /// The <c>__name__</c> of the main script, and the module of a package that
        /// <c>python -m</c> runs.
        /// </summary>
        public const string MainModuleName = "__main__";
    }
}
