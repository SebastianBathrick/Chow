using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Chow.Code;
using Chow.Interpreter.Exceptions;

namespace Chow.SourceData
{
    /// <summary>
    /// What CPython's <c>float</c> does that <see cref="double"/> doesn't do the same way on
    /// every runtime: its text, reading it from text, and rounding it to decimal places.
    /// </summary>
    /// <remarks>
    /// Nothing here asks the runtime to format or parse a double, because the runtimes Chow
    /// runs on disagree with CPython and with each other. Measured on 2026-12-26 over 400,000
    /// floats and the text CPython 3.11 prints for them: .NET Framework 4.8 and Unity's Mono
    /// printed 64% of them with other digits (15 significant digits, so <c>0.1 + 0.2</c> came
    /// out as <c>0.3</c>) and misread 5.7% of CPython's text, most of those subnormal. .NET 10
    /// read every one, and printed all but a few powers of two, such as <c>2.0 ** -25</c>.
    /// <para>
    /// The rule in the remarks on <see cref="PythonInt"/> holds here: a method that runs for
    /// every float has no <see cref="BigInteger"/> local, and hands the value that needs exact
    /// arithmetic to a method marked <see cref="MethodImplOptions.NoInlining"/>.
    /// </para>
    /// </remarks>
    static class PythonFloat
    {
        const string NanText = "nan";
        const string InfinityText = "inf";
        const string NegativeInfinityText = "-inf";
        const string ZeroText = "0.0";
        const string NegativeZeroText = "-0.0";
        const string LongInfinityText = "infinity";
        // {0} is the text's repr, quotes and escapes included, as CPython shows it.
        const string InvalidFloatErrorFormat = "could not convert string to float: {0}";
        const string RoundOverflowError = "rounded value too large to represent";

        const char MinusSign = '-';
        const char PlusSign = '+';
        const char Point = '.';
        const char ZeroDigit = '0';
        const char NineDigit = '9';
        const char ExponentMark = 'e';

        // Setting this bit turns an ASCII capital letter into its small letter.
        const int LowerCaseBit = 0x20;

        // An IEEE 754 double: a sign, 11 bits of exponent and 52 stored bits of a 53-bit
        // mantissa. Taking ExponentOffset from the stored exponent gives the power of two that
        // the mantissa, read as a whole number, is scaled by. A subnormal has a stored exponent
        // of zero, no implicit leading bit, and the smallest scale there is.
        const int FractionBits = 52;
        const ulong FractionMask = (1UL << FractionBits) - 1UL;
        const ulong ImplicitBit = 1UL << FractionBits;
        const int StoredExponentMask = 0x7FF;
        const int ExponentOffset = 1075;
        const int SubnormalExponent = -1074;

        // log10(2), for turning a power of two into the power of ten below it.
        const double Log10Of2 = 0.30102999566398120;

        const ulong DecimalBase = 10UL;

        // (CPython: float_repr_style 'r') A float is written without an exponent when its
        // decimal point falls after the first digit and no further than 16 digits along, or up
        // to three zeros before it: from 0.0001 up to, but not including, 1e16.
        const int MaxFixedPointPosition = 16;
        const int MinFixedPointPosition = -3;
        const int MinExponentDigits = 2;
        const int ThreeDigitExponent = 100;

        // The longest text: a sign, 17 digits, a point, and "e-324".
        const int MaxTextLength = 32;

        // Whole doubles below this are written out digit for digit.
        const double WholeLimit = 1e16;

        // A decimal of up to 15 digits and the double nearest to it each identify the other
        // (C's DBL_DIG), and powers of ten up to 10**22 are doubles exactly.
        const int ShortDigits = 15;
        const int MaxExactPower = 22;
        const double ShortDigitsLimit = 1e15;
        const double ShortDigitsFloor = 1e14;
        const double ShortMagnitudeFloor = 1e-8;
        const double ShortMagnitudeLimit = 1e37;

        // 17 digits always tell two doubles apart (C's DBL_DECIMAL_DIG).
        const int SearchDigits = 17;

        // The digits a ulong holds whatever they are.
        const int MaxUlongDigits = 19;

        const int UlongBits = 64;
        const int HalfUlongBits = 32;
        const ulong HalfUlongBase = 1UL << HalfUlongBits;

        // A double, and a point halfway between two doubles, has at most 767 significant
        // decimal digits. Past that many, all a digit can do is say that the number is not
        // exactly on such a point, and one digit does that for all of them.
        const int MaxExactDigits = 800;

        // Past these powers of ten a number is beyond the largest double, or less than half of
        // the smallest.
        const int MaxDecimalExponent = 308;
        const int MinDecimalExponent = -324;

