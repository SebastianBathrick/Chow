using System;
using System.Runtime.CompilerServices;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>round()</c>.</summary>
    sealed class BuiltInRound : SourceBuiltInFunction
    {
        const string Name = "round";
        const string MissingNumberError = "round() missing required argument 'number' (pos 1)";
        const string DigitsTypeErrorFormat = "'{0}' object cannot be interpreted as an integer";
        const string NoRoundMethodErrorFormat = "type {0} doesn't define __round__ method";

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

            if (IsInteger(args[0].DataType))
            {
                return RoundInteger(args);
            }

            // Only a number rounds. Anything else would otherwise be converted to a float first,
            // and round('2.5') is an error in Python.
            if (args[0].DataType != DataType.Double)
            {
                throw new DataTypeException(
                    string.Format(NoRoundMethodErrorFormat, DataTypeNames.GetTypeName(args[0])));
            }

            var number = args[0].ToDouble();

            if (args.Length == 1 || args[1].DataType == DataType.None)
            {
                // The nearest int, of whatever size the float is. An infinity or NaN has none,
                // and is the error int() gives for it.
                return PythonInt.FromDouble(Math.Round(number, MidpointRounding.ToEven));
            }

            if (!IsInteger(args[1].DataType))
            {
                throw new DataTypeException(
                    string.Format(DigitsTypeErrorFormat, DataTypeNames.GetTypeName(args[1])));
            }

            // (CPython: float___round___impl) A digit count past 64 bits is past any digit a
            // float has: rounding to that many places changes nothing, and rounding that many
            // away leaves a zero with the number's sign. An infinity rounds to itself either
            // way, which the product wouldn't give. NaN does too, and the product does give it.
            if (args[1].DataType == DataType.BigInt)
            {
                var isUnchanged = PythonInt.Sign(ref args[1]) > 0 || double.IsInfinity(number);
                return new SourceValue(isUnchanged ? number : 0.0 * number);
            }

            return new SourceValue(PythonFloat.Round(number, args[1].ToLong()));
        }

        // (CPython: long_round) An int is whole already, so it rounds to itself unless digits to
        // the left of the point are rounded away. Worked out in ints throughout: a float can't
        // hold every int above 2**53, and can't hold one past its range at all. Out of line so
        // that Invoke has no BigInteger local: see the remarks on PythonInt.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static SourceValue RoundInteger(SourceValue[] args)
        {
            // bool is a subclass of int: round(True) is 1.
            var number = args[0].ToInteger();

            if (args.Length == 1 || args[1].DataType == DataType.None)
            {
                return number;
            }

            var digits = args[1];

            if (!IsInteger(digits.DataType))
            {
                throw new DataTypeException(
                    string.Format(DigitsTypeErrorFormat, DataTypeNames.GetTypeName(digits)));
            }

            var places = digits.ToBigInteger();

            return places.Sign >= 0
                ? number
                : new SourceValue(PythonInt.RoundToPowerOfTen(number.ToBigInteger(), -places));
        }

        static bool IsInteger(DataType dataType)
        {
            return dataType == DataType.Long || dataType == DataType.Bool || dataType == DataType.BigInt;
        }
    }
}
