using System;
using System.Runtime.CompilerServices;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.Interpreter.VM;

namespace Chow.SourceData
{
    /// <summary>
    /// Static service class for <see cref="Processor"/> that performs comparison
    /// operations that behave the same as Python's comparisons for Chow's supported types.
    /// </summary>
    static class ComparisonEvaluator
    {
        // Python treats bool as a subtype of int; any float operand promotes the whole comparison to float.
        // A dense table indexed by (left, right) DataType, as ArithmeticEvaluator's are, so a lookup
        // is two array indexes. A null entry means the pair is neither numeric nor two strings.
        // BigInt marks a pair that has an int past 64 bits in it, whatever the other number is:
        // such a pair is compared exactly, and a float is not what it is converted to.
        static readonly DataType?[,] DataTypeConversionMap = ArithmeticEvaluator.BuildConversionMap(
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
                (DataType.BigInt, DataType.Double, DataType.BigInt),
                (DataType.Double, DataType.BigInt, DataType.BigInt),
                (DataType.Str, DataType.Str, DataType.Str)
            });

        #region Equality Operations

        public static SourceValue EvaluateEqual(ref SourceValue r, ref SourceValue l)
        {
            return new SourceValue(IsEqual(ref l, ref r));
        }

        public static SourceValue EvaluateNotEqual(ref SourceValue r, ref SourceValue l)
        {
            return new SourceValue(!IsEqual(ref l, ref r));
        }

        #endregion

        #region Identity Operations

        public static SourceValue EvaluateIs(ref SourceValue r, ref SourceValue l)
        {
            return new SourceValue(IsIdentical(ref l, ref r));
        }

        public static SourceValue EvaluateIsNot(ref SourceValue r, ref SourceValue l)
        {
            return new SourceValue(!IsIdentical(ref l, ref r));
        }

        #endregion

        #region Ordering Operations

        public static SourceValue EvaluateLess(ref SourceValue r, ref SourceValue l)
        {
            return new SourceValue(EvaluateOrdering(ref l, ref r, Operator.Less));
        }

        public static SourceValue EvaluateGreater(ref SourceValue r, ref SourceValue l)
        {
            return new SourceValue(EvaluateOrdering(ref l, ref r, Operator.Greater));
        }

        public static SourceValue EvaluateLessEqual(ref SourceValue r, ref SourceValue l)
        {
            return new SourceValue(EvaluateOrdering(ref l, ref r, Operator.LessEqual));
        }

        public static SourceValue EvaluateGreaterEqual(ref SourceValue r, ref SourceValue l)
        {
            return new SourceValue(EvaluateOrdering(ref l, ref r, Operator.GreaterEqual));
        }

        #endregion

        #region Helper Methods

        static bool EvaluateOrdering(ref SourceValue l, ref SourceValue r, Operator op)
        {
            var convDataType = DataTypeConversionMap[(int)l.DataType, (int)r.DataType];

            if (!convDataType.HasValue)
            {
                return EvaluateSubsetOrdering(ref l, ref r, op);
            }

            switch (convDataType.Value)
            {
                case DataType.Long:
                    return CompareLong(l.ToLong(), r.ToLong(), op);
                case DataType.Double:
                {
                    var left = l.ToDouble();
                    var right = r.ToDouble();

                    if (left == right && HasIntPastDoublePrecision(ref l, ref r))
                    {
                        return TryCompareBigInteger(ref l, ref r, out var exact) && CompareResult(exact, op);
                    }

                    // Use relational operators instead of CompareTo so NaN comparisons stay false like Python.
                    return CompareDouble(left, right, op);
                }
                case DataType.BigInt:
                    return TryCompareBigInteger(ref l, ref r, out var comparison) && CompareResult(comparison, op);
                case DataType.Str:
                    // Python orders strings lexicographically by Unicode code point; ordinal compare matches that.
                    return CompareResult(string.CompareOrdinal(l.ToString(), r.ToString()), op);
                default:
                    throw new ArgumentOutOfRangeException(nameof(op), op, null);
            }
        }

