using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>set()</c>.</summary>
    sealed class BuiltInSet : SourceBuiltInType
    {
        const string BuiltInName = "set";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.Expected, 0, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            return args.Length == 0
                ? new SourceValue(new SourceSet(isFrozen: false))
                : new SourceValue(SourceSet.FromIterable(args[0], isFrozen: false));
        }
    }
}
