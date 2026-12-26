using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>range()</c>.</summary>
    sealed class BuiltInRange : SourceBuiltInType
    {
        const string Name = "range";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(Name, BuiltInArity.Expected, 1, 3);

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
            if (arg.DataType != DataType.Long)
            {
                throw new DataTypeException(
                    $"'{DataTypeNames.GetTypeName(arg)}' object cannot be interpreted as an integer");
            }

            return arg;
        }
    }
}
