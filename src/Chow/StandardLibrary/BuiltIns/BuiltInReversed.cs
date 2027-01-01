using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>reversed()</c>.</summary>
    sealed class BuiltInReversed : SourceBuiltInType
    {
        const string BuiltInName = "reversed";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.Expected, 1, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            return new SourceValue(IteratorFactory.GetReversedIterator(args[0]));
        }
    }
}
