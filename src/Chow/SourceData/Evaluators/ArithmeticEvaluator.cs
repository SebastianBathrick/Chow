using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Chow.Code;
using Chow.Interpreter.Exceptions;

namespace Chow.SourceData
{
    class ArithmeticEvaluator
    {
        const int IsDoubleEqualInteger = 0;

        // A .NET string or list counts its items with an int, so no repeat can be longer than this.
        const int MaxSequenceLength = int.MaxValue;

        // Conversion tables are dense 2D arrays indexed by (left, right) DataType so the
        // per-operation lookup is two array indexes instead of hashing a tuple key.
        // A null entry means the operand pair is unsupported for that operator.

        // TODO: Create seperate classes to map conversion rules

        // Python treats bool as a subtype of int; any float operand promotes the whole op to float.
        // A pair of ints is worked out in 64 bits (Long) unless either is past them (BigInt).
        static readonly DataType?[,] NumericConversionMap = BuildConversionMap(
            new[]
            {
                (DataType.Bool, DataType.Bool, DataType.Long),
                (DataType.Bool, DataType.Long, DataType.Long),
                (DataType.Long, DataType.Bool, DataType.Long),
                (DataType.Bool, DataType.Double, DataType.Double),
                (DataType.Double, DataType.Bool, DataType.Double),
                (DataType.Long, DataType.Long, DataType.Long),
                (DataType.Long, DataType.Double, DataType.Double),
                (DataType.Double, DataType.Long, DataType.Double),
                (DataType.Double, DataType.Double, DataType.Double),
                (DataType.BigInt, DataType.BigInt, DataType.BigInt),
                (DataType.BigInt, DataType.Long, DataType.BigInt),
                (DataType.Long, DataType.BigInt, DataType.BigInt),
                (DataType.BigInt, DataType.Bool, DataType.BigInt),
                (DataType.Bool, DataType.BigInt, DataType.BigInt),
                (DataType.BigInt, DataType.Double, DataType.Double),
                (DataType.Double, DataType.BigInt, DataType.Double)
            });

        // Extends numeric pairs with sequence-concatenation pairs valid for `+`.
        static readonly DataType?[,] AdditionConversionMap = BuildConversionMap(
            new[]
            {
                (DataType.Bool, DataType.Bool, DataType.Long),
                (DataType.Bool, DataType.Long, DataType.Long),
                (DataType.Long, DataType.Bool, DataType.Long),
                (DataType.Bool, DataType.Double, DataType.Double),
                (DataType.Double, DataType.Bool, DataType.Double),
                (DataType.Long, DataType.Long, DataType.Long),
                (DataType.Long, DataType.Double, DataType.Double),
                (DataType.Double, DataType.Long, DataType.Double),
                (DataType.Double, DataType.Double, DataType.Double),
                (DataType.BigInt, DataType.BigInt, DataType.BigInt),
                (DataType.BigInt, DataType.Long, DataType.BigInt),
                (DataType.Long, DataType.BigInt, DataType.BigInt),
                (DataType.BigInt, DataType.Bool, DataType.BigInt),
                (DataType.Bool, DataType.BigInt, DataType.BigInt),
                (DataType.BigInt, DataType.Double, DataType.Double),
                (DataType.Double, DataType.BigInt, DataType.Double),
                (DataType.Str, DataType.Str, DataType.Str),
                (DataType.List, DataType.List, DataType.List)
            });