        // Sets and keys views order by subset: `a < b` means a is a proper subset of b.
        static bool EvaluateSubsetOrdering(ref SourceValue l, ref SourceValue r, Operator op)
        {
            if (SourceSet.IsAnySet(l) && SourceSet.IsAnySet(r))
            {
                return ((SourceSet)l.ToObject()).Compare((SourceSet)r.ToObject(), op);
            }

            if (l.DataType == DataType.DictKeys && SourceDictKeys.IsComparableWith(r))
            {
                return SourceDictKeys.Compare(l, r, op);
            }

            // A set declines to compare with a view, so the view's reflected comparison runs.
            if (SourceSet.IsAnySet(l) && r.DataType == DataType.DictKeys)
            {
                return SourceDictKeys.Compare(r, l, Reflect(op));
            }

            throw new DataTypeException(
                $"unsupported operand type(s) for {OperatorStrings.ToSource(op)}: "
                + $"'{DataTypeNames.GetTypeName(l)}' and '{DataTypeNames.GetTypeName(r)}'");
        }

        // The comparison that holds with the operands swapped: a < b is b > a.
        static Operator Reflect(Operator op)
        {
            switch (op)
            {
                case Operator.Less:
                    return Operator.Greater;
                case Operator.Greater:
                    return Operator.Less;
                case Operator.LessEqual:
                    return Operator.GreaterEqual;
                case Operator.GreaterEqual:
                    return Operator.LessEqual;
                default:
                    return op;
            }
        }

        static bool CompareLong(long left, long right, Operator op)
        {
            switch (op)
            {
                case Operator.Less:
                    return left < right;
                case Operator.Greater:
                    return left > right;
                case Operator.LessEqual:
                    return left <= right;
                case Operator.GreaterEqual:
                    return left >= right;
                default:
                    throw new ArgumentOutOfRangeException(nameof(op), op, null);
            }
        }

        static bool CompareDouble(double left, double right, Operator op)
        {
            switch (op)
            {
                case Operator.Less:
                    return left < right;
                case Operator.Greater:
                    return left > right;
                case Operator.LessEqual:
                    return left <= right;
                case Operator.GreaterEqual:
                    return left >= right;
                default:
                    throw new ArgumentOutOfRangeException(nameof(op), op, null);
            }
        }

        // (CPython: float_richcompare) Whether a pair that the table compares as floats holds an
        // int above 2**53. Converting that int rounds it, so that
        // 9007199254740993 == 9007199254740992.0 came out true. Such a pair is compared exactly,
        // as a pair with an int past 64 bits is.
        //
        // Only asked of a pair that is equal as floats. Rounding an int to a float never moves
        // it past another float, so two numbers that differ as floats are in that order exactly,
        // and an ordinary comparison pays for one more test of two floats it already has.
        static bool HasIntPastDoublePrecision(ref SourceValue l, ref SourceValue r)
        {
            return l.DataType == DataType.Long && !PythonInt.IsExactAsDouble(l.ToLong())
                || r.DataType == DataType.Long && !PythonInt.IsExactAsDouble(r.ToLong());
        }

        /// <summary>
        /// Compares a pair of numbers exactly: one that holds an int past 64 bits, or an int
        /// above 2**53 with a float. Converting the int to a float to compare it, as the smaller
        /// ints are, would round it, and would fail for an int past the float range, where Python
        /// answers every pair.
        /// </summary>
        /// <param name="l">The left number: a bool, an int of either size or a float.</param>
        /// <param name="r">The right number, likewise.</param>
        /// <param name="comparison">Less than zero, zero or more than zero, as l is to r.</param>
        /// <returns>False when the pair has no order: one of the two is NaN.</returns>
        /// <remarks>
        /// Out of line so that no method that compares other kinds of value has a BigInteger
        /// local: see the remarks on <see cref="PythonInt"/>.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool TryCompareBigInteger(ref SourceValue l, ref SourceValue r, out int comparison)
        {
            if (l.DataType == DataType.Double)
            {
                var left = l.ToDouble();
                comparison = double.IsNaN(left) ? 0 : -PythonInt.Compare(r.ToBigInteger(), left);
                return !double.IsNaN(left);
            }

            if (r.DataType == DataType.Double)
            {
                var right = r.ToDouble();
                comparison = double.IsNaN(right) ? 0 : PythonInt.Compare(l.ToBigInteger(), right);
                return !double.IsNaN(right);
            }

            comparison = l.ToBigInteger().CompareTo(r.ToBigInteger());
            return true;
        }

        static bool CompareResult(int comparison, Operator op)
        {
            switch (op)
            {
                case Operator.Less:
                    return comparison < 0;
                case Operator.Greater:
                    return comparison > 0;
                case Operator.LessEqual:
                    return comparison <= 0;
                case Operator.GreaterEqual:
                    return comparison >= 0;
                default:
                    throw new ArgumentOutOfRangeException(nameof(op), op, null);
            }
        }

