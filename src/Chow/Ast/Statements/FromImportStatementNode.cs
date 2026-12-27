using System.Collections.Generic;

namespace Chow.Syntax
{
    /// <summary>A <c>from a.b import c, d as e</c> statement.</summary>
    sealed class FromImportStatementNode : Node
    {
        /// <summary>The full name of the module the names come from.</summary>
        public string ModuleName { get; }

        public List<ImportedName> Names { get; }

        public FromImportStatementNode(string moduleName, List<ImportedName> names, int line) : base(line)
        {
            ModuleName = moduleName;
            Names = names;
        }
    }
}
