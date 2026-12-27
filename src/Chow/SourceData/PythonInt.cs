using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Chow.Code;
using Chow.Interpreter.Exceptions;

namespace Chow.SourceData
{
    /// <summary>
    /// What CPython's <c>int</c> does that <see cref="BigInteger"/> doesn't do by itself: arithmetic
    /// that grows out of 64 bits when it has to, division that floors, conversion to a float that
    /// rounds correctly, exact comparison with a float, and the limit CPython 3.11 puts on
    /// converting an int to and from text.
    /// </summary>
    /// <remarks>
    /// An int that fits in 64 bits is a <see cref="DataType.Long"/> and one that doesn't is a
    /// <see cref="DataType.BigInt"/>; <see cref="SourceValue(BigInteger)"/> decides which. The
    /// operators answer two 64-bit ints inline in <see cref="SourceValue"/> and come here only
    /// when a result doesn't fit.
    /// <para>
    /// A method that runs for values of other kinds never has a <see cref="BigInteger"/> among
    /// its locals. A BigInteger holds a reference, so a method that declares one clears it on
    /// every call, used or not. With the big-int cases written inline, joining two strings was
    /// 5% slower and a dict lookup 4% slower on .NET Framework 4.8 (measured on 2026-12-26),
    /// and neither touches an int past 64 bits. Such a method hands the
    /// <see cref="SourceValue"/> to one marked <see cref="MethodImplOptions.NoInlining"/>, here
    /// or beside it, and that one takes the number out. It hands it over by reference, because
    /// a copy made to pass it by value is one more local to clear.
    /// </para>
    /// </remarks>
    static class PythonInt
    {
        /// <summary>
        /// CPython's wording for an int that a list index or a repeat count can't hold.
        /// </summary>
        public const string IndexSizedError = "cannot fit 'int' into an index-sized integer";

        /// <summary>
        /// CPython's wording for an int that an argument declared as a C <c>Py_ssize_t</c> can't
        /// hold, such as the index given to <c>list.insert</c>.
        /// </summary>
        public const string SizeError = "Python int too large to convert to C ssize_t";

        /// <summary>CPython's wording for an int that a C <c>long</c> can't hold.</summary>
        public const string LongError = "Python int too large to convert to C long";

        const string FloatOverflowError = "int too large to convert to float";
        const string DivisionOverflowError = "integer division result too large for a float";
        const string InfinityToIntError = "cannot convert float infinity to integer";
        const string NanToIntError = "cannot convert float NaN to integer";
        // {0} is the text's repr, quotes and escapes included, as CPython shows it.
        const string InvalidLiteralErrorFormat = "invalid literal for int() with base 10: {0}";

        const string FormatLimitError =
            "Exceeds the limit (4300) for integer string conversion; "
            + "use sys.set_int_max_str_digits() to increase the limit";

        const string ParseLimitErrorFormat =
            "Exceeds the limit (4300) for integer string conversion: value has {0} digits; "
            + "use sys.set_int_max_str_digits() to increase the limit";

        /// <summary>
        /// sys.get_int_max_str_digits(): the most digits CPython 3.11 converts between an int and
        /// text. The conversion takes time that grows with the square of the digit count, and the
        /// limit is what keeps a script from spending minutes in one <c>str()</c> call.
        /// </summary>
        public const int MaxTextDigits = 4300;

        // The most bits a power may need: 256 MB of number. Like the limit on repeating a string
        // or a list, it answers a result that could never be built before trying to build it.
        const int MaxPowBits = int.MaxValue;

        // An IEEE 754 double: 53 bits of precision, of which 52 are stored, and a leading bit
        // worth 2**-1022 to 2**1023. Below that range a double keeps one bit fewer for each step
        // down, as far as 2**-1074.
        const int DoublePrecision = 53;
        const int DoubleFractionBits = 52;
        const int DoubleMaxExponent = 1023;
        const int DoubleMinExponent = -1022;
        const int DoubleSmallestExponent = -1074;
        const int DoubleExponentBias = 1023;
        const ulong DoubleImplicitBit = 1UL << DoubleFractionBits;
        const ulong DoubleInfinityBits = 0x7FF0000000000000UL;
        const long DoubleSignBit = long.MinValue;

