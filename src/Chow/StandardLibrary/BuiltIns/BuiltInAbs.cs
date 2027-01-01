using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>abs()</c>.</summary>
    sealed class BuiltInAbs : SourceBuiltInFunction
    {
        const string BuiltInName = "abs";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.OneArgument);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            var value = args[0];

            switch (value.DataType)
            {
                case DataType.Long:
                {
                    var number = value.ToLong();

                    // Not Math.Abs, which raises an OverflowException for the smallest integer.
                    // Its size is one past the largest, so that one comes back as a bigger int.
                    return number < 0L ? PythonInt.Negate(number) : value;
                }
                case DataType.BigInt:
                    return AbsBigInteger(ref args[0]);
                case DataType.Double:
                    return new SourceValue(Math.Abs(value.ToDouble()));
                case DataType.Bool:
                    return new SourceValue(value.ToBool() ? 1L : 0L);
            }

            throw new DataTypeException($"bad operand type for abs(): '{DataTypeNames.GetTypeName(value)}'");
        }

        // Out of line and by reference so that Invoke has no BigInteger local and makes no copy:
        // see the remarks on PythonInt.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static SourceValue AbsBigInteger(ref SourceValue value)
        {
            return new SourceValue(BigInteger.Abs(value.ToBigInteger()));
        }
    }
}
