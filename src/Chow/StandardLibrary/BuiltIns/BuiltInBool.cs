using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>bool()</c>.</summary>
    sealed class BuiltInBool : SourceBuiltInType
    {
        const string BuiltInName = "bool";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.Expected, 0, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            return args.Length == 0
                ? new SourceValue(false) : new SourceValue(args[0].ToBool());
        }
    }
}
