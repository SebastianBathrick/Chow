using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>list()</c>.</summary>
    sealed class BuiltInList : SourceBuiltInType
    {
        const string BuiltInName = "list";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.Expected, 0, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            var result = new SourceList();

            if (args.Length == 0)
            {
                return new SourceValue(result);
            }

            var iterator = IteratorFactory.GetIterator(args[0]);
            while (iterator.TryMoveNext(out var current))
            {
                result.AppendItem(current);
            }

            return new SourceValue(result);
        }
    }
}
