using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>len()</c>.</summary>
    sealed class BuiltInLen : SourceBuiltInFunction
    {
        const string BuiltInName = "len";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.OneArgument);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            var value = args[0];

            switch (value.DataType)
            {
                case DataType.Str:
                    return new SourceValue(value.ToString().Length);
                case DataType.Range:
                    return RangeLength((SourceRange)value.ToISourceObject());
                case DataType.List:
                case DataType.Dict:
                case DataType.DictKeys:
                case DataType.DictValues:
                case DataType.Set:
                case DataType.FrozenSet:
                    return new SourceValue(value.ToISourceObject().Length);
            }

            throw new DataTypeException($"object of type '{DataTypeNames.GetTypeName(value)}' has no len()");
        }

        // (CPython: range_len) A range can have more values than any list, so its length is
        // read as a 64-bit count and not through the int every other length is. One with more
        // than 2**63 - 1 values has no length CPython can report either.
        static SourceValue RangeLength(SourceRange range)
        {
            var count = range.Count;

            if (count > long.MaxValue)
            {
                throw new OverflowErrorException(PythonInt.SizeError);
            }

            return new SourceValue((long)count);
        }
    }
}