        // Where a written exponent stops growing: small enough to add to, and past what the
        // digits of any string could make up for. "0." and ten million zeros before "1e10000001"
        // is still 1.0.
        const long ExponentCap = 1000000000000L;

        // (CPython: NDIGITS_MAX and NDIGITS_MIN in float___round___impl) Rounding to more
        // places than this changes no float, and rounding more than this many away leaves zero.
        const long MaxRoundDigits = 323L;
        const long MinRoundDigits = -308L;

        // 2**52: a double this large is whole.
        const double WholeDoubleFloor = 4503599627370496.0;

        // What one multiplication or division can be off by, as a share of its result: 2**-52,
        // twice the most a correctly rounded result is.
        const double OperationError = 2.220446049250313e-16;

        const double Half = 0.5;

        static readonly double[] ExactPowersOfTen =
        {
            1e0, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9, 1e10, 1e11,
            1e12, 1e13, 1e14, 1e15, 1e16, 1e17, 1e18, 1e19, 1e20, 1e21, 1e22
        };

        static readonly ulong[] UlongPowersOfTen = BuildUlongPowersOfTen();

        // The powers the exact paths use for a float of ordinary size. Built once and never
        // written again, so that threads can share them.
        static readonly BigInteger[] BigPowersOfTen = BuildBigPowersOfTen();

        const int BigPowersOfTenCount = 64;

        // Where Compose lays a float's text out before it becomes a string. One for each
        // thread, so that formatting allocates nothing but the string.
        [ThreadStatic]
        static char[] _textBuffer;

        #region Text

        /// <summary>
        /// (CPython: <c>float_repr</c>) The text of a float: the fewest digits that read back as
        /// the same float, and of those the nearest to it. Written out in full from 0.0001 up to
        /// 1e16 and with an exponent outside that range.
        /// </summary>
        public static string Format(double value)
        {
            if (double.IsNaN(value))
            {
                return NanText;
            }

            if (double.IsInfinity(value))
            {
                return value > 0.0 ? InfinityText : NegativeInfinityText;
            }

            // Read from the sign bit, so that -0.0 keeps its sign.
            var isNegative = BitConverter.DoubleToInt64Bits(value) < 0L;
            var magnitude = Math.Abs(value);

            if (magnitude == 0.0)
            {
                return isNegative ? NegativeZeroText : ZeroText;
            }

            ulong digits;
            int exponent;

            if (magnitude < WholeLimit && Math.Floor(magnitude) == magnitude)
            {
                // The doubles around a whole number this small are at least one apart below
                // 2**53 and two apart above, so no shorter number reads back as it.
                digits = (ulong)magnitude;
                exponent = 0;
            }
            else if (!TryFindShortDigits(magnitude, out digits, out exponent))
            {
                FindShortestDigits(magnitude, out digits, out exponent);
            }

            return Compose(isNegative, digits, exponent);
        }

        // The digits of a float that 15 or fewer spell, which is most floats a script writes
        // down: 0.1, 2.5, 1234.5678. Found without exact arithmetic. The float is scaled to a
        // 15-digit whole number, which may be off in its last digit, and that guess is then
        // checked by one division or multiplication that is exact: both of its operands are
        // doubles exactly, so IEEE 754 rounds the true result once, as reading the text would.
        // A guess that passes is the answer, because no two decimals of 15 digits read back as
        // the same double.
        static bool TryFindShortDigits(double magnitude, out ulong digits, out int exponent)
        {
            digits = 0UL;
            exponent = 0;

            if (magnitude < ShortMagnitudeFloor || magnitude >= ShortMagnitudeLimit)
            {
                return false;
            }

            var decimalExponent = (int)Math.Floor(Math.Log10(magnitude));

            // The logarithm can land on the wrong side of a power of ten, which shows as a
            // guess with a digit too many or too few. One correction is always enough.
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var scale = ShortDigits - 1 - decimalExponent;

                if (scale > MaxExactPower || scale < -MaxExactPower)
                {
                    return false;
                }

                var guess = Math.Round(scale >= 0
                    ? magnitude * ExactPowersOfTen[scale]
                    : magnitude / ExactPowersOfTen[-scale]);

                if (guess >= ShortDigitsLimit)
                {
                    decimalExponent++;
                    continue;
                }

                if (guess < ShortDigitsFloor)
                {
                    decimalExponent--;
                    continue;
                }

                var readBack = scale >= 0
                    ? guess / ExactPowersOfTen[scale]
                    : guess * ExactPowersOfTen[-scale];

                if (readBack != magnitude)
                {
                    return false;
                }

                digits = (ulong)guess;
                exponent = -scale;
                StripTrailingZeros(ref digits, ref exponent);
                return true;
            }

            return false;
        }

