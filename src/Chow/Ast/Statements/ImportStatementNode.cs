using System.Collections.Generic;

namespace Chow.Syntax
{
    /// <summary>An <c>import a.b, c as d</c> statement.</summary>
    sealed class ImportStatementNode : Node
    {
        public List<ImportedName> Modules { get; }

        public ImportStatementNode(List<ImportedName> modules, int line) : base(line)
        {
            Modules = modules;
        }
    }
}
