using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>str()</c>, without the encoding and errors arguments.</summary>
    sealed class BuiltInStr : SourceBuiltInType
    {
        const string Name = "str";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(Name, BuiltInArity.Takes, 0, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            return args.Length == 0
                ? new SourceValue(string.Empty) : new SourceValue(args[0].ToString());
        }
    }
}
