using System.Collections.Generic;
using Chow.SourceData;

namespace Chow.Bytecode
{
    /// <summary>
    /// Collects the instructions, constants and names of one chunk while the compiler emits them,
    /// then hands them over as a <see cref="BytecodeChunk"/> that can no longer change.
    /// </summary>
    sealed class BytecodeChunkBuilder
    {
        const int NoOperand = -1;

        #region Fields

        readonly List<Instruction> _instrList = new List<Instruction>();
        readonly List<SourceValue> _constPool = new List<SourceValue>();

        readonly List<string> _varNames = new List<string>();
        readonly List<int> _instrLines = new List<int>();
        readonly LocalSlotTable _localSlots;

        #endregion

        /// <param name="localSlots">
        /// The slots of the function being compiled, or <see langword="null"/> when its variables are
        /// kept by name.
        /// </param>
        public BytecodeChunkBuilder(LocalSlotTable localSlots = null)
        {
            _localSlots = localSlots;
        }

        #region Properties

        public int InstructionCount => _instrList.Count;

        /// <summary>See <see cref="BytecodeChunk.Docstring"/>.</summary>
        public string Docstring { get; set; }

        #endregion

        #region Instruction Methods

        public void Add(OperationCode code, int line, int operand = NoOperand)
        {
            _instrList.Add(new Instruction(code, operand));
            _instrLines.Add(line);
        }

        public void PatchOperand(int insrIdx, int operand)
        {
            _instrList[insrIdx] = new Instruction(_instrList[insrIdx].Code, operand);
        }

        #endregion

        #region Constant Pool Methods

        public int RegisterConstant(SourceValue newConst)
        {
            var constIndex = _constPool.IndexOf(newConst);

            if (constIndex >= 0)
            {
                return constIndex;
            }

            constIndex = _constPool.Count;
            _constPool.Add(newConst);
            return constIndex;
        }

        /// <summary>
        /// Registers an object constant, reusing an existing slot only for the same object. Frozensets
        /// need this: equal sets such as <c>{1, 2, 3}</c> and <c>{True, 2, 3}</c> are distinct constants.
        /// </summary>
        public int RegisterConstantByReference(SourceValue newConst)
        {
            var newObject = newConst.ToObject();

            for (var i = 0; i < _constPool.Count; i++)
            {
                if (ReferenceEquals(_constPool[i].ToObject(), newObject))
                {
                    return i;
                }
            }

            _constPool.Add(newConst);
            return _constPool.Count - 1;
        }

        /// <summary>
        /// Puts another constant in a slot that instructions already refer to. For a frozenset whose
        /// order is only known once the code around it has been compiled.
        /// </summary>
        public void ReplaceConstant(int constIndex, SourceValue newConst)
        {
            _constPool[constIndex] = newConst;
        }

        #endregion

        #region Variable Name Methods

        public int FindVariableName(string name)
        {
            return _varNames.IndexOf(name);
        }

        public int RegisterVariableName(string varName)
        {
            var existing = FindVariableName(varName);

            if (existing >= 0)
            {
                return existing;
            }

            var operand = _varNames.Count;
            _varNames.Add(varName);
            return operand;
        }

        #endregion

        #region Build Methods

        /// <summary>
        /// Copies everything collected so far into a new chunk. The chunk shares nothing with this
        /// builder, so nothing done here afterwards can reach it.
        /// </summary>
        public BytecodeChunk Build()
        {
            return new BytecodeChunk(
                _instrList.ToArray(),
                _instrLines.ToArray(),
                _constPool.ToArray(),
                _varNames.ToArray(),
                _localSlots,
                Docstring);
        }

        #endregion
    }
}
