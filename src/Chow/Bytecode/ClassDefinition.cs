namespace Chow.Bytecode
{
    /// <summary>
    /// Compile-time-only representation of a class, mirroring <see cref="FunctionDefinition"/>.
    /// Stored as a constant in the parent <c>BytecodeChunk</c> and consumed by the
    /// <c>BeginClass</c> op at runtime, which runs <see cref="BodyChunk"/> in a scope of its own.
    /// The body's last instruction, <c>BuildClass</c>, makes the class of what the body assigned.
    /// The definition stays on the value stack between the two.
    /// <para>
    /// (CPython: compiler_class) A class body starts by assigning <c>__module__</c>,
    /// <c>__qualname__</c> and, if it has a docstring, <c>__doc__</c>. Here <c>BeginClass</c> and
    /// <c>BuildClass</c> do that themselves from this definition, which costs a class statement far
    /// fewer instructions and dictionary operations. Only a body that sends one of those names
    /// elsewhere sets them with instructions (<see cref="IsSetByInstructions"/>).
    /// </para>
    /// </summary>
    sealed class ClassDefinition
    {
        /// <summary>
        /// The operand of <c>BeginClass</c> and <c>PushNewSourceFunction</c> when the statement is
        /// in a class body. A class body's scope is never the scope around anything: what is
        /// declared in it sees the scope around the class.
        /// </summary>
        public const int DeclaredInClassBody = 1;

        /// <summary>The class name as written in source.</summary>
        public string Name { get; }

        /// <summary>The name with the classes and functions around it, such as <c>Outer.Inner</c>.</summary>
        public string QualifiedName { get; }

        /// <summary>The string the body starts with, or <see langword="null"/>.</summary>
        public string Docstring { get; }

        /// <summary>The statements of the class body.</summary>
        public BytecodeChunk BodyChunk { get; }

        /// <summary>
        /// How many names the body binds, counting the ones every class body gets. Sizes the body's
        /// scope, so it need not be exact.
        /// </summary>
        public int VariableCount { get; }

        /// <summary>
        /// True when the body declares <c>__module__</c>, <c>__qualname__</c>, <c>__doc__</c> or
        /// <c>__name__</c> global or nonlocal, or reads one from a function around the class. Its
        /// chunk then starts with the instructions that assign them, and the VM sets none.
        /// </summary>
        public bool IsSetByInstructions { get; }

        /// <summary>
        /// True when the body's own code may read or assign <c>__qualname__</c>, so the body needs
        /// it as a variable and may have changed it. May be true for a body that doesn't.
        /// </summary>
        public bool BodyNamesQualifiedName { get; }

        /// <summary>
        /// True when the body's own code may assign <c>__doc__</c>. May be true for a body that
        /// doesn't.
        /// </summary>
        public bool BodyNamesDoc { get; }

        public ClassDefinition(
            string name,
            string qualifiedName,
            string docstring,
            BytecodeChunk bodyChunk,
            int variableCount,
            bool isSetByInstructions,
            bool bodyNamesQualifiedName,
            bool bodyNamesDoc)
        {
            Name = name;
            QualifiedName = qualifiedName;
            Docstring = docstring;
            BodyChunk = bodyChunk;
            VariableCount = variableCount;
            IsSetByInstructions = isSetByInstructions;
            BodyNamesQualifiedName = bodyNamesQualifiedName;
            BodyNamesDoc = bodyNamesDoc;
        }
    }
}
