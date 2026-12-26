using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>int()</c>, without the base argument.</summary>
    sealed class BuiltInInt : SourceBuiltInType
    {
        const string Name = "int";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(Name, BuiltInArity.Takes, 0, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            return args.Length == 0
                ? new SourceValue(0L) : new SourceValue(args[0].ToLong());
        }
    }
}