        // 2**53: an int of this size or less is a double exactly.
        const long LargestExactDouble = 1L << DoublePrecision;
        const double LargestExactDoubleAsDouble = LargestExactDouble;

        const int UlongBits = 64;
        const int BitsPerByte = 8;

        // The quotient TrueDivide rounds from has this many bits or one more: enough to round a
        // double from, and few enough to fit in 64.
        const int QuotientBits = 62;

        // 2**63: whole doubles from its negative up to, but not including, it fit in 64 bits.
        const double LongExclusiveUpperBound = 9223372036854775808.0;
        const double LongInclusiveLowerBound = -9223372036854775808.0;

        const int DecimalBase = 10;

        // A decimal digit is worth a little over 3 bits: 10 is more than 2 ** 3.
        const int BitsPerDigitFloor = 3;

        // The smallest magnitude with more than MaxTextDigits digits.
        static readonly BigInteger FormatLimit = BigInteger.Pow(DecimalBase, MaxTextDigits);

        #region 64-bit arithmetic that grows

        /// <summary><c>l + r</c>, as a bigger int when the sum doesn't fit in 64 bits.</summary>
        public static SourceValue Add(long l, long r)
        {
            var sum = unchecked(l + r);

            // The sum overflowed if both operands have the sign it lacks.
            return ((l ^ sum) & (r ^ sum)) < 0L
                ? Widen(Operator.Add, l, r)
                : new SourceValue(sum);
        }

        /// <summary><c>l - r</c>, as a bigger int when the difference doesn't fit in 64 bits.</summary>
        public static SourceValue Subtract(long l, long r)
        {
            var difference = unchecked(l - r);

            // The difference overflowed if the operands' signs differ and it lost the left one's.
            return ((l ^ r) & (l ^ difference)) < 0L
                ? Widen(Operator.Subtract, l, r)
                : new SourceValue(difference);
        }

        /// <summary><c>l * r</c>, as a bigger int when the product doesn't fit in 64 bits.</summary>
        public static SourceValue Multiply(long l, long r)
        {
            return TryMultiply(l, r, out var product)
                ? new SourceValue(product)
                : Widen(Operator.Multiply, l, r);
        }

        /// <summary><c>-value</c>, which for the smallest 64-bit int is one past the largest.</summary>
        public static SourceValue Negate(long value)
        {
            return value == long.MinValue
                ? Widen(Operator.Negate, value, value)
                : new SourceValue(-value);
        }

        /// <summary>
        /// <c>value ** exponent</c> for an exponent of zero or more, as a bigger int when the power
        /// doesn't fit in 64 bits.
        /// </summary>
        public static SourceValue Pow(long value, long exponent)
        {
            // Exponent by squaring, in 64 bits for as long as nothing overflows. That is every
            // power most scripts take, and it allocates nothing.
            var result = 1L;
            var factor = value;
            var remaining = exponent;

            while (remaining > 0L)
            {
                if ((remaining & 1L) == 1L && !TryMultiply(result, factor, out result))
                {
                    return Widen(Operator.Exponentiate, value, exponent);
                }

                remaining >>= 1;

                // The square is only needed if another bit of the exponent uses it. Without the
                // test, the last and unused square could overflow for a power that itself fits,
                // and send it the long way round.
                if (remaining > 0L && !TryMultiply(factor, factor, out factor))
                {
                    return Widen(Operator.Exponentiate, value, exponent);
                }
            }

            return new SourceValue(result);
        }

        // An operation on 64-bit ints whose result doesn't fit in them, worked out again without
        // the limit. Unary minus passes its operand as both. Out of line so that the methods
        // above have no BigInteger local: see the remarks on this class.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static SourceValue Widen(Operator op, long l, long r)
        {
            BigInteger left = l;

            switch (op)
            {
                case Operator.Add:          return new SourceValue(left + r);
                case Operator.Subtract:     return new SourceValue(left - r);
                case Operator.Multiply:     return new SourceValue(left * r);
                case Operator.Negate:       return new SourceValue(-left);
                case Operator.Exponentiate: return new SourceValue(Pow(left, r));
                default: throw new UnreachableException(nameof(Widen));
            }
        }

