namespace Chow.Syntax
{
    /// <summary>
    /// One name an <c>import</c> or <c>from</c> statement imports, and the variable it is assigned to.
    /// Part of a statement node, not a node itself.
    /// </summary>
    sealed class ImportedName
    {
        /// <summary>
        /// The name to import. For an <c>import</c> statement it is a module's full name, such as
        /// <c>game.player</c>.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// The attribute a <c>from</c> statement reads from the module. It differs from
        /// <see cref="Name"/> for a private name inside a class, which CPython mangles here and not
        /// where it looks for a module of that name.
        /// </summary>
        public string AttributeName { get; }

        /// <summary>The name after <c>as</c>, or <see langword="null"/> if there is none.</summary>
        public string Alias { get; }

        /// <summary>The variable the statement assigns.</summary>
        public string VariableName { get; }

        /// <summary>The scope of <see cref="VariableName"/>, set by semantic analysis.</summary>
        public ScopeType Resolution { get; set; }

        public ImportedName(string name, string attributeName, string alias, string variableName)
        {
            Name = name;
            AttributeName = attributeName;
            Alias = alias;
            VariableName = variableName;
        }
    }
}
