using Chow.Code;
using Chow.SourceData;

namespace Chow.Interpreter.Exceptions
{
    class DataTypeException : RuntimeException
    {
        const string ExceptionAlias = "TypeError";

        // Message shape mirrors Python's TypeError wording and type names.
        const string OperandsFormat = "unsupported operand type(s) for {0}: {1}";
        const string OperandTypesFormat = "'{0}' and '{1}'";

        // Both null unless this is the error for two operands.
        readonly string _operatorText;
        readonly string _operandTypes;

        public DataTypeException(string message) : base(ExceptionAlias, message)
        {
        }

        DataTypeException(string operatorText, string operandTypes)
            : base(ExceptionAlias, string.Format(OperandsFormat, operatorText, operandTypes))
        {
            _operatorText = operatorText;
            _operandTypes = operandTypes;
        }

        /// <summary>The error for an operator that two values don't support.</summary>
        public static DataTypeException ForOperands(ref SourceValue l, ref SourceValue r, Operator op)
        {
            return new DataTypeException(
                OperatorStrings.ToSource(op),
                string.Format(
                    OperandTypesFormat,
                    DataTypeNames.GetTypeName(l),
                    DataTypeNames.GetTypeName(r)));
        }

        /// <summary>
        /// Gives the same error for the augmented assignment of its operator, so that <c>x += y</c>
        /// names <c>+=</c>.
        /// </summary>
        /// <returns>False if this isn't an error made by <see cref="ForOperands"/>.</returns>
        public bool TryNameInPlaceOperator(out DataTypeException error)
        {
            error = _operatorText != null ? new DataTypeException(_operatorText + "=", _operandTypes) : null;
            return error != null;
        }
    }
}
