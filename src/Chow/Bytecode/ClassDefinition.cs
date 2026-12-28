namespace Chow.Bytecode
{
    /// <summary>
    /// Compile-time-only representation of a class, mirroring <see cref="FunctionDefinition"/>.
    /// Stored as a constant in the parent <c>BytecodeChunk</c> and consumed by the
    /// <c>BeginClass</c> op at runtime, which runs <see cref="BodyChunk"/> in a scope of its own.
    /// The body's last instruction, <c>BuildClass</c>, makes the class of what the body assigned.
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

        /// <summary>The statements of the class body.</summary>
        public BytecodeChunk BodyChunk { get; }

        /// <summary>
        /// How many names the body binds, counting the ones every class body gets. Sizes the body's
        /// scope, so it need not be exact.
        /// </summary>
        public int VariableCount { get; }

        public ClassDefinition(string name, BytecodeChunk bodyChunk, int variableCount)
        {
            Name = name;
            BodyChunk = bodyChunk;
            VariableCount = variableCount;
        }
    }
}