        // Extends numeric pairs with sequence-repetition pairs valid for `*`.
        static readonly DataType?[,] MultiplicationConversionMap = BuildConversionMap(
            new[]
            {
                (DataType.Bool, DataType.Bool, DataType.Long),
                (DataType.Bool, DataType.Long, DataType.Long),
                (DataType.Long, DataType.Bool, DataType.Long),
                (DataType.Bool, DataType.Double, DataType.Double),
                (DataType.Double, DataType.Bool, DataType.Double),
                (DataType.Long, DataType.Long, DataType.Long),
                (DataType.Long, DataType.Double, DataType.Double),
                (DataType.Double, DataType.Long, DataType.Double),
                (DataType.Double, DataType.Double, DataType.Double),
                (DataType.BigInt, DataType.BigInt, DataType.BigInt),
                (DataType.BigInt, DataType.Long, DataType.BigInt),
                (DataType.Long, DataType.BigInt, DataType.BigInt),
                (DataType.BigInt, DataType.Bool, DataType.BigInt),
                (DataType.Bool, DataType.BigInt, DataType.BigInt),
                (DataType.BigInt, DataType.Double, DataType.Double),
                (DataType.Double, DataType.BigInt, DataType.Double),
                (DataType.Str, DataType.Long, DataType.Str),
                (DataType.Str, DataType.Bool, DataType.Str),
                (DataType.Str, DataType.BigInt, DataType.Str),
                (DataType.Long, DataType.Str, DataType.Str),
                (DataType.Bool, DataType.Str, DataType.Str),
                (DataType.BigInt, DataType.Str, DataType.Str),
                (DataType.List, DataType.Long, DataType.List),
                (DataType.List, DataType.Bool, DataType.List),
                (DataType.List, DataType.BigInt, DataType.List),
                (DataType.Long, DataType.List, DataType.List),
                (DataType.Bool, DataType.List, DataType.List),
                (DataType.BigInt, DataType.List, DataType.List)
            });

        public static DataType?[,] BuildConversionMap((DataType left, DataType right, DataType result)[] pairs)
        {
            var size = Enum.GetValues(typeof(DataType)).Length;
            var map = new DataType?[size, size];

            foreach (var (left, right, result) in pairs)
            {
                map[(int)left, (int)right] = result;
            }

            return map;
        }

        public static SourceValue Add(ref SourceValue r, ref SourceValue l)
        {
            switch (GetConversionDataType(AdditionConversionMap, ref l, ref r, Operator.Add))
            {
                case DataType.Long:   return PythonInt.Add(l.ToLong(), r.ToLong());
                case DataType.BigInt: return EvaluateBigInteger(Operator.Add, ref l, ref r);
                case DataType.Double: return new SourceValue(l.ToDouble() + r.ToDouble());

                // Python overloads `+` for sequence concatenation; strings keep string results.
                case DataType.Str:    return new SourceValue(l.ToString() + r.ToString());
                
                // List concatenation creates a new list; neither operand list is mutated.
                case DataType.List:
                    return new SourceValue(SourceList.Concat((SourceList)l.ToObject(), (SourceList)r.ToObject()));
                default: throw new UnreachableException(nameof(Add));
            }
        }

        public static SourceValue Subtract(ref SourceValue r, ref SourceValue l)
        {
            var convDataType = NumericConversionMap[(int)l.DataType, (int)r.DataType];

            if (!convDataType.HasValue)
            {
                return SubtractSets(ref l, ref r);
            }

            switch (convDataType.Value)
            {
                case DataType.Long:   return PythonInt.Subtract(l.ToLong(), r.ToLong());
                case DataType.BigInt: return EvaluateBigInteger(Operator.Subtract, ref l, ref r);
                case DataType.Double: return new SourceValue(l.ToDouble() - r.ToDouble());
                default: throw new UnreachableException(nameof(Subtract));
            }
        }

        // Set difference: two sets, or a keys view on either side with any iterable on the other.
        static SourceValue SubtractSets(ref SourceValue l, ref SourceValue r)
        {
            if (SourceSet.IsAnySet(l) && SourceSet.IsAnySet(r))
            {
                return new SourceValue(((SourceSet)l.ToObject()).Difference(r));
            }

            if (l.DataType == DataType.DictKeys || r.DataType == DataType.DictKeys)
            {
                return new SourceValue(SourceDictKeys.Subtract(l, r));
            }

            throw UnsupportedBinary(ref l, ref r, Operator.Subtract);
        }

