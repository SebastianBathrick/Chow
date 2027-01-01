using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>float()</c>.</summary>
    sealed class BuiltInFloat : SourceBuiltInType
    {
        const string BuiltInName = "float";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.Expected, 0, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            return args.Length == 0
                ? new SourceValue(0.0) : new SourceValue(args[0].ToDouble());
        }
    }
}
