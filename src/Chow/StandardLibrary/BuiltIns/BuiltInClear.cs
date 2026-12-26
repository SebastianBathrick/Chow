using System;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Clears the console. Chow's own: CPython has no <c>clear()</c>.</summary>
    sealed class BuiltInClear : SourceBuiltInFunction
    {
        const string Name = "clear";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(Name, BuiltInArity.NoArguments);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            Console.Clear();
            return SourceValue.None;
        }
    }
}
