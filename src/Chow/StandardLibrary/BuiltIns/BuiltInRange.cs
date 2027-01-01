using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>range()</c>.</summary>
    sealed class BuiltInRange : SourceBuiltInType
    {
        const string BuiltInName = "range";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.Expected, 1, 3);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            long start;
            long stop;
            long step;

            switch (args.Length)
            {
                case 1:
                    start = 0;
                    stop = RequireRangeInt(args[0]);
                    step = 1;
                    break;
                case 2:
                    start = RequireRangeInt(args[0]);
                    stop = RequireRangeInt(args[1]);
                    step = 1;
                    break;
                default:
                {
                    start = RequireRangeInt(args[0]);
                    stop = RequireRangeInt(args[1]);
                    step = RequireRangeInt(args[2]);

                    if (step == 0)
                    {
                        throw new ValueException("range() arg 3 must not be zero");
                    }

                    break;
                }
            }

            return new SourceValue(new SourceRange(start, stop, step));
        }

        static long RequireRangeInt(SourceValue arg)
        {
            // A bool is an int in Python: range(True) is range(0, 1).
            if (arg.DataType == DataType.Long || arg.DataType == DataType.Bool)
            {
                return arg.ToLong();
            }

            // CPython's range holds ints of any size. Chow's holds 64-bit ones, and refuses a
            // larger one with the error CPython gives when asked how long such a range is.
            if (arg.DataType == DataType.BigInt)
            {
                throw new OverflowErrorException(PythonInt.SizeError);
            }

            throw new DataTypeException(
                $"'{DataTypeNames.GetTypeName(arg)}' object cannot be interpreted as an integer");
        }
    }
}
