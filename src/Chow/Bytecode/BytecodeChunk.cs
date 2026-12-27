using Chow.Interpreter.VM;
using Chow.SourceData;

namespace Chow.Bytecode
{
    /// <summary>
    /// A compiled unit of bytecode: its instructions, the source line of each, and the constants and
    /// names their operands index. A chunk is made by a <see cref="BytecodeChunkBuilder"/> and never
    /// changes afterwards, which is what lets the same chunk be run any number of times.
    /// </summary>
    sealed class BytecodeChunk
    {
        /// <summary>
        /// A chunk with no instructions, for a <see cref="Processor"/> that only calls a closure.
        /// </summary>
        public static readonly BytecodeChunk Empty = new BytecodeChunkBuilder().Build();

        #region Fields

        readonly int[] _instrLines;

        readonly SourceValue[] _constPool;
        readonly string[] _varNames;

        #endregion

        #region Properties

        /// <summary>
        /// The instructions in execution order. This is the chunk's own array, handed out so a
        /// <see cref="StackFrame"/> can index it directly; nothing may write to it.
        /// </summary>
        public Instruction[] Instructions { get; }

        /// <summary>
        /// The slots of the function's local variables, or <see langword="null"/> when they are kept
        /// by name: in a module's chunk, and in that of a function with more than
        /// <see cref="LocalSlotTable.MaxSlots"/> locals.
        /// </summary>
        public LocalSlotTable LocalSlots { get; }

        /// <summary>
        /// The string a module starts with, which becomes its <c>__doc__</c>. <see langword="null"/>
        /// for a module that starts with anything else, and for a function.
        /// </summary>
        public string Docstring { get; }

        #endregion

        /// <summary>Takes ownership of the arrays: the caller must not keep or change them.</summary>
        public BytecodeChunk(
            Instruction[] instrs,
            int[] instrLines,
            SourceValue[] constPool,
            string[] varNames,
            LocalSlotTable localSlots,
            string docstring)
        {
            Instructions = instrs;
            _instrLines = instrLines;
            _constPool = constPool;
            _varNames = varNames;
            LocalSlots = localSlots;
            Docstring = docstring;
        }

        #region Instruction Methods

        public int GetLineIndex(int instrIdx)
        {
            return _instrLines[instrIdx];
        }

        #endregion

        #region Constant Pool Methods

        public SourceValue ReadConstant(int operand)
        {
            return _constPool[operand];
        }

        #endregion

        #region Variable Name Methods

        public string GetVariableName(int operand)
        {
            return _varNames[operand];
        }

        #endregion
    }
}
