using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>next()</c>.</summary>
    sealed class BuiltInNext : SourceBuiltInFunction
    {
        const string BuiltInName = "next";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.Expected, 1, 2);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            if (args[0].DataType != DataType.Iterator)
            {
                throw new DataTypeException($"'{DataTypeNames.GetTypeName(args[0])}' object is not an iterator");
            }

            var iterator = (SourceIterator)args[0].ToObject();

            if (iterator.TryMoveNext(out var next))
            {
                return next;
            }

            // Python only raises StopIteration when no default is given.
            return args.Length == 2 ? args[1] : throw new StopIterationException();
        }
    }
}