        static bool TryMultiply(long l, long r, out long product)
        {
            product = unchecked(l * r);

            // Two factors that each fit in 32 bits can't overflow 64, which settles nearly every
            // multiplication a script does without a division.
            if ((int)l == l && (int)r == r)
            {
                return true;
            }

            switch (l)
            {
                case 0L:
                    return true;

                // Negation overflows only for the smallest int. Answered here because dividing
                // that one by -1, which the check below would do, raises a .NET OverflowException.
                case -1L:
                    return r != long.MinValue;

                // A product that wrapped doesn't divide back to the factor it came from.
                default:
                    return product / l == r;
            }
        }

        #endregion

        #region Arithmetic past 64 bits

        /// <summary>
        /// <c>l + r</c>. A sum too large to hold is a <c>MemoryError</c>, as it is in CPython.
        /// Only two ints that are each near the most a <see cref="BigInteger"/> holds get there.
        /// </summary>
        public static BigInteger Add(BigInteger l, BigInteger r)
        {
            try
            {
                return l + r;
            }
            catch (Exception e) when (e is OutOfMemoryException || e is OverflowException)
            {
                throw new MemoryException();
            }
        }

        /// <summary>
        /// <c>l - r</c>. A difference too large to hold is a <c>MemoryError</c>, as it is in
        /// CPython.
        /// </summary>
        public static BigInteger Subtract(BigInteger l, BigInteger r)
        {
            try
            {
                return l - r;
            }
            catch (Exception e) when (e is OutOfMemoryException || e is OverflowException)
            {
                throw new MemoryException();
            }
        }

        /// <summary>
        /// <c>l * r</c>. A product too large to hold is a <c>MemoryError</c>, as it is in CPython.
        /// </summary>
        public static BigInteger Multiply(BigInteger l, BigInteger r)
        {
            try
            {
                return l * r;
            }
            catch (Exception e) when (e is OutOfMemoryException || e is OverflowException)
            {
                throw new MemoryException();
            }
        }

        /// <summary>
        /// (CPython: <c>long_pow</c>) <c>value ** exponent</c> for an exponent of zero or more.
        /// </summary>
        /// <exception cref="MemoryException">
        /// The result could need more than <see cref="MaxPowBits"/> bits. CPython sets no limit and
        /// works on such a power until memory runs out.
        /// </exception>
        public static BigInteger Pow(BigInteger value, BigInteger exponent)
        {
            if (exponent.IsZero)
            {
                return BigInteger.One;
            }

            // The bases whose powers never grow, whatever the exponent.
            if (value.IsZero || value.IsOne)
            {
                return value;
            }

            if (value == BigInteger.MinusOne)
            {
                return exponent.IsEven ? BigInteger.One : value;
            }

            if (IsPowTooLarge(value, exponent))
            {
                throw new MemoryException();
            }

            try
            {
                return BigInteger.Pow(value, (int)exponent);
            }
            catch (Exception e) when (e is OutOfMemoryException || e is OverflowException)
            {
                throw new MemoryException();
            }
        }

        /// <summary>
        /// Whether <c>value ** exponent</c> could need more than 2**31 - 1 bits, the most a
        /// power may have. Asked of a base other than 0, 1 and -1 and an exponent above zero.
        /// </summary>
        public static bool IsPowTooLarge(BigInteger value, BigInteger exponent)
        {
            // Such a base is 2 or more in size, so its power has at most the base's bit length
            // times the exponent, and at least the exponent, in bits. Compared by division
            // because the product itself may not fit in 64 bits.
            return exponent > MaxPowBits || BitLength(value) > MaxPowBits / (long)exponent;
        }