        // (CPython: _Py_dg_dtoa in mode 0) The shortest digits of any float, by exact
        // arithmetic. The float and the two ends of the range of numbers that read back as it
        // are scaled by a power of ten until the float has 17 or 18 digits before the point,
        // which is as many as it takes to tell two doubles apart. The digits are then cut back
        // one at a time, and the first length at which a number in the range exists is the
        // shortest.
        static void FindShortestDigits(double magnitude, out ulong digits, out int exponent)
        {
            Decompose(magnitude, out var mantissa, out var binaryExponent);

            // A number reads back as this double when it is nearer to it than to the doubles
            // on either side. Those are one unit of the mantissa's last bit away, except that
            // below a power of two they are twice as close. Counted in quarters of that unit,
            // so that both ends of the range are whole numbers.
            var isLowerGapNarrow = mantissa == ImplicitBit && binaryExponent > SubnormalExponent;
            var middle = mantissa << 2;
            var low = middle - (isLowerGapNarrow ? 1UL : 2UL);
            var high = middle + 2UL;
            var quarterExponent = binaryExponent - 2;

            // A number exactly halfway to a neighbour reads back as the one of the two whose
            // mantissa is even, so the ends belong to the range only for an even mantissa.
            var isRangeClosed = (mantissa & 1UL) == 0UL;

            // floor(log10(magnitude)) is this or one more: the float is at least 2 to the
            // power of its leading bit, and less than twice that.
            var leadingBit = binaryExponent + PythonInt.BitLength(mantissa) - 1;
            var decimalExponent = (int)Math.Floor(leadingBit * Log10Of2);
            var scale = SearchDigits - 1 - decimalExponent;

            // The float, scaled and cut to a whole number of 17 or 18 digits, and whether what
            // was cut off is less than, exactly or more than half.
            var value = Scale(middle, quarterExponent, scale, out var isValueWhole, out var fractionSide);

            // The smallest and the largest whole number in the scaled range.
            var smallest = Scale(low, quarterExponent, scale, out var isLowWhole, out _);

            if (!isLowWhole || !isRangeClosed)
            {
                smallest++;
            }

            var largest = Scale(high, quarterExponent, scale, out var isHighWhole, out _);

            if (isHighWhole && !isRangeClosed)
            {
                largest--;
            }

            // Fewest digits first. With digits cut off, the float lies between two candidates,
            // and any shorter number in the range would have one of them between it and the
            // float, so those two are the only ones to try.
            for (var place = CountDigits(value) - 1; place >= 0; place--)
            {
                var unit = UlongPowersOfTen[place];
                var below = value - value % unit;
                var above = below + unit;
                var isBelowInRange = below >= smallest;
                var isAboveInRange = above <= largest;

                if (!isBelowInRange && !isAboveInRange)
                {
                    continue;
                }

                var isAboveChosen = isAboveInRange;

                if (isBelowInRange && isAboveInRange)
                {
                    // Both read back as the float: the nearer one wins, and when the float is
                    // exactly between them the one with the even last digit does, as in dtoa.
                    var side = CompareWithMiddle(value - below, unit, fractionSide, isValueWhole);
                    isAboveChosen = side > 0 || side == 0 && below / unit % 2UL == 1UL;
                }

                digits = (isAboveChosen ? above : below) / unit;
                exponent = place - scale;
                StripTrailingZeros(ref digits, ref exponent);
                return;
            }

            // The range is more than one whole number wide at 17 digits, so the loop returns.
            throw new UnreachableException(nameof(FindShortestDigits));
        }

        // Where a scaled float lies between two candidates one unit apart: below the middle
        // (less than zero), on it (zero) or above it. The float is offset whole units above
        // the lower candidate, plus the fraction that was cut off when it was scaled.
        static int CompareWithMiddle(ulong offset, ulong unit, int fractionSide, bool isValueWhole)
        {
            if (unit == 1UL)
            {
                return fractionSide;
            }

            var half = unit / 2UL;

            if (offset != half)
            {
                return offset < half ? -1 : 1;
            }

            return isValueWhole ? 0 : 1;
        }

        // factor * 2**binaryExponent * 10**scale with its fraction cut off, whether there was
        // no fraction, and which side of a half the fraction was on. The whole part fits in 64
        // bits for every factor FindShortestDigits asks about.
        static ulong Scale(ulong factor, int binaryExponent, int scale, out bool isWhole, out int fractionSide)
        {
            // From about 0.002 up to 2**54 the scaling is a multiplication by a power of ten
            // that a ulong holds and a shift to the right by 63 bits or fewer, so the product
            // fits in 128 bits and nothing has to be allocated. That is nearly every float a
            // script prints.
            return scale >= 0 && scale <= MaxUlongDigits && binaryExponent < 0 && binaryExponent > -UlongBits
                ? ScaleIn128Bits(factor, UlongPowersOfTen[scale], -binaryExponent, out isWhole, out fractionSide)
                : ScaleExactly(factor, binaryExponent, scale, out isWhole, out fractionSide);
        }

