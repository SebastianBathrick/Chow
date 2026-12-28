using Chow.Interpreter.VM;

namespace Chow.Bytecode
{
    /// <summary>
    /// Represents a single bytecode instruction, consisting of an operation code and an optional
    /// operand.
    /// </summary>
    readonly struct Instruction
    {
        public const int NoOperand = -1;

        /// <summary>
        /// Additional information that may be required for specific instructions, such as the
        /// index of a constant or variable name. Default value is <see cref="NoOperand"/>,
        /// indicating no operand.
        /// </summary>
        public int Operand { get; }

        /// <summary>
        /// The code mapped to the logic of this instruction found inside the
        /// <see cref="Processor"/>.
        /// </summary>
        public OperationCode Code { get; }

        /// <summary>
        /// Initializes a new instance of the Instruction class with the specified operation code and
        /// optional operand.
        /// </summary>
        /// <param name="code">The operation code that defines the type of instruction to create.</param>
        /// <param name="operand">
        /// The operand value associated with the instruction. Defaults to NoOperand if
        /// not specified.
        /// </param>
        public Instruction(OperationCode code, int operand = NoOperand)
        {
            Code = code;
            Operand = operand;
        }
    }
}