        /// <summary>
        /// (CPython: <c>long_div</c>) <c>l // r</c>, rounded toward negative infinity as Python
        /// rounds it, where .NET rounds toward zero.
        /// </summary>
        public static BigInteger FloorDivide(BigInteger l, BigInteger r)
        {
            if (r.IsZero)
            {
                throw new ZeroDivisionException();
            }

            var quotient = BigInteger.DivRem(l, r, out var remainder);

            // The two roundings differ when the division is inexact and the quotient is negative,
            // which is when the remainder's sign is not the divisor's.
            if (!remainder.IsZero && remainder.Sign < 0 != r.Sign < 0)
            {
                quotient -= BigInteger.One;
            }

            return quotient;
        }

        /// <summary>
        /// (CPython: <c>long_mod</c>) <c>l % r</c>, with the divisor's sign as in Python, where
        /// .NET gives the dividend's.
        /// </summary>
        public static BigInteger Mod(BigInteger l, BigInteger r)
        {
            if (r.IsZero)
            {
                throw new ZeroDivisionException();
            }

            var remainder = BigInteger.Remainder(l, r);

            // A remainder with the wrong sign is one divisor away from Python's.
            if (!remainder.IsZero && remainder.Sign < 0 != r.Sign < 0)
            {
                remainder += r;
            }

            return remainder;
        }

        /// <summary>
        /// (CPython: <c>long_true_divide</c>) <c>l / r</c> as the float nearest to the exact
        /// quotient. Converting each int to a float first would round twice, and would fail for
        /// two ints that are each too large for a float but whose quotient is not.
        /// </summary>
        /// <exception cref="OverflowErrorException">The quotient is too large for a float.</exception>
        public static double TrueDivide(BigInteger l, BigInteger r)
        {
            if (r.IsZero)
            {
                throw new ZeroDivisionException();
            }

            if (!TryTrueDivide(l, r, out var result))
            {
                throw new OverflowErrorException(DivisionOverflowError);
            }

            return result;
        }

        /// <summary>
        /// The float nearest to the exact quotient <c>l / r</c>, a tie going to the even
        /// neighbour. <see cref="PythonFloat"/> reads and rounds floats through it, since a
        /// decimal number is a quotient of two ints as well.
        /// </summary>
        /// <param name="l">The dividend.</param>
        /// <param name="r">The divisor. Not zero.</param>
        /// <param name="result">The quotient, as a float.</param>
        /// <returns>False when the quotient is too large for a float.</returns>
        public static bool TryTrueDivide(BigInteger l, BigInteger r, out double result)
        {
            var isNegative = l.Sign < 0 != r.Sign < 0;
            result = isNegative ? -0.0 : 0.0;

            if (l.IsZero)
            {
                return true;
            }

            var dividend = BigInteger.Abs(l);
            var divisor = BigInteger.Abs(r);

            // The quotient lies between 2**(difference - 1) and 2**(difference + 1), which settles
            // the hopeless cases before any division.
            var difference = BitLength(dividend) - BitLength(divisor);

            if (difference - 1 > DoubleMaxExponent)
            {
                return false;
            }

            // Less than half of the smallest double there is, so it rounds to zero.
            if (difference + 1 < DoubleSmallestExponent)
            {
                return true;
            }

            // Scale one side by a power of two so that the whole-number quotient has QuotientBits
            // bits or one more. The remainder then only has to say whether anything was left.
            var shift = (int)difference - QuotientBits;
            BigInteger remainder;

            var quotient = shift >= 0
                ? BigInteger.DivRem(dividend, divisor << shift, out remainder)
                : BigInteger.DivRem(dividend << -shift, divisor, out remainder);

            return TryRoundToDouble((ulong)quotient, !remainder.IsZero, shift, isNegative, out result);
        }

