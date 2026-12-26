using System;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>round()</c>.</summary>
    sealed class BuiltInRound : SourceBuiltInFunction
    {
        const string Name = "round";
        const string MissingNumberError = "round() missing required argument 'number' (pos 1)";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(Name, BuiltInArity.Takes, 0, 2);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            // CPython declares round's parameters by name, so it reports a missing number by its
            // name and not as a count. That is why the signature's minimum is 0.
            if (args.Length == 0)
            {
                throw new DataTypeException(MissingNumberError);
            }

            var number = args[0].ToDouble();

            if (args.Length == 1)
            {
                return new SourceValue((long)Math.Round(number, MidpointRounding.ToEven));
            }

            var ndigits = (int)args[1].ToLong();
            return new SourceValue(Math.Round(number, ndigits, MidpointRounding.ToEven));
        }
    }
}
