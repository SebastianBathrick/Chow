using System.Collections.Generic;

namespace Chow.Syntax
{
    sealed class NonLocalNode : Node
    {
        public List<string> VariableNames { get; }

        /// <summary>
        /// The names as the source spells them, which an error about the declaration's place shows.
        /// Differs from <see cref="VariableNames"/> only for a private name in a class, and is the
        /// same list when the statement has none.
        /// </summary>
        public List<string> WrittenNames { get; }

        public NonLocalNode(List<string> varNames, List<string> writtenNames, int line) : base(line)
        {
            VariableNames = varNames;
            WrittenNames = writtenNames;
        }
    }
}