        /// <summary>
        /// (CPython: <c>long_round</c>) <paramref name="value"/> rounded to a multiple of
        /// <c>10 ** places</c>, a tie going to the even multiple: <c>round(value, -places)</c>.
        /// </summary>
        /// <param name="value">The int to round.</param>
        /// <param name="places">How many decimal digits to round away. More than zero.</param>
        public static BigInteger RoundToPowerOfTen(BigInteger value, BigInteger places)
        {
            // 10 ** places is more than 8 ** places, which is then more than twice the value, so
            // the nearest multiple is zero. Answered here so that a huge count is never raised to
            // a power: CPython builds that power, and round(1, -(2 ** 64)) never returns there.
            if (places * BitsPerDigitFloor > BitLength(value) + 1)
            {
                return BigInteger.Zero;
            }

            var unit = BigInteger.Pow(DecimalBase, (int)places);
            var multiples = BigInteger.DivRem(value, unit, out var remainder);

            // DivRem rounds toward zero. Move one multiple further from zero when the remainder
            // is more than half a unit, or exactly half with an odd count of multiples.
            var comparison = (BigInteger.Abs(remainder) * 2).CompareTo(unit);

            if (comparison > 0 || comparison == 0 && !multiples.IsEven)
            {
                multiples += value.Sign;
            }

            return multiples * unit;
        }

        /// <summary>
        /// The sign of a bool or an int of either size: -1, 0 or 1. For a caller that must not
        /// take the number out itself (see the remarks on this class).
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Sign(ref SourceValue value)
        {
            return value.ToBigInteger().Sign;
        }

        /// <summary>
        /// (CPython: <c>_PyLong_NumBits</c>) The number of bits in the magnitude of
        /// <paramref name="value"/>: zero for zero.
        /// </summary>
        public static long BitLength(BigInteger value)
        {
            if (value.IsZero)
            {
                return 0L;
            }

            // netstandard2.0 has no BigInteger.GetBitLength. The bytes are little-endian, and a
            // positive number may end in a zero byte that only holds its sign.
            var bytes = BigInteger.Abs(value).ToByteArray();
            var last = bytes.Length - 1;

            while (bytes[last] == 0)
            {
                last--;
            }

            return (long)last * BitsPerByte + BitLength(bytes[last]);
        }

        /// <summary>The number of bits in <paramref name="value"/>: zero for zero.</summary>
        public static int BitLength(ulong value)
        {
            var bits = 0;

            while (value != 0UL)
            {
                bits++;
                value >>= 1;
            }

            return bits;
        }

        #endregion

        #region Floats

        /// <summary>
        /// (CPython: <c>PyLong_AsDouble</c>) The float nearest to <paramref name="value"/>, a tie
        /// going to the even neighbour. Built from the bits because the runtime's own conversion
        /// doesn't round the same way on every runtime Chow runs on.
        /// </summary>
        /// <exception cref="OverflowErrorException">The int is too large for a float.</exception>
        public static double ToDouble(BigInteger value)
        {
            if (value.IsZero)
            {
                return 0.0;
            }

            var magnitude = BigInteger.Abs(value);
            var length = BitLength(magnitude);

            if (length - 1 > DoubleMaxExponent)
            {
                throw new OverflowErrorException(FloatOverflowError);
            }

            ulong mantissa;
            var isInexact = false;
            var exponent = 0;

            if (length <= UlongBits)
            {
                mantissa = (ulong)magnitude;
            }
            else
            {
                // Round from the top 64 bits. Whether any bit below them is set is all the
                // rounding needs to know about the rest.
                exponent = (int)length - UlongBits;
                var top = magnitude >> exponent;
                mantissa = (ulong)top;
                isInexact = top << exponent != magnitude;
            }

            if (!TryRoundToDouble(mantissa, isInexact, exponent, value.Sign < 0, out var result))
            {
                throw new OverflowErrorException(FloatOverflowError);
            }

            return result;
        }

        /// <summary>
        /// Whether a 64-bit int is certain to keep its value as a float: it is no larger than
        /// 2**53 either way. An operator that converts its int operand to a float asks first,
        /// and works on the exact values when the answer is no.
        /// </summary>
        public static bool IsExactAsDouble(long value)
        {
            return value >= -LargestExactDouble && value <= LargestExactDouble;
        }

        /// <summary>
        /// The same question asked of the float an int was converted to, for a caller that has
        /// already converted it: whether the int may have been rounded on the way. It may have
        /// when the float is 2**53 or more either way. 2**53 itself counts, because 2**53 + 1
        /// rounds to it.
        /// </summary>
        public static bool MayBeRounded(double converted)
        {
            return converted >= LargestExactDoubleAsDouble || converted <= -LargestExactDoubleAsDouble;
        }

