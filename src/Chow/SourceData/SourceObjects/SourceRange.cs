using System;
using Chow.Interpreter.Exceptions;

namespace Chow.SourceData
{
    /// <summary>
    /// Low-level immutable representation of a Python-style <c>range</c>. Stores the start, stop,
    /// and step values and produces values on demand via <see cref="GetIterator"/>.
    /// </summary>
    class SourceRange : SourceObject
    {
        const long DefaultStep = 1;
        const int HashCombinePrime = 397;
        const string ZeroStepError = "range() arg 3 must not be zero";
        const string ReprFormat = "range({0}, {1})";
        const string ReprWithStepFormat = "range({0}, {1}, {2})";

        public long Start { get; }
        public long Stop { get; }
        public long Step { get; }

        public SourceRange(long start, long stop, long step)
        {
            if (step == 0)
            {
                throw new ValueException(ZeroStepError);
            }

            Start = start;
            Stop = stop;
            Step = step;
        }

        public override DataType Type => DataType.Range;

        public override bool HasLength => true;

        /// <summary>
        /// <see cref="Count"/> where it fits in an int, and the largest int where it doesn't. For
        /// callers that only ask whether the range is empty. <c>len()</c> reads the count itself.
        /// </summary>
        public override int Length => Count > int.MaxValue ? int.MaxValue : (int)Count;

        /// <summary>
        /// (CPython: <c>compute_range_length</c>) How many values the range has. Two 64-bit ends
        /// can be nearly 2**64 apart, which is more than a long holds, so the count is unsigned
        /// and so is the arithmetic that finds it.
        /// </summary>
        public ulong Count
        {
            get
            {
                ulong span;
                ulong stride;

                if (Step > 0)
                {
                    if (Stop <= Start)
                    {
                        return 0UL;
                    }

                    // The difference of two longs, which always fits unsigned.
                    span = unchecked((ulong)Stop - (ulong)Start);
                    stride = (ulong)Step;
                }
                else
                {
                    if (Start <= Stop)
                    {
                        return 0UL;
                    }

                    span = unchecked((ulong)Start - (ulong)Stop);

                    // Negated unsigned, because the smallest long has no positive long.
                    stride = unchecked(0UL - (ulong)Step);
                }

                return (span - 1UL) / stride + 1UL;
            }
        }

        public override SourceIterator GetIterator()
        {
            return new SourceRangeIterator(this, isReversed: false);
        }

        public override SourceIterator GetReversedIterator()
        {
            return new SourceRangeIterator(this, isReversed: true);
        }

        /// <summary>
        /// (CPython: <c>range_equals</c>) Whether both ranges give the same values, however they were
        /// written: <c>range(0, 3, 2)</c> equals <c>range(0, 4, 2)</c>, and every empty range is equal.
        /// </summary>
        public override bool EqualsTo(SourceObject other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (!(other is SourceRange range) || Count != range.Count)
            {
                return false;
            }

            if (Count == 0UL)
            {
                return true;
            }

            return Start == range.Start && (Count == 1UL || Step == range.Step);
        }

        /// <inheritdoc/>
        public override int HashCode()
        {
            var count = Count;

            if (count == 0UL)
            {
                return 0;
            }

            unchecked
            {
                // Only what EqualsTo compares. A range of one value has no step to speak of.
                var hashCode = count.GetHashCode() * HashCombinePrime ^ Start.GetHashCode();
                return count == 1UL ? hashCode : hashCode * HashCombinePrime ^ Step.GetHashCode();
            }
        }

        public override string ToRepresentation()
        {
            return Step == DefaultStep
                ? string.Format(ReprFormat, Start, Stop)
                : string.Format(ReprWithStepFormat, Start, Stop, Step);
        }
    }
}