        // factor * power / 2**shift, for a shift of 1 to 63 and a quotient that fits in 64 bits.
        static ulong ScaleIn128Bits(ulong factor, ulong power, int shift, out bool isWhole, out int fractionSide)
        {
            var productLow = Multiply(factor, power, out var productHigh);

            var remainder = productLow & ((1UL << shift) - 1UL);

            isWhole = remainder == 0UL;
            fractionSide = remainder.CompareTo(1UL << (shift - 1));
            return (productHigh << (UlongBits - shift)) | (productLow >> shift);
        }

        // The 128-bit product of two ulongs: its low half, and its high half. From 32-bit
        // halves, because netstandard2.0 has no Math.BigMul for 64-bit operands.
        static ulong Multiply(ulong left, ulong right, out ulong high)
        {
            ulong leftLow = (uint)left;
            var leftHigh = left >> HalfUlongBits;
            ulong rightLow = (uint)right;
            var rightHigh = right >> HalfUlongBits;

            var lowLow = leftLow * rightLow;
            var lowHigh = leftLow * rightHigh;
            var highLow = leftHigh * rightLow;
            var middleSum = (lowLow >> HalfUlongBits) + (uint)lowHigh + (uint)highLow;

            high = leftHigh * rightHigh
                + (lowHigh >> HalfUlongBits)
                + (highLow >> HalfUlongBits)
                + (middleSum >> HalfUlongBits);

            return (middleSum << HalfUlongBits) | (uint)lowLow;
        }

        // The same by BigInteger, for a float too small or too large for ScaleIn128Bits. Out of
        // line so that the methods every float goes through have no BigInteger local.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static ulong ScaleExactly(ulong factor, int binaryExponent, int scale, out bool isWhole, out int fractionSide)
        {
            BigInteger numerator = factor;
            var divisor = BigInteger.One;

            if (binaryExponent >= 0)
            {
                numerator <<= binaryExponent;
            }
            else
            {
                divisor <<= -binaryExponent;
            }

            if (scale >= 0)
            {
                numerator *= PowerOfTen(scale);
            }
            else
            {
                divisor *= PowerOfTen(-scale);
            }

            var quotient = BigInteger.DivRem(numerator, divisor, out var remainder);

            isWhole = remainder.IsZero;
            fractionSide = (remainder << 1).CompareTo(divisor);
            return (ulong)quotient;
        }

        // (CPython: format_float_short) Lays out digits that are worth digits * 10**exponent.
        static string Compose(bool isNegative, ulong digits, int exponent)
        {
            var count = CountDigits(digits);

            // How many of the digits come before the decimal point. Zero or less when the
            // number starts with zeros after the point, more than the count when it ends in
            // zeros before the point.
            var pointPosition = count + exponent;

            var text = _textBuffer ?? (_textBuffer = new char[MaxTextLength]);
            var length = 0;

            if (isNegative)
            {
                text[length++] = MinusSign;
            }

            if (pointPosition > MaxFixedPointPosition || pointPosition < MinFixedPointPosition)
            {
                // One digit, the rest after a point if there are any, and the power of ten.
                WriteDigits(text, length + 1, digits, count);
                text[length] = text[length + 1];

                if (count > 1)
                {
                    text[length + 1] = Point;
                    length += count + 1;
                }
                else
                {
                    length++;
                }

                var power = pointPosition - 1;
                var powerSize = (ulong)Math.Abs(power);
                var powerDigits = powerSize < ThreeDigitExponent ? MinExponentDigits : MinExponentDigits + 1;

                text[length++] = ExponentMark;
                text[length++] = power < 0 ? MinusSign : PlusSign;
                WriteDigits(text, length, powerSize, powerDigits);
                length += powerDigits;
            }
            else if (pointPosition <= 0)
            {
                text[length++] = ZeroDigit;
                text[length++] = Point;

                for (var i = pointPosition; i < 0; i++)
                {
                    text[length++] = ZeroDigit;
                }

                WriteDigits(text, length, digits, count);
                length += count;
            }
            else if (pointPosition >= count)
            {
                // A whole number. Python marks a float as one by ending it in ".0".
                WriteDigits(text, length, digits, count);
                length += count;

                for (var i = count; i < pointPosition; i++)
                {
                    text[length++] = ZeroDigit;
                }

                text[length++] = Point;
                text[length++] = ZeroDigit;
            }
            else
            {
                // Written one place along, then the digits before the point moved back over
                // the gap.
                WriteDigits(text, length + 1, digits, count);

                for (var i = 0; i < pointPosition; i++)
                {
                    text[length + i] = text[length + i + 1];
                }

                text[length + pointPosition] = Point;
                length += count + 1;
            }

            return new string(text, 0, length);
        }