        public static SourceValue Multiply(ref SourceValue r, ref SourceValue l)
        {
            switch (GetConversionDataType(MultiplicationConversionMap, ref l, ref r, Operator.Multiply))
            {
                case DataType.Long:   return PythonInt.Multiply(l.ToLong(), r.ToLong());
                case DataType.BigInt: return EvaluateBigInteger(Operator.Multiply, ref l, ref r);
                case DataType.Double: return new SourceValue(l.ToDouble() * r.ToDouble());
                case DataType.Str:
                {
                    // Python repeats sequences with int-like counts; bool counts as 0 or 1.
                    var str = l.DataType == DataType.Str
                        ? l.ToString()
                        : r.ToString();

                    var count = l.DataType == DataType.Str
                        ? ToRepeatCount(ref r, str.Length)
                        : ToRepeatCount(ref l, str.Length);

                    return new SourceValue(RepeatString(str, count));
                }
                case DataType.List:
                {
                    // SourceList.Repeat mirrors Python's non-positive counts by returning an empty list.
                    var list = l.DataType == DataType.List
                        ? (SourceList)l.ToObject()
                        : (SourceList)r.ToObject();

                    var count = l.DataType == DataType.List
                        ? ToRepeatCount(ref r, list.Length)
                        : ToRepeatCount(ref l, list.Length);

                    return new SourceValue(SourceList.Repeat(list, count));
                }
                default: throw new UnreachableException(nameof(Multiply));
            }
        }

        /// <summary>
        /// (CPython: <c>list_inplace_repeat</c>) <c>list *= count</c>, which repeats the list itself.
        /// </summary>
        public static void RepeatListInPlace(ref SourceValue r, ref SourceValue l)
        {
            // Only for its error when the count isn't an int.
            GetConversionDataType(MultiplicationConversionMap, ref l, ref r, Operator.Multiply);

            var list = (SourceList)l.ToObject();
            list.RepeatInPlace(ToRepeatCount(ref r, list.Length));
        }

        public static SourceValue Divide(ref SourceValue r, ref SourceValue l)
        {
            // Python: `/` always yields float (e.g. 9 / 3 → 3.0), even for int operands.
            // Lookup validates operand types; result type is always double regardless of map value.
            var convDataType = GetConversionDataType(
                NumericConversionMap,
                ref l,
                ref r,
                Operator.Divide);

            if (convDataType == DataType.BigInt)
            {
                // Two ints, at least one past 64 bits. Dividing them as floats would fail for an
                // int too large for a float, even when the quotient is an ordinary number.
                return EvaluateBigInteger(Operator.Divide, ref l, ref r);
            }

            var rightDbl = r.ToDouble();
            var leftDbl = l.ToDouble();

            // (CPython: long_true_divide) Two ints of which one is above 2**53. Converting it to
            // a float rounded it, and the division would round again: 9007199254740993 / 3
            // came out as 3002399751580330.5. Divided exactly, like the bigger ints. The test is
            // on the floats, which are needed anyway, so that the ints aren't read a second time.
            if (convDataType == DataType.Long && (PythonInt.MayBeRounded(leftDbl) || PythonInt.MayBeRounded(rightDbl)))
            {
                return EvaluateBigInteger(Operator.Divide, ref l, ref r);
            }

            if (IsDoubleValueZero(rightDbl))
            {
                throw new ZeroDivisionException();
            }

            return new SourceValue(leftDbl / rightDbl);
        }

        #region Modulus Methods

        public static SourceValue Mod(ref SourceValue r, ref SourceValue l)
        {
            var convDataType = GetConversionDataType(
                NumericConversionMap,
                ref l,
                ref r,
                Operator.Modulus);

            switch (convDataType)
            {
                case DataType.Long:
                    return new SourceValue(ModLong(l.ToLong(), r.ToLong()));
                case DataType.BigInt:
                    return EvaluateBigInteger(Operator.Modulus, ref l, ref r);
                default:
                    return new SourceValue(ModDouble(l.ToDouble(), r.ToDouble()));
            }
        }

        static double ModDouble(double l, double r)
        {
            if (IsDoubleValueZero(r))
            {
                throw new ZeroDivisionException();
            }

            // C# `%` keeps the dividend's sign; Python keeps the divisor's sign.
            // Adding r before the second `%` shifts the result into [0, |r|) or (-|r|, 0].
            return (l % r + r) % r;
        }

