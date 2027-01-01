using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>iter()</c>, without the callable-and-sentinel form.</summary>
    sealed class BuiltInIter : SourceBuiltInFunction
    {
        const string BuiltInName = "iter";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.Expected, 1, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            return new SourceValue(IteratorFactory.GetIterator(args[0]));
        }
    }
}