        /// <summary>
        /// (CPython: <c>PyLong_FromDouble</c>) <c>int(value)</c>: the float with its fraction
        /// dropped, exactly, however large it is.
        /// </summary>
        /// <exception cref="OverflowErrorException">The float is an infinity.</exception>
        /// <exception cref="ValueException">The float is NaN.</exception>
        public static SourceValue FromDouble(double value)
        {
            if (double.IsNaN(value))
            {
                throw new ValueException(NanToIntError);
            }

            if (double.IsInfinity(value))
            {
                throw new OverflowErrorException(InfinityToIntError);
            }

            var whole = Math.Truncate(value);

            // Cast only inside the range: what a cast gives outside it differs between runtimes.
            return whole >= LongInclusiveLowerBound && whole < LongExclusiveUpperBound
                ? new SourceValue((long)whole)
                : FromWholeDouble(whole);
        }

        // A whole float past 64 bits, which a BigInteger takes exactly. Out of line so that
        // FromDouble has no BigInteger local: see the remarks on this class.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static SourceValue FromWholeDouble(double whole)
        {
            return new SourceValue(new BigInteger(whole));
        }

        /// <summary>
        /// How <paramref name="value"/> compares with a float, exactly: less than zero, zero or
        /// more than zero. Converting the int to a float instead would round it, and would fail
        /// for an int past the float range. NaN compares with nothing, so the caller answers it.
        /// </summary>
        /// <param name="value">The int.</param>
        /// <param name="other">The float. Not NaN.</param>
        public static int Compare(BigInteger value, double other)
        {
            if (double.IsInfinity(other))
            {
                return other > 0.0 ? -1 : 1;
            }

            // The whole part of a float converts exactly. An int equal to it is still below the
            // float when there was a fraction to drop.
            var whole = Math.Floor(other);
            var comparison = value.CompareTo(new BigInteger(whole));

            if (comparison != 0)
            {
                return comparison;
            }

            return whole == other ? 0 : -1;
        }

        /// <summary>
        /// The double nearest to <c>mantissa * 2 ** exponent</c>, a tie going to the even
        /// neighbour, as IEEE 754 and CPython round.
        /// </summary>
        /// <param name="mantissa">The leading bits of the magnitude. Not zero.</param>
        /// <param name="isInexact">
        /// Whether the true magnitude is above that product, by less than one unit of the
        /// mantissa's last bit. The mantissa must then have at least two bits more than a double
        /// keeps, so that the bits being dropped can show which side of a tie the value is on.
        /// Both callers pass 62 bits or more.
        /// </param>
        /// <param name="exponent">The power of two the mantissa is scaled by.</param>
        /// <param name="isNegative">The sign of the result.</param>
        /// <param name="result">The rounded value.</param>
        /// <returns>False when the value is too large for a double.</returns>
        public static bool TryRoundToDouble(
            ulong mantissa,
            bool isInexact,
            int exponent,
            bool isNegative,
            out double result)
        {
            result = 0.0;

            var length = BitLength(mantissa);
            var leadingExponent = length - 1 + exponent;

            if (leadingExponent > DoubleMaxExponent)
            {
                return false;
            }

            // Below the smallest normal double the kept bits thin out, down to none.
            var isNormal = leadingExponent >= DoubleMinExponent;

            var precision = isNormal
                ? DoublePrecision
                : DoublePrecision - (DoubleMinExponent - leadingExponent);

            var dropped = length - precision;
            ulong kept;

            if (dropped <= 0)
            {
                kept = mantissa << -dropped;
            }
            else if (dropped > UlongBits)
            {
                // Less than half of the smallest double.
                kept = 0UL;
            }
            else
            {
                // A shift by 64 is a shift by 0 in C#, so dropping every bit is spelled out.
                var isEverythingDropped = dropped == UlongBits;
                var half = 1UL << (dropped - 1);
                var remainder = isEverythingDropped ? mantissa : mantissa & ((half << 1) - 1UL);
                kept = isEverythingDropped ? 0UL : mantissa >> dropped;

                if (remainder > half || remainder == half && (isInexact || (kept & 1UL) == 1UL))
                {
                    kept++;
                }
            }

            // Written as a sum so that rounding up carries by itself: a fraction that fills up
            // moves to the next exponent, the largest subnormal becomes the smallest normal, and
            // the largest double becomes infinity.
            var bits = isNormal
                ? ((ulong)(leadingExponent + DoubleExponentBias) << DoubleFractionBits) + (kept - DoubleImplicitBit)
                : kept;

            if (bits >= DoubleInfinityBits)
            {
                return false;
            }

            result = BitConverter.Int64BitsToDouble(isNegative ? (long)bits | DoubleSignBit : (long)bits);
            return true;
        }

