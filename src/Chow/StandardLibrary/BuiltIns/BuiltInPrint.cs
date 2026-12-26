using System;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>print()</c>, written to <see cref="Console"/>.</summary>
    sealed class BuiltInPrint : SourceBuiltInFunction
    {
        const string Name = "print";

        public override BuiltInSignature Signature { get; } = new BuiltInSignature(Name, BuiltInArity.Any);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            // Match Python: arguments are space-separated and the line is terminated with a single
            // newline. Zero-arg call still emits a blank line.
            if (args.Length == 0)
            {
                Console.WriteLine();
                return SourceValue.None;
            }

            for (var i = 0; i < args.Length; i++)
            {
                if (i > 0)
                {
                    Console.Write(' ');
                }

                Console.Write(args[i].ToString());
            }

            Console.WriteLine();
            return SourceValue.None;
        }
    }
}