        static long ModLong(long l, long r)
        {
            if (r == 0L)
            {
                throw new ZeroDivisionException();
            }

            // Every integer is a multiple of -1. Answered here because .NET raises an
            // OverflowException for the smallest integer `%` -1.
            if (r == -1L)
            {
                return 0L;
            }

            // C# `%` keeps the dividend's sign; Python keeps the divisor's sign.
            var remainder = l % r;

            // A remainder with the wrong sign is one divisor away from Python's. The two have
            // opposite signs and the remainder is the smaller, so their sum cannot overflow.
            if (remainder != 0L && remainder < 0L != r < 0L)
            {
                remainder += r;
            }

            return remainder;
        }

        #endregion

        #region Floor Division Methods

        public static SourceValue EvaluateFloorDivision(ref SourceValue r, ref SourceValue l)
        {
            var convDataType = GetConversionDataType(
                NumericConversionMap,
                ref l,
                ref r,
                Operator.FloorDivide);

            switch (convDataType)
            {
                case DataType.Long:
                    // Integer // stays in longs so large quotients are not rounded via double.
                    return FloorDivideLong(l.ToLong(), r.ToLong());
                case DataType.BigInt:
                    return EvaluateBigInteger(Operator.FloorDivide, ref l, ref r);
                default:
                    return new SourceValue(FloorDivideDouble(l.ToDouble(), r.ToDouble()));
            }
        }


        static double FloorDivideDouble(double l, double r)
        {
            if (IsDoubleValueZero(r))
            {
                throw new ZeroDivisionException();
            }

            // Python `//` on floats floors toward negative infinity, not toward zero.
            return Math.Floor(l / r);
        }

        static SourceValue FloorDivideLong(long l, long r)
        {
            if (r == 0L)
            {
                throw new ZeroDivisionException();
            }

            // Dividing by -1 negates. Answered here because .NET raises an OverflowException for
            // the smallest integer `/` -1, the one quotient of two 64-bit ints that needs a
            // bigger int.
            if (r == -1L)
            {
                return PythonInt.Negate(l);
            }

            var q = l / r;

            // C# truncates toward zero; Python floors toward -∞ when signs differ and there is a remainder.
            // `l < 0L != r < 0L` is `(l < 0) != (r < 0)` — true when exactly one operand is negative.
            if (l % r != 0L && l < 0L != r < 0L)
            {
                q--;
            }

            return new SourceValue(q);
        }

        #endregion

        #region Exponentiation Methods

        // Python: negative integer exponent forces float result.
        public static SourceValue Pow(ref SourceValue r, ref SourceValue l)
        {
            var convDataType = GetConversionDataType(
                NumericConversionMap,
                ref l,
                ref r,
                Operator.Exponentiate);

            if (convDataType == DataType.Long)
            {
                var exponentLong = r.ToLong();

                if (exponentLong >= 0L)
                {
                    // Exact integer path; avoids double precision loss (e.g. 10 ** 16).
                    return PythonInt.Pow(l.ToLong(), exponentLong);
                }
                // Negative int exponent (e.g. 2 ** -3) falls through to float Math.Mod below.
            }
            else if (convDataType == DataType.BigInt && PythonInt.Sign(ref r) >= 0)
            {
                return EvaluateBigInteger(Operator.Exponentiate, ref l, ref r);
            }

            var baseDbl = l.ToDouble();
            var exponentDbl = r.ToDouble();

            // Python: 0 ** -n raises ZeroDivisionError; Math.Mod would return Infinity.
            if (IsDoubleValueZero(baseDbl) && exponentDbl < 0.0)
            {
                throw new ZeroDivisionException();
            }

            return new SourceValue(Math.Pow(baseDbl, exponentDbl));
        }

        #endregion

        #region Unary Operations

        public static SourceValue EvaluateNegation(ref SourceValue operand)
        {
            switch (operand.DataType)
            {
                case DataType.Bool:
                case DataType.Long:
                    // Python treats bool as int here: -True -> -1, -False -> 0.
                    return PythonInt.Negate(operand.ToLong());
                case DataType.BigInt:
                    return EvaluateBigInteger(Operator.Negate, ref operand, ref operand);
                case DataType.Double:
                    return new SourceValue(-operand.ToDouble());
                default:
                    throw UnsupportedUnary(ref operand, Operator.Negate);
            }

        }

        #endregion

        #region Ints Past 64 Bits