        // Writes a number in exactly count digits, with leading zeros if it has fewer.
        static void WriteDigits(char[] text, int start, ulong digits, int count)
        {
            for (var i = start + count - 1; i >= start; i--)
            {
                text[i] = (char)(ZeroDigit + (int)(digits % DecimalBase));
                digits /= DecimalBase;
            }
        }

        static void StripTrailingZeros(ref ulong digits, ref int exponent)
        {
            while (digits % DecimalBase == 0UL)
            {
                digits /= DecimalBase;
                exponent++;
            }
        }

        // How many decimal digits a number has. One for zero.
        static int CountDigits(ulong value)
        {
            var count = 1;

            while (count < UlongPowersOfTen.Length && value >= UlongPowersOfTen[count])
            {
                count++;
            }

            return count;
        }

        #endregion

        #region Reading text

        /// <summary>
        /// (CPython: <c>float_from_string</c>) The float nearest to the number a string spells.
        /// The string is a decimal number with an optional sign, fraction and exponent, or
        /// <c>inf</c>, <c>infinity</c> or <c>nan</c> in any mix of case, with white space allowed
        /// around it. A number past the float range is an infinity, as in CPython.
        /// </summary>
        /// <exception cref="ValueException">The text is not a float.</exception>
        public static double Parse(string text)
        {
            if (!TryParse(text, out var value))
            {
                throw new ValueException(string.Format(InvalidFloatErrorFormat, StringRepresentation.Format(text)));
            }

            return value;
        }

        /// <summary>
        /// <see cref="Parse"/> for a caller with its own error to report, such as the scanner.
        /// </summary>
        public static bool TryParse(string text, out double value)
        {
            value = 0.0;

            var start = 0;
            var end = text.Length;

            while (start < end && PythonInt.IsWhiteSpace(text[start]))
            {
                start++;
            }

            while (end > start && PythonInt.IsWhiteSpace(text[end - 1]))
            {
                end--;
            }

            if (start == end)
            {
                return false;
            }

            var isNegative = text[start] == MinusSign;

            if (isNegative || text[start] == PlusSign)
            {
                start++;
            }

            if (!TryParseName(text, start, end, out var magnitude)
                && !TryParseDecimal(text, start, end, out magnitude))
            {
                return false;
            }

            value = isNegative ? -magnitude : magnitude;
            return true;
        }

        // (CPython: _Py_parse_inf_or_nan) The floats that have a name and no digits.
        static bool TryParseName(string text, int start, int end, out double magnitude)
        {
            if (IsWord(text, start, end, InfinityText) || IsWord(text, start, end, LongInfinityText))
            {
                magnitude = double.PositiveInfinity;
                return true;
            }

            magnitude = double.NaN;
            return IsWord(text, start, end, NanText);
        }

        // Whether a stretch of text is a word of small ASCII letters, in any mix of case.
        static bool IsWord(string text, int start, int end, string word)
        {
            if (end - start != word.Length)
            {
                return false;
            }

            for (var i = 0; i < word.Length; i++)
            {
                if ((text[start + i] | LowerCaseBit) != word[i])
                {
                    return false;
                }
            }

            return true;
        }

        // (CPython: _Py_dg_strtod) Digits with an optional point among them, then an optional
        // exponent.
        static bool TryParseDecimal(string text, int start, int end, out double magnitude)
        {
            magnitude = 0.0;

            // The digits from the first that isn't a zero, as a number while a ulong holds
            // them, and how many there are.
            var mantissa = 0UL;
            var significantDigits = 0;
            var firstSignificant = start;

            var fractionDigits = 0L;
            var hasDigits = false;
            var hasPoint = false;
            var position = start;

            for (; position < end; position++)
            {
                var c = text[position];

                if (c == Point && !hasPoint)
                {
                    hasPoint = true;
                    continue;
                }

                if (!IsDigit(c))
                {
                    break;
                }

                hasDigits = true;

                if (hasPoint)
                {
                    fractionDigits++;
                }

                if (significantDigits == 0)
                {
                    if (c == ZeroDigit)
                    {
                        continue;
                    }

                    firstSignificant = position;
                }

                significantDigits++;

                if (significantDigits <= MaxUlongDigits)
                {
                    mantissa = mantissa * DecimalBase + (ulong)(c - ZeroDigit);
                }
            }

            if (!hasDigits)
            {
                return false;
            }

            var digitsEnd = position;

            if (!TryParseExponent(text, ref position, end, out var writtenExponent) || position != end)
            {
                return false;
            }

            if (significantDigits == 0)
            {
                return true;
            }

            // The number is its digits, read as a whole number, times ten to this power.
            var power = writtenExponent - fractionDigits;

            if (significantDigits <= ShortDigits && power >= -MaxExactPower && power <= MaxExactPower)
            {
                // (Clinger's fast path) Both operands are doubles exactly, so the one operation
                // rounds the true value once, which is what reading a number means.
                var whole = (double)(long)mantissa;

                magnitude = power >= 0L
                    ? whole * ExactPowersOfTen[power]
                    : whole / ExactPowersOfTen[-power];

                return true;
            }

            // Up to 19 digits and a power of ten that a ulong holds: the product or the quotient
            // fits in 128 bits. That takes in what str() writes for an everyday float, which has
            // 16 or 17 digits more often than not.
            magnitude = significantDigits <= MaxUlongDigits && power >= -MaxUlongDigits && power <= MaxUlongDigits
                ? ParseIn128Bits(mantissa, (int)power)
                : ParseExactly(text, firstSignificant, digitsEnd, significantDigits, mantissa, power);

            return true;
        }

