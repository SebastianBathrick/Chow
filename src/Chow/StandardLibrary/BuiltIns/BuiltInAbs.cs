using System;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>abs()</c>.</summary>
    sealed class BuiltInAbs : SourceBuiltInFunction
    {
        const string Name = "abs";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(Name, BuiltInArity.OneArgument);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            var value = args[0];

            switch (value.DataType)
            {
                case DataType.Long:
                {
                    var number = value.ToLong();

                    // Not Math.Abs, which raises an OverflowException for the smallest integer.
                    // Negating that one wraps, as integer overflow does everywhere else.
                    return new SourceValue(number < 0L ? unchecked(-number) : number);
                }
                case DataType.Double:
                    return new SourceValue(Math.Abs(value.ToDouble()));
                case DataType.Bool:
                    return new SourceValue(value.ToBool() ? 1L : 0L);
            }

            throw new DataTypeException($"bad operand type for abs(): '{DataTypeNames.GetTypeName(value)}'");
        }
    }
}
