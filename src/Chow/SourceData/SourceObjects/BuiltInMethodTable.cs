using System.Collections.Generic;

namespace Chow.SourceData
{
    /// <summary>
    /// The methods of one built-in type, by name. A type builds its table once, in a static field,
    /// and every object of the type reads the same one. Nothing adds to a table after that, which
    /// is what makes it safe to read from several threads.
    /// </summary>
    /// <remarks>
    /// A name that isn't in an object's table isn't one of its attributes. That alone is what makes
    /// a frozenset immutable: its table leaves out the methods that change a set.
    /// </remarks>
    sealed class BuiltInMethodTable
    {
        readonly string _typeName;

        readonly Dictionary<string, BuiltInMethodDefinition> _definitions =
            new Dictionary<string, BuiltInMethodDefinition>();

        /// <param name="typeName">The type's Python name, which arity errors put before a method's name.</param>
        public BuiltInMethodTable(string typeName)
        {
            _typeName = typeName;
        }

        /// <summary>The method names, in the order they were added. (Python: <c>__dir__</c>)</summary>
        public List<string> Names { get; } = new List<string>();

        /// <summary>
        /// Adds a method whose arity fixes its argument count: <see cref="BuiltInArity.Any"/>,
        /// <see cref="BuiltInArity.NoArguments"/> or <see cref="BuiltInArity.OneArgument"/>.
        /// </summary>
        public void Add(string name, int methodId, BuiltInArity arity)
        {
            Add(new BuiltInSignature(name, arity, _typeName), methodId);
        }

        /// <summary>
        /// Adds a method that accepts between <paramref name="minimum"/> and
        /// <paramref name="maximum"/> arguments, checked as <see cref="BuiltInArity.Expected"/>.
        /// </summary>
        public void Add(string name, int methodId, int minimum, int maximum)
        {
            Add(new BuiltInSignature(name, BuiltInArity.Expected, minimum, maximum, _typeName), methodId);
        }

        public bool TryGetDefinition(string name, out BuiltInMethodDefinition definition)
        {
            return _definitions.TryGetValue(name, out definition);
        }

        void Add(BuiltInSignature signature, int methodId)
        {
            _definitions.Add(signature.Name, new BuiltInMethodDefinition(signature, methodId));
            Names.Add(signature.Name);
        }
    }
}