        // The double nearest to digits * 10**power, for digits that aren't zero and a power of
        // ten that fits in a ulong either way up. Exact: the 128-bit product, or 64 bits of the
        // quotient and whether anything was left over, is rounded once.
        static double ParseIn128Bits(ulong digits, int power)
        {
            double result;

            if (power >= 0)
            {
                var low = Multiply(digits, UlongPowersOfTen[power], out var high);

                if (high == 0UL)
                {
                    PythonInt.TryRoundToDouble(low, false, 0, false, out result);
                    return result;
                }

                // The top 64 bits of the product, and whether the bits below them are all zero.
                // The product is under 10**38, so there are 63 or fewer of those.
                var dropped = PythonInt.BitLength(high);
                var top = (high << (UlongBits - dropped)) | (low >> dropped);
                var isInexact = (low & ((1UL << dropped) - 1UL)) != 0UL;

                PythonInt.TryRoundToDouble(top, isInexact, dropped, false, out result);
                return result;
            }

            var divisor = UlongPowersOfTen[-power];

            // Both shifted up until their top bits are set. Their ratio is then between a half
            // and two, so 2**63 times it has 63 or 64 bits before the point: ten more than a
            // double keeps.
            var digitsShift = UlongBits - PythonInt.BitLength(digits);
            var divisorShift = UlongBits - PythonInt.BitLength(divisor);
            var numerator = digits << digitsShift;

            var quotient = Divide(
                numerator >> 1,
                numerator << (UlongBits - 1),
                divisor << divisorShift,
                out var remainder);

            PythonInt.TryRoundToDouble(
                quotient,
                remainder != 0UL,
                divisorShift - digitsShift - (UlongBits - 1),
                false,
                out result);

            return result;
        }

        // (Hacker's Delight: divlu) high * 2**64 + low divided by a divisor whose top bit is
        // set. High is less than the divisor, so the quotient fits in 64 bits. Worked out as
        // two 32-bit digits: netstandard2.0 has no 128-bit division.
        static ulong Divide(ulong high, ulong low, ulong divisor, out ulong remainder)
        {
            var upperDigit = DivideOneDigit(high, low >> HalfUlongBits, divisor, out var partial);
            var lowerDigit = DivideOneDigit(partial, (uint)low, divisor, out remainder);

            return (upperDigit << HalfUlongBits) | lowerDigit;
        }

        // (Knuth, algorithm D, steps D3 and D4) One 32-bit digit of a quotient:
        // (high * 2**32 + next) / divisor, where high is less than the divisor.
        static ulong DivideOneDigit(ulong high, ulong next, ulong divisor, out ulong remainder)
        {
            var divisorHigh = divisor >> HalfUlongBits;
            ulong divisorLow = (uint)divisor;

            // An estimate from the divisor's top half. It is never too small, and at most two
            // too large because the divisor's top bit is set.
            var digit = high / divisorHigh;
            var rest = high - digit * divisorHigh;

            while (digit >= HalfUlongBase || digit * divisorLow > (rest << HalfUlongBits) + next)
            {
                digit--;
                rest += divisorHigh;

                if (rest >= HalfUlongBase)
                {
                    break;
                }
            }

            // The true remainder fits in 64 bits, so the two terms may wrap on the way to it.
            remainder = unchecked((high << HalfUlongBits) + next - digit * divisor);
            return digit;
        }