        static bool IsEqual(ref SourceValue l, ref SourceValue r)
        {
            var convDataType = DataTypeConversionMap[(int)l.DataType, (int)r.DataType];

            if (convDataType.HasValue)
            {
                // Numeric equality follows Python promotion: True == 1 and 1 == 1.0 are both true.
                switch (convDataType.Value)
                {
                    case DataType.Long:
                        return l.ToLong() == r.ToLong();
                    case DataType.Double:
                        if (l.ToDouble() != r.ToDouble())
                        {
                            return false;
                        }

                        return !HasIntPastDoublePrecision(ref l, ref r)
                            || TryCompareBigInteger(ref l, ref r, out var exact) && exact == 0;
                    case DataType.BigInt:
                        return TryCompareBigInteger(ref l, ref r, out var comparison) && comparison == 0;
                    case DataType.Str:
                        return l.ToString() == r.ToString();
                }
            }

            if (SourceSet.IsAnySet(l) && SourceSet.IsAnySet(r))
            {
                // A set and a frozenset with the same elements are equal.
                return ((SourceObject)l.ToObject()).EqualsTo((SourceObject)r.ToObject());
            }

            // A keys view equals a set with the same elements, from either side.
            if (l.DataType == DataType.DictKeys && SourceSet.IsAnySet(r))
            {
                return SourceDictKeys.Compare(l, r, Operator.Equal);
            }

            if (SourceSet.IsAnySet(l) && r.DataType == DataType.DictKeys)
            {
                return SourceDictKeys.Compare(r, l, Operator.Equal);
            }

            if (l.DataType != r.DataType)
            {
                // Python equality across unrelated types returns False instead of raising TypeError.
                return false;
            }

            switch (l.DataType)
            {
                case DataType.None:
                    // None is a singleton in Python semantics, so None == None is always true.
                    return true;
                case DataType.List:
                    // List equality is structural and order-sensitive.
                    return SourceList.ElementsEqual((SourceList)l.ToObject(), (SourceList)r.ToObject());
                case DataType.Dict:
                    // Dict equality is structural; key insertion order does not decide equality.
                    return SourceDict.ElementsEqual(
                        (SourceDict)l.ToObject(),
                        (SourceDict)r.ToObject());
                case DataType.DictKeys:
                    // Keys views compare like sets: same size and same keys, order ignored.
                    return ((SourceObject)l.ToObject()).EqualsTo((SourceObject)r.ToObject());
                case DataType.BuiltIn:
                case DataType.Function:
                case DataType.Class:
                case DataType.Instance:
                    // A function, type, class or instance equals only itself. A bound method equals
                    // another read of the same method from the same object, which is a different
                    // method object.
                    return ((SourceObject)l.ToObject()).EqualsTo((SourceObject)r.ToObject());
                case DataType.Range:
                    // Ranges are equal when they give the same values.
                    return ((SourceObject)l.ToObject()).EqualsTo((SourceObject)r.ToObject());
                case DataType.Object:
                case DataType.DictValues:
                case DataType.Iterator:
                case DataType.Scope:
                    // Host objects compare by identity. So do values views, iterators and modules,
                    // which have no structural equality in Python either.
                    return ReferenceEquals(l.ToObject(), r.ToObject());
                default:
                    return false;
            }
        }

        static bool IsIdentical(ref SourceValue l, ref SourceValue r)
        {
            if (l.DataType != r.DataType)
            {
                // Unlike ==, no numeric promotion: True is 1 and 1 is 1.0 are both false in Python.
                return false;
            }

            switch (l.DataType)
            {
                case DataType.None:
                    return true;
                case DataType.Bool:
                case DataType.Long:
                    // Primitives have no object identity in a SourceValue, so identity falls back to value.
                    return l.ToLong() == r.ToLong();
                case DataType.BigInt:
                    // By value too, so that `is` doesn't change its answer where an int outgrows
                    // 64 bits. CPython compares the objects, which are distinct unless shared.
                    return TryCompareBigInteger(ref l, ref r, out var order) && order == 0;
                case DataType.Double:
                    // Bitwise so a NaN is itself and 0.0 is not -0.0.
                    return BitConverter.DoubleToInt64Bits(l.ToDouble())
                        == BitConverter.DoubleToInt64Bits(r.ToDouble());
                default:
                    return ReferenceEquals(l.ToObject(), r.ToObject());
            }
        }

        #endregion
    }
}
