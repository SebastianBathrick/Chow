using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>
    /// What Python's <c>min()</c> and <c>max()</c> share: the smallest or largest of one iterable's
    /// items, or of two or more arguments.
    /// </summary>
    abstract class BuiltInMinMax : SourceBuiltInFunction
    {
        readonly bool _findLess;

        protected BuiltInMinMax(string name, bool findLess)
        {
            Signature = new BuiltInSignature(name, BuiltInArity.Expected, 1, BuiltInSignature.Unlimited);
            _findLess = findLess;
        }

        public sealed override BuiltInSignature Signature { get; }

        protected sealed override SourceValue Invoke(SourceValue[] args)
        {
            SourceIterator iterator;

            if (args.Length == 1)
            {
                iterator = IteratorFactory.GetIterator(args[0]);
            }
            else
            {
                var packed = new SourceList();

                foreach (var arg in args)
                {
                    packed.AppendItem(arg);
                }

                iterator = packed.GetIterator();
            }

            if (!iterator.TryMoveNext(out var winner))
            {
                throw new ValueException($"{Signature.Name}() arg is an empty sequence");
            }

            while (iterator.TryMoveNext(out var next))
            {
                var replace = _findLess
                    ? SourceValue.IsLess(winner, next).ToBool()
                    : SourceValue.IsGreater(winner, next).ToBool();

                if (replace)
                {
                    winner = next;
                }
            }

            return winner;
        }
    }
}
