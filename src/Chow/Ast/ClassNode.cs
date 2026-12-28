using System.Collections.Generic;

namespace Chow.Syntax
{
    /// <summary>
    /// Represents a class definition. The body is a block of ordinary statements, which run once,
    /// in a scope of their own, when the <c>class</c> statement does.
    /// </summary>
    sealed class ClassNode : Node
    {
        /// <summary>The class's name as written, which is its <c>__name__</c>.</summary>
        public string ClassName { get; }

        /// <summary>
        /// The variable the statement assigns. It differs from <see cref="ClassName"/> for a
        /// private name declared inside another class.
        /// </summary>
        public string BindingName { get; }

        /// <summary>The statements of the class body.</summary>
        public BlockNode Body { get; }

        /// <summary>The scope the class name is bound in, stamped during semantic analysis.</summary>
        public ScopeType Resolution { get; set; }

        /// <summary>
        /// The names the body binds without declaring them <c>global</c> or <c>nonlocal</c>. A
        /// read of one never looks in an enclosing function. Stamped during semantic analysis, and
        /// <see langword="null"/> until then.
        /// </summary>
        public HashSet<string> LocalNames { get; set; }

        /// <summary>
        /// Where the names a class body reads and assigns by itself (<c>__name__</c>,
        /// <c>__module__</c>, <c>__qualname__</c>, <c>__doc__</c>) live, for each one that isn't a
        /// plain variable of the body: one the body declares <c>global</c> or <c>nonlocal</c>, or
        /// reads from a function around the class. Stamped during semantic analysis, and
        /// <see langword="null"/> when there is none, which is nearly always.
        /// </summary>
        public Dictionary<string, ScopeType> ImplicitNameScopes { get; set; }

        public ClassNode(string className, string bindingName, BlockNode body, int line) : base(line)
        {
            ClassName = className;
            BindingName = bindingName;
            Body = body;
        }
    }
}
