using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>frozenset()</c>.</summary>
    sealed class BuiltInFrozenSet : SourceBuiltInType
    {
        const string BuiltInName = "frozenset";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.Expected, 0, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            if (args.Length == 0)
            {
                return new SourceValue(new SourceSet(isFrozen: true));
            }

            // frozenset(f) is f itself, as in CPython.
            return args[0].DataType == DataType.FrozenSet
                ? args[0]
                : new SourceValue(SourceSet.FromIterable(args[0], isFrozen: true));
        }
    }
}
