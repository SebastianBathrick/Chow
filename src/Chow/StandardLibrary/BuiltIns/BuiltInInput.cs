using System;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>input()</c>, read from <see cref="Console"/>.</summary>
    sealed class BuiltInInput : SourceBuiltInFunction
    {
        const string Name = "input";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(Name, BuiltInArity.Expected, 0, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            // If there is an argument, then that is considered a prompt
            if (args.Length != 0)
            {
                // The prompt will not end the line
                Console.Write(args[0].ToString());
            }

            var input = Console.ReadLine() ?? string.Empty;
            return new SourceValue(input);
        }
    }
}