        #endregion

        #region Text

        /// <summary>
        /// (Python: <c>int(text)</c>) The int a string of decimal digits spells, with an optional
        /// sign and white space around it.
        /// </summary>
        /// <exception cref="ValueException">
        /// The text isn't an int, or has more than <see cref="MaxTextDigits"/> digits.
        /// </exception>
        public static SourceValue Parse(string text)
        {
            // Nearly every string a script converts is short and fits in 64 bits. The length test
            // keeps a long run of zeros off this path: it would parse, and CPython refuses it.
            if (text.Length <= MaxTextDigits
                && long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var small))
            {
                return new SourceValue(small);
            }

            return ParsePast64Bits(text);
        }

        // Text that isn't a 64-bit int: a bigger one, or no int at all. Out of line so that Parse
        // has no BigInteger local: see the remarks on this class.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static SourceValue ParsePast64Bits(string text)
        {
            if (!TryCountDigits(text, out var digitCount))
            {
                throw new ValueException(string.Format(InvalidLiteralErrorFormat, StringRepresentation.Format(text)));
            }

            ThrowIfTooManyDigits(digitCount);

            return new SourceValue(BigInteger.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Raises the <c>ValueError</c> CPython 3.11 raises for an int written with more than
        /// <see cref="MaxTextDigits"/> digits. The scanner words its own error for a literal.
        /// </summary>
        public static void ThrowIfTooManyDigits(int digitCount)
        {
            if (digitCount > MaxTextDigits)
            {
                throw new ValueException(string.Format(ParseLimitErrorFormat, digitCount));
            }
        }

        /// <summary>
        /// (Python: <c>str(value)</c>) The int in decimal digits, whatever the host's culture.
        /// </summary>
        /// <exception cref="ValueException">
        /// The int has more than <see cref="MaxTextDigits"/> digits.
        /// </exception>
        public static string Format(BigInteger value)
        {
            if (BigInteger.Abs(value) >= FormatLimit)
            {
                throw new ValueException(FormatLimitError);
            }

            return value.ToString(CultureInfo.InvariantCulture);
        }

        // Whether text is white space, an optional sign, one or more digits, white space; and how
        // many digits. Done by hand so that a string of a million digits is turned away without
        // being parsed first.
        static bool TryCountDigits(string text, out int digitCount)
        {
            digitCount = 0;

            var start = 0;
            var end = text.Length;

            while (start < end && IsWhiteSpace(text[start]))
            {
                start++;
            }

            while (end > start && IsWhiteSpace(text[end - 1]))
            {
                end--;
            }

            if (start < end && (text[start] == '+' || text[start] == '-'))
            {
                start++;
            }

            for (var i = start; i < end; i++)
            {
                if (text[i] < '0' || text[i] > '9')
                {
                    return false;
                }
            }

            digitCount = end - start;
            return digitCount > 0;
        }

        /// <summary>
        /// The white space <c>int()</c> and <c>float()</c> allow around a number: a space, and
        /// tab to carriage return. CPython allows white space outside ASCII as well.
        /// </summary>
        public static bool IsWhiteSpace(char c)
        {
            return c == ' ' || c >= '\t' && c <= '\r';
        }

        #endregion
    }
}
