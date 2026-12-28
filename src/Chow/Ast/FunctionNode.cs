using System.Collections.Generic;

namespace Chow.Syntax
{
    /// <summary>Represents a function definition and body.</summary>
    sealed class FunctionNode : Node
    {
        /// <summary>The function's name as written, which is its <c>__name__</c>.</summary>
        public string Name { get; }

        /// <summary>
        /// The variable the statement assigns. It differs from <see cref="Name"/> for a private
        /// name declared inside a class.
        /// </summary>
        public string BindingName { get; }

        /// <summary>List containing each of the function's parameters (empty when none).</summary>
        public List<Node> Params { get; }

        /// <summary>The function's body.</summary>
        public Node Block { get; }

        /// <summary>The scope where the function was defined in the source code.</summary>
        public ScopeType Resolution { get; set; }

        /// <summary>
        /// The names that are local to this function, each once: its parameters in order, then
        /// everything else its body binds. Stamped during semantic analysis, and
        /// <see langword="null"/> until then.
        /// </summary>
        public List<string> LocalNames { get; set; }

        public FunctionNode(string name, string bindingName, List<Node> paramList, Node block, int line)
            : base(line)
        {
            Name = name;
            BindingName = bindingName;
            Params = paramList;
            Block = block;
        }
    }
}
