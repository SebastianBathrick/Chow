using System.Numerics;
using Chow.SourceData;

namespace Chow.Tests.UnitTests;

/// <summary>
/// SourceValue answers int-with-int and float-with-float operations itself and passes every other
/// pairing to an evaluator, along with any pair of ints whose result doesn't fit in 64 bits. These
/// tests use the evaluators as the reference model: over every pair of edge values, an operator
/// must return exactly what its evaluator returns, or raise the same error. What the evaluators
/// themselves return is checked against Python in their own tests.
/// </summary>
public class OperatorFastPathTests
{
    static readonly Dictionary<string, (BinaryOperator Operator, BinaryEvaluator Evaluator)> Operators = new()
    {
        ["+"] = (SourceValue.Add, ArithmeticEvaluator.Add),
        ["-"] = (SourceValue.Subtract, ArithmeticEvaluator.Subtract),
        ["*"] = (SourceValue.Multiply, ArithmeticEvaluator.Multiply),
        ["=="] = (SourceValue.IsEqual, ComparisonEvaluator.EvaluateEqual),
        ["!="] = (SourceValue.IsNotEqual, ComparisonEvaluator.EvaluateNotEqual),
        ["<"] = (SourceValue.IsLess, ComparisonEvaluator.EvaluateLess),
        [">"] = (SourceValue.IsGreater, ComparisonEvaluator.EvaluateGreater),
        ["<="] = (SourceValue.IsLessOrEqual, ComparisonEvaluator.EvaluateLessEqual),
        [">="] = (SourceValue.IsGreaterOrEqual, ComparisonEvaluator.EvaluateGreaterEqual)
    };

    // Ints around zero and at both ends of the 64-bit range, where a result stops fitting and
    // becomes a bigger int; the 32-bit limits and the square root of the range, where the
    // multiplication fast path hands over to the evaluator; ints already past 64 bits; floats
    // covering both zeros, NaN, the infinities and the extremes; and one value of each other kind,
    // so the pairings that are passed on to the evaluator are exercised too. No int lies between 2
    // and 2^31 - 1, which keeps str * int from building a huge string.
    static readonly SourceValue[] EdgeValues =
    {
        new(0L),
        new(1L),
        new(-1L),
        new(2L),
        new(-2L),
        new(long.MaxValue),
        new(long.MaxValue - 1),
        new(long.MinValue),
        new(long.MinValue + 1),
        new(1L << 62),
        new((1L << 53) + 1),
        new((long)int.MaxValue),
        new((long)int.MinValue),
        new(1L << 31),
        new(-(1L << 31) - 1),
        new(3037000499L),
        new(3037000500L),
        new(-3037000500L),
        new(BigInteger.Pow(2, 63)),
        new(BigInteger.Pow(2, 64)),
        new(-BigInteger.Pow(2, 64)),
        new(BigInteger.Pow(10, 400)),
        new(0.0),
        new(-0.0),
        new(1.5),
        new(-1.5),
        new(0.1),
        new(0.2),
        new(double.Epsilon),
        new(double.MaxValue),
        new(double.MinValue),
        new(double.PositiveInfinity),
        new(double.NegativeInfinity),
        new(double.NaN),
        new(true),
        new(false),
        new("a"),
        new("b"),
        new(""),
        SourceValue.None
    };

    [TestCase("+")]
    [TestCase("-")]
    [TestCase("*")]
    [TestCase("==")]
    [TestCase("!=")]
    [TestCase("<")]
    [TestCase(">")]
    [TestCase("<=")]
    [TestCase(">=")]
    public void Operator_EveryEdgeValuePair_MatchesEvaluator(string op)
    {
        var (operation, evaluator) = Operators[op];

        foreach (var left in EdgeValues)
        {
            foreach (var right in EdgeValues)
            {
                var what = $"{Describe(left)} {op} {Describe(right)}";
                var expected = Capture(() => Evaluate(evaluator, right, left));
                var actual = Capture(() => operation(right, left));

                Assert.That(actual.Error?.GetType(), Is.EqualTo(expected.Error?.GetType()), what);
                Assert.That(actual.Error?.Message, Is.EqualTo(expected.Error?.Message), what);

                // SourceValue.Equals compares the type tag and the raw bits, so 0.0 and -0.0 differ
                // and a NaN equals only the same NaN.
                Assert.That(actual.Value.DataType, Is.EqualTo(expected.Value.DataType), what);
                Assert.That(actual.Value.Equals(expected.Value), Is.True, what);
            }
        }
    }

    [Test]
    public void EdgeValues_IncludeBothFastPathPairings()
    {
        // Guards the table above: without ints and floats in it, the test would only ever compare
        // an evaluator with itself.
        Assert.That(EdgeValues.Count(v => v.DataType == DataType.Long), Is.GreaterThan(1));
        Assert.That(EdgeValues.Count(v => v.DataType == DataType.Double), Is.GreaterThan(1));
    }

    [TestCase("+")]
    [TestCase("-")]
    [TestCase("*")]
    public void EdgeValues_IncludePairsWhoseResultLeaves64Bits(string op)
    {
        // Guards the table too: the overflow test in each fast path is only exercised by a pair of
        // 64-bit ints whose result is a bigger int.
        var (operation, _) = Operators[op];
        var longs = EdgeValues.Where(v => v.DataType == DataType.Long).ToArray();

        var overflowingPairs = longs.Sum(
            left => longs.Count(right => operation(right, left).DataType == DataType.BigInt));

        Assert.That(overflowingPairs, Is.GreaterThan(1));
    }

    #region Helpers

    static SourceValue Evaluate(BinaryEvaluator evaluator, SourceValue r, SourceValue l)
    {
        return evaluator(ref r, ref l);
    }

    static (SourceValue Value, Exception? Error) Capture(Func<SourceValue> operation)
    {
        try
        {
            return (operation(), null);
        }
        catch (Exception ex)
        {
            return (SourceValue.None, ex);
        }
    }

    static string Describe(SourceValue value)
    {
        return value.DataType == DataType.Str
            ? $"'{value}'"
            : $"{value.DataType}({value})";
    }

    // Operators take the right operand first, as it is the first one popped off the stack.
    delegate SourceValue BinaryOperator(SourceValue r, SourceValue l);

    delegate SourceValue BinaryEvaluator(ref SourceValue r, ref SourceValue l);

    #endregion
}