        // An "e" or "E", an optional sign and one or more digits, or nothing at all. An
        // exponent too large to matter stops growing at ExponentCap.
        static bool TryParseExponent(string text, ref int position, int end, out long exponent)
        {
            exponent = 0L;

            if (position == end || (text[position] | LowerCaseBit) != ExponentMark)
            {
                return true;
            }

            position++;

            var isNegative = position < end && text[position] == MinusSign;

            if (isNegative || position < end && text[position] == PlusSign)
            {
                position++;
            }

            if (position == end || !IsDigit(text[position]))
            {
                return false;
            }

            for (; position < end && IsDigit(text[position]); position++)
            {
                if (exponent < ExponentCap)
                {
                    exponent = exponent * (long)DecimalBase + (text[position] - ZeroDigit);
                }
            }

            if (isNegative)
            {
                exponent = -exponent;
            }

            return true;
        }

        // The double nearest to digits * 10**power, by exact division. For a number with more
        // than 15 digits or a power of ten that isn't a double exactly. Out of line so that
        // TryParseDecimal has no BigInteger local.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static double ParseExactly(
            string text,
            int firstSignificant,
            int digitsEnd,
            int significantDigits,
            ulong mantissa,
            long power)
        {
            BigInteger whole = mantissa;
            var digitCount = significantDigits;

            if (significantDigits > MaxUlongDigits)
            {
                whole = ReadDigits(text, firstSignificant, digitsEnd, out digitCount, out var isCutShort);
                power += significantDigits - digitCount;

                if (isCutShort)
                {
                    // One more digit that stands for everything left out: it keeps the number
                    // off a halfway point that the digits kept would otherwise spell.
                    whole = whole * DecimalBase + BigInteger.One;
                    digitCount++;
                    power--;
                }
            }

            // The number is at least 10**(digitCount - 1 + power) and less than
            // 10**(digitCount + power), which settles the ones out of range before any power
            // of ten is built for them.
            if (digitCount - 1 + power > MaxDecimalExponent)
            {
                return double.PositiveInfinity;
            }

            if (digitCount + power < MinDecimalExponent)
            {
                return 0.0;
            }

            var isInRange = power >= 0L
                ? PythonInt.TryTrueDivide(whole * PowerOfTen((int)power), BigInteger.One, out var result)
                : PythonInt.TryTrueDivide(whole, PowerOfTen((int)-power), out result);

            return isInRange ? result : double.PositiveInfinity;
        }

        // The first MaxExactDigits digits of a number, skipping its decimal point, and whether
        // any digit after those is not a zero.
        static BigInteger ReadDigits(string text, int start, int end, out int digitCount, out bool isCutShort)
        {
            var digits = new char[MaxExactDigits];
            digitCount = 0;
            isCutShort = false;

            for (var i = start; i < end; i++)
            {
                var c = text[i];

                if (c == Point)
                {
                    continue;
                }

                if (digitCount < MaxExactDigits)
                {
                    digits[digitCount++] = c;
                }
                else if (c != ZeroDigit)
                {
                    isCutShort = true;
                    break;
                }
            }

            return BigInteger.Parse(new string(digits, 0, digitCount), NumberStyles.None, CultureInfo.InvariantCulture);
        }

        static bool IsDigit(char c)
        {
            return c >= ZeroDigit && c <= NineDigit;
        }

        #endregion

        #region Rounding

        /// <summary>
        /// (CPython: <c>float___round___impl</c>) What <c>round(value)</c> rounds to: the nearest
        /// whole number, and the even one of two that are as near. An infinity or NaN stays as
        /// it is.
        /// </summary>
        /// <remarks>
        /// Not <see cref="Math.Round(double)"/>. Unity's IL2CPP compiles that to
        /// <c>floor(x + 0.5)</c>, and the sum isn't exact: <c>4503599627370497.0</c> came out one
        /// higher, and <c>0.49999999999999994</c> as 1.
        /// </remarks>
        public static double RoundToWhole(double value)
        {
            var magnitude = Math.Abs(value);

            // Whole already, or an infinity or NaN.
            if (!(magnitude < WholeDoubleFloor))
            {
                return value;
            }

            // Both are exact: the part after the point is what the subtraction leaves.
            var whole = Math.Floor(magnitude);
            var fraction = magnitude - whole;

            if (fraction > Half || (fraction == Half && ((long)whole & 1L) != 0L))
            {
                whole += 1.0;
            }

            return value < 0.0 ? -whole : whole;
        }

        /// <summary>
        /// (CPython: <c>float___round___impl</c>) <c>round(value, digits)</c>: the float nearest
        /// to <paramref name="value"/> rounded to that many decimal places, where the rounding
        /// is of the float's exact value and a tie goes to the even digit. A negative count
        /// rounds to tens, hundreds and so on.
        /// </summary>
        /// <exception cref="OverflowErrorException">
        /// The rounded value is past the float range.
        /// </exception>
        public static double Round(double value, long digits)
        {
            // An infinity or NaN rounds to itself, as does any float at more places than a
            // float has.
            if (double.IsNaN(value) || double.IsInfinity(value) || digits > MaxRoundDigits)
            {
                return value;
            }

            // Zero, with the float's sign.
            if (digits < MinRoundDigits)
            {
                return 0.0 * value;
            }

            var magnitude = Math.Abs(value);

            // A whole number has no decimal places to round.
            if (digits >= 0L && (magnitude >= WholeDoubleFloor || Math.Floor(magnitude) == magnitude))
            {
                return value;
            }

            var isNegative = BitConverter.DoubleToInt64Bits(value) < 0L;

            var rounded = TryRoundQuickly(magnitude, (int)digits, out var quick)
                ? quick
                : RoundExactly(magnitude, (int)digits);

            return isNegative ? -rounded : rounded;
        }

        // Rounds through one multiplication and one division, which is right whenever the
        // scaled float is clearly on one side of halfway. The scaling is off by at most a part
        // in 2**53, so a float further than that from halfway rounds the way its exact value
        // does, and the count of units it rounds to is then a whole number that goes back
        // through a single exact operation. A float too close to halfway to call is left to
        // RoundExactly: 2.675 is really 2.67499999999999982236431605997495353221893310546875.
        static bool TryRoundQuickly(double magnitude, int digits, out double rounded)
        {
            rounded = 0.0;

            if (digits > MaxExactPower || digits < -MaxExactPower)
            {
                return false;
            }

            var unit = ExactPowersOfTen[Math.Abs(digits)];
            var scaled = digits >= 0 ? magnitude * unit : magnitude / unit;

            // Not a whole number of units unless it is below 2**52 (and not an infinity).
            if (!(scaled < WholeDoubleFloor))
            {
                return false;
            }

            var whole = Math.Floor(scaled);
            var fraction = scaled - whole;

            if (Math.Abs(fraction - Half) <= scaled * OperationError)
            {
                return false;
            }

            var count = fraction < Half ? whole : whole + 1.0;
            rounded = digits >= 0 ? count / unit : count * unit;
            return true;
        }

        // (CPython: double_round) Rounds the float's exact value. Out of line so that Round has
        // no BigInteger local.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static double RoundExactly(double magnitude, int digits)
        {
            Decompose(magnitude, out var mantissa, out var binaryExponent);

            // The float as a fraction, scaled so that the place to round at is the units.
            BigInteger numerator = mantissa;
            var denominator = BigInteger.One;

            if (binaryExponent >= 0)
            {
                numerator <<= binaryExponent;
            }
            else
            {
                denominator <<= -binaryExponent;
            }

            var unit = PowerOfTen(Math.Abs(digits));

            if (digits >= 0)
            {
                numerator *= unit;
            }
            else
            {
                denominator *= unit;
            }

            var count = BigInteger.DivRem(numerator, denominator, out var remainder);
            var side = (remainder << 1).CompareTo(denominator);

            // Half or more of a unit left over rounds up, exactly half only to an even count.
            if (side > 0 || side == 0 && !count.IsEven)
            {
                count += BigInteger.One;
            }

            var isInRange = digits >= 0
                ? PythonInt.TryTrueDivide(count, unit, out var rounded)
                : PythonInt.TryTrueDivide(count * unit, BigInteger.One, out rounded);

            if (!isInRange)
            {
                throw new OverflowErrorException(RoundOverflowError);
            }

            return rounded;
        }

        #endregion

        #region Helpers

        // A positive, finite double as mantissa * 2**binaryExponent, the mantissa whole.
        static void Decompose(double magnitude, out ulong mantissa, out int binaryExponent)
        {
            var bits = (ulong)BitConverter.DoubleToInt64Bits(magnitude);
            var storedExponent = (int)(bits >> FractionBits) & StoredExponentMask;
            var fraction = bits & FractionMask;

            if (storedExponent == 0)
            {
                mantissa = fraction;
                binaryExponent = SubnormalExponent;
            }
            else
            {
                mantissa = fraction | ImplicitBit;
                binaryExponent = storedExponent - ExponentOffset;
            }
        }

        static BigInteger PowerOfTen(int power)
        {
            return power < BigPowersOfTenCount
                ? BigPowersOfTen[power]
                : BigInteger.Pow(DecimalBase, power);
        }

        static ulong[] BuildUlongPowersOfTen()
        {
            var powers = new ulong[MaxUlongDigits + 1];
            powers[0] = 1UL;

            for (var i = 1; i < powers.Length; i++)
            {
                powers[i] = powers[i - 1] * DecimalBase;
            }

            return powers;
        }

        static BigInteger[] BuildBigPowersOfTen()
        {
            var powers = new BigInteger[BigPowersOfTenCount];
            powers[0] = BigInteger.One;

            for (var i = 1; i < powers.Length; i++)
            {
                powers[i] = powers[i - 1] * DecimalBase;
            }

            return powers;
        }

        #endregion
    }
}
