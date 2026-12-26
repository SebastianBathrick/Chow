using System.Runtime.CompilerServices;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.Interpreter.VM;

namespace Chow.SourceData
{
    /// <summary>
    /// Static service class for <see cref="Processor"/> that evaluates <c>|</c>, <c>&amp;</c>, and
    /// <c>^</c> as Python does: bitwise on ints and bools, set algebra on sets and dict keys views, and
    /// for <c>|</c>, dict merge.
    /// </summary>
    static class BitwiseEvaluator
    {
        public static SourceValue Or(ref SourceValue r, ref SourceValue l)
        {
            if (AreIntegers(ref l, ref r))
            {
                return IntegerResult(ref l, ref r, l.ToLong() | r.ToLong());
            }

            if (AreBigIntegers(ref l, ref r))
            {
                return EvaluateBigInteger(Operator.BinaryOr, ref l, ref r);
            }

            if (l.DataType == DataType.Dict && r.DataType == DataType.Dict)
            {
                // PEP 584 merge
                return new SourceValue(SourceDict.Merge((SourceDict)l.ToObject(), (SourceDict)r.ToObject()));
            }

            if (SourceSet.IsAnySet(l) && SourceSet.IsAnySet(r))
            {
                return new SourceValue(((SourceSet)l.ToObject()).Or((SourceSet)r.ToObject()));
            }

            if (IsEitherKeysView(ref l, ref r))
            {
                return new SourceValue(SourceDictKeys.Or(l, r));
            }

            throw UnsupportedBinary(ref l, ref r, Operator.BinaryOr);
        }

        public static SourceValue And(ref SourceValue r, ref SourceValue l)
        {
            if (AreIntegers(ref l, ref r))
            {
                return IntegerResult(ref l, ref r, l.ToLong() & r.ToLong());
            }

            if (AreBigIntegers(ref l, ref r))
            {
                return EvaluateBigInteger(Operator.BinaryAnd, ref l, ref r);
            }

            if (SourceSet.IsAnySet(l) && SourceSet.IsAnySet(r))
            {
                return new SourceValue(((SourceSet)l.ToObject()).Intersection(r));
            }

            if (IsEitherKeysView(ref l, ref r))
            {
                return new SourceValue(SourceDictKeys.And(l, r));
            }

            throw UnsupportedBinary(ref l, ref r, Operator.BinaryAnd);
        }

        public static SourceValue Xor(ref SourceValue r, ref SourceValue l)
        {
            if (AreIntegers(ref l, ref r))
            {
                return IntegerResult(ref l, ref r, l.ToLong() ^ r.ToLong());
            }

            if (AreBigIntegers(ref l, ref r))
            {
                return EvaluateBigInteger(Operator.BinaryXor, ref l, ref r);
            }

            if (SourceSet.IsAnySet(l) && SourceSet.IsAnySet(r))
            {
                return new SourceValue(((SourceSet)l.ToObject()).SymmetricDifference(r));
            }

            if (IsEitherKeysView(ref l, ref r))
            {
                return new SourceValue(SourceDictKeys.Xor(l, r));
            }

            throw UnsupportedBinary(ref l, ref r, Operator.BinaryXor);
        }

        // bool is a subclass of int in Python, so ints and bools mix freely. These are the ints
        // that fit in 64 bits, which is all of them in nearly every script.
        static bool AreIntegers(ref SourceValue l, ref SourceValue r)
        {
            return (l.DataType == DataType.Long || l.DataType == DataType.Bool)
                && (r.DataType == DataType.Long || r.DataType == DataType.Bool);
        }

        // Two ints of which at least one is past 64 bits.
        static bool AreBigIntegers(ref SourceValue l, ref SourceValue r)
        {
            return (l.DataType == DataType.BigInt || r.DataType == DataType.BigInt)
                && IsInteger(l.DataType)
                && IsInteger(r.DataType);
        }

        // BigInteger's | & ^ treat a negative number as Python does, as two's complement with the
        // sign carried on without end. Out of line so that Or, And and Xor have no BigInteger
        // local: see the remarks on PythonInt.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static SourceValue EvaluateBigInteger(Operator op, ref SourceValue l, ref SourceValue r)
        {
            var left = l.ToBigInteger();
            var right = r.ToBigInteger();

            switch (op)
            {
                case Operator.BinaryOr:  return new SourceValue(left | right);
                case Operator.BinaryAnd: return new SourceValue(left & right);
                case Operator.BinaryXor: return new SourceValue(left ^ right);
                default: throw new UnreachableException(nameof(EvaluateBigInteger));
            }
        }

        static bool IsInteger(DataType dataType)
        {
            return dataType == DataType.Long || dataType == DataType.Bool || dataType == DataType.BigInt;
        }

        // bool's own & | ^ return a bool only when both operands are bools: True & 1 is 1.
        static SourceValue IntegerResult(ref SourceValue l, ref SourceValue r, long result)
        {
            return l.DataType == DataType.Bool && r.DataType == DataType.Bool
                ? new SourceValue(result != 0)
                : new SourceValue(result);
        }

        // A keys view takes any iterable on either side, so the right operand's view handles
        // `[1, 2] - d.keys()` once the left operand declines.
        static bool IsEitherKeysView(ref SourceValue l, ref SourceValue r)
        {
            return l.DataType == DataType.DictKeys || r.DataType == DataType.DictKeys;
        }

        static DataTypeException UnsupportedBinary(ref SourceValue l, ref SourceValue r, Operator op)
        {
            // Message shape mirrors Python's TypeError wording and type names.
            return new DataTypeException(
                $"unsupported operand type(s) for {OperatorStrings.ToSource(op)}: "
                + $"'{DataTypeNames.GetTypeName(l)}' and '{DataTypeNames.GetTypeName(r)}'");
        }
    }
}