        /// <summary>
        /// An operator applied to ints of which at least one is past 64 bits. Unary minus passes
        /// its operand as both.
        /// </summary>
        /// <remarks>
        /// Out of line so that no method above has a <see cref="BigInteger"/> local: see the
        /// remarks on <see cref="PythonInt"/>.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static SourceValue EvaluateBigInteger(Operator op, ref SourceValue l, ref SourceValue r)
        {
            var left = l.ToBigInteger();
            var right = r.ToBigInteger();

            switch (op)
            {
                case Operator.Add:         return new SourceValue(PythonInt.Add(left, right));
                case Operator.Subtract:    return new SourceValue(PythonInt.Subtract(left, right));
                case Operator.Multiply:    return new SourceValue(PythonInt.Multiply(left, right));
                case Operator.Divide:      return new SourceValue(PythonInt.TrueDivide(left, right));
                case Operator.Modulus:     return new SourceValue(PythonInt.Mod(left, right));
                case Operator.FloorDivide: return new SourceValue(PythonInt.FloorDivide(left, right));

                // The caller sends a negative exponent to the float path instead.
                case Operator.Exponentiate: return new SourceValue(PythonInt.Pow(left, right));
                case Operator.Negate:      return new SourceValue(-left);
                default: throw new UnreachableException(nameof(EvaluateBigInteger));
            }
        }

        #endregion

        #region Helper Methods

        // Operands are passed by ref, as everywhere in the evaluators, so the hot path doesn't copy
        // them; only the error path reads more than their DataType.
        static DataType GetConversionDataType(
            DataType?[,] map, ref SourceValue l, ref SourceValue r, Operator op)
        {
            var convDataType = map[(int)l.DataType, (int)r.DataType];

            if (convDataType.HasValue)
            {
                return convDataType.Value;
            }

            throw UnsupportedBinary(ref l, ref r, op);
        }

        static DataTypeException UnsupportedBinary(ref SourceValue l, ref SourceValue r, Operator op)
        {
            return DataTypeException.ForOperands(ref l, ref r, op);
        }

        static DataTypeException UnsupportedUnary(ref SourceValue operand, Operator op)
        {
            return new DataTypeException(
                $"bad operand type for unary {OperatorStrings.ToSource(op)}: "
                + $"'{DataTypeNames.GetTypeName(operand)}'");
        }

        static bool IsDoubleValueZero(double divisor)
        {
            // CompareTo treats -0.0 and +0.0 as equal; `divisor == 0.0` can miss -0.0 edge cases.
            return divisor.CompareTo(0.0) == IsDoubleEqualInteger;
        }

        /// <summary>
        /// The number of times to repeat a sequence of <paramref name="length"/> items, or zero
        /// when the result is empty whatever the count is.
        /// </summary>
        /// <exception cref="MemoryException">The result would have more items than
        /// <see cref="MaxSequenceLength"/>.</exception>
        /// <exception cref="OverflowErrorException">The count is an int past 64 bits.</exception>
        static int ToRepeatCount(ref SourceValue value, int length)
        {
            // CPython turns the count into an index before it looks at the sequence, so a count
            // of that size is an error whatever its sign, and even for an empty sequence.
            if (value.DataType == DataType.BigInt)
            {
                throw new OverflowErrorException(PythonInt.IndexSizedError);
            }

            var count = value.ToLong();

            if (count <= 0L || length == 0)
            {
                return 0;
            }

            // Compared by division because the product itself may not fit in 64 bits.
            if (count > MaxSequenceLength / length)
            {
                throw new MemoryException();
            }

            return (int)count;
        }

        static string RepeatString(string source, int count)
        {
            if (count <= 0 || source.Length == 0)
            {
                // Python returns the empty sequence for zero or negative repetition counts.
                return string.Empty;
            }

            try
            {
                var builder = new StringBuilder(source.Length * count);

                for (var index = 0; index < count; index++)
                {
                    builder.Append(source);
                }

                return builder.ToString();
            }
            catch (OutOfMemoryException)
            {
                // The length is within MaxSequenceLength, but the runtime or the machine can't
                // hold a string that long. CPython raises MemoryError for the same failure.
                throw new MemoryException();
            }
        }

        #endregion
    }
}
