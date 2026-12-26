using System.Numerics;
using Chow;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Expected values verified against Python 3.11 REPL (2026-06-05). The large-operand, minus-one
/// and size-limit cases were verified against Python 3.11.0 on 2026-12-25, and the cases with an
/// int past 64 bits on 2026-12-26.
/// </summary>
public class ArithmeticEvaluatorTests
{
    const double Tolerance = 1e-12;

    #region Addition  (Python: +)

    [Test]
    public void Addition_IntInt_ReturnsInt()
    {
        // Python: 2 + 3 -> 5
        AssertResult(ArithmeticEvaluator.Add, L(2), L(3), DataType.Long, 5L);
    }

    [Test]
    public void Addition_FloatInt_ReturnsFloat()
    {
        // Python: 2.0 + 3 -> 5.0
        AssertResult(ArithmeticEvaluator.Add, D(2.0), L(3), DataType.Double, 5.0);
    }

    [Test]
    public void Addition_BoolInt_ReturnsInt()
    {
        // Python: True + 1 -> 2
        AssertResult(ArithmeticEvaluator.Add, B(true), L(1), DataType.Long, 2L);
    }

    [Test]
    public void Addition_StrStr_ReturnsStr()
    {
        // Python: "a" + "b" -> "ab"
        AssertResult(ArithmeticEvaluator.Add, S("a"), S("b"), DataType.Str, "ab");
    }

    [Test]
    public void Addition_ListList_ReturnsList()
    {
        // Python: [1] + [2] -> [1, 2]
        AssertValueResult(ArithmeticEvaluator.Add, List(L(1)), List(L(2)), List(L(1), L(2)));
    }

    [Test]
    public void Addition_IntNone_RaisesTypeError()
    {
        // Python: 2 + None -> TypeError
        AssertTypeError(
            () => Evaluate(ArithmeticEvaluator.Add, L(2), SourceValue.None),
            "+",
            "int",
            "NoneType");
    }

    #endregion

    #region Subtraction  (Python: -)

    [Test]
    public void Subtraction_IntInt_ReturnsInt()
    {
        // Python: 5 - 3 -> 2
        AssertResult(ArithmeticEvaluator.Subtract, L(5), L(3), DataType.Long, 2L);
    }

    [Test]
    public void Subtraction_FloatInt_ReturnsFloat()
    {
        // Python: 2.5 - 1 -> 1.5
        AssertResult(ArithmeticEvaluator.Subtract, D(2.5), L(1), DataType.Double, 1.5);
    }

    [Test]
    public void Subtraction_StrStr_RaisesTypeError()
    {
        // Python: "a" - "b" -> TypeError
        AssertTypeError(
            () => Evaluate(ArithmeticEvaluator.Subtract, S("a"), S("b")),
            "-",
            "str",
            "str");
    }

    #endregion

    #region Multiplication  (Python: *)

    [Test]
    public void Multiplication_IntInt_ReturnsInt()
    {
        // Python: 7 * 8 -> 56
        AssertResult(ArithmeticEvaluator.Multiply, L(7), L(8), DataType.Long, 56L);
    }

    [Test]
    public void Multiplication_FloatInt_ReturnsFloat()
    {
        // Python: 2.0 * 3 -> 6.0
        AssertResult(ArithmeticEvaluator.Multiply, D(2.0), L(3), DataType.Double, 6.0);
    }

    [Test]
    public void Multiplication_StrInt_ReturnsRepeatedStr()
    {
        // Python: "ab" * 3 -> "ababab"
        AssertResult(ArithmeticEvaluator.Multiply, S("ab"), L(3), DataType.Str, "ababab");
    }

    [Test]
    public void Multiplication_IntStr_ReturnsRepeatedStr()
    {
        // Python: 3 * "ab" -> "ababab"
        AssertResult(ArithmeticEvaluator.Multiply, L(3), S("ab"), DataType.Str, "ababab");
    }

    [Test]
    public void Multiplication_StrZero_ReturnsEmptyStr()
    {
        // Python: "ab" * 0 -> ""
        AssertResult(ArithmeticEvaluator.Multiply, S("ab"), L(0), DataType.Str, string.Empty);
    }

    [Test]
    public void Multiplication_StrNegative_ReturnsEmptyStr()
    {
        // Python: "ab" * -1 -> ""
        AssertResult(ArithmeticEvaluator.Multiply, S("ab"), L(-1), DataType.Str, string.Empty);
    }

    [Test]
    public void Multiplication_BoolStr_ReturnsRepeatedStr()
    {
        // Python: True * "ab" -> "ab"
        AssertResult(ArithmeticEvaluator.Multiply, B(true), S("ab"), DataType.Str, "ab");
    }

    [Test]
    public void Multiplication_FalseStr_ReturnsEmptyStr()
    {
        // Python: False * "ab" -> ""
        AssertResult(ArithmeticEvaluator.Multiply, B(false), S("ab"), DataType.Str, string.Empty);
    }

    [Test]
    public void Multiplication_ListInt_ReturnsRepeatedList()
    {
        // Python: [1] * 3 -> [1, 1, 1]
        AssertValueResult(
            ArithmeticEvaluator.Multiply,
            List(L(1)),
            L(3),
            List(L(1), L(1), L(1)));
    }

    [Test]
    public void Multiplication_IntList_ReturnsRepeatedList()
    {
        // Python: 3 * [1] -> [1, 1, 1]
        AssertValueResult(
            ArithmeticEvaluator.Multiply,
            L(3),
            List(L(1)),
            List(L(1), L(1), L(1)));
    }

    [Test]
    public void Multiplication_ListZero_ReturnsEmptyList()
    {
        // Python: [1] * 0 -> []
        AssertValueResult(ArithmeticEvaluator.Multiply, List(L(1)), L(0), List());
    }

    [Test]
    public void Multiplication_ListNegative_ReturnsEmptyList()
    {
        // Python: [1] * -1 -> []
        AssertValueResult(ArithmeticEvaluator.Multiply, List(L(1)), L(-1), List());
    }

    [Test]
    public void Multiplication_BoolList_ReturnsRepeatedList()
    {
        // Python: True * [1] -> [1]
        AssertValueResult(ArithmeticEvaluator.Multiply, B(true), List(L(1)), List(L(1)));
    }

    [Test]
    public void Multiplication_FalseList_ReturnsEmptyList()
    {
        // Python: False * [1] -> []
        AssertValueResult(ArithmeticEvaluator.Multiply, B(false), List(L(1)), List());
    }

    [Test]
    public void Multiplication_EmptySequenceByLargestInt_ReturnsEmptySequence()
    {
        // Python: '' * 9223372036854775807 -> '' and [] * 9223372036854775807 -> []
        AssertResult(ArithmeticEvaluator.Multiply, S(""), L(long.MaxValue), DataType.Str, "");
        AssertValueResult(ArithmeticEvaluator.Multiply, List(), L(long.MaxValue), List());
    }

    [Test]
    public void Multiplication_SequenceBySmallestInt_ReturnsEmptySequence()
    {
        // Python: 'ab' * (-9223372036854775807 - 1) -> '' and [1] * (-9223372036854775807 - 1) -> []
        AssertResult(ArithmeticEvaluator.Multiply, S("ab"), L(long.MinValue), DataType.Str, "");
        AssertValueResult(ArithmeticEvaluator.Multiply, List(L(1)), L(long.MinValue), List());
    }

    // Python: 'a' * 9223372036854775807 and [1] * 9223372036854775807 -> MemoryError. In the other
    // cases the result would have just over 2**31 - 1 items, the most a .NET string or list can
    // hold. CPython builds those when it has the memory; Chow refuses them before building anything.
    [TestCase(1, long.MaxValue)]
    [TestCase(1, int.MaxValue + 1L)]
    [TestCase(2, 1L << 30)]
    [TestCase(3, 715827883L)]
    public void Multiplication_SequenceByCountPastSizeLimit_RaisesMemoryError(int length, long count)
    {
        var str = S(new string('a', length));
        var list = List(Enumerable.Repeat(L(1), length).ToArray());

        Assert.Throws<MemoryException>(() => Evaluate(ArithmeticEvaluator.Multiply, str, L(count)));
        Assert.Throws<MemoryException>(() => Evaluate(ArithmeticEvaluator.Multiply, L(count), str));
        Assert.Throws<MemoryException>(() => Evaluate(ArithmeticEvaluator.Multiply, list, L(count)));
        Assert.Throws<MemoryException>(() => Evaluate(ArithmeticEvaluator.Multiply, L(count), list));
    }

    [Test]
    public void Multiplication_StrTooLongToAllocate_RaisesMemoryError()
    {
        // 2**31 - 1 characters is within the size limit but longer than any .NET string, so the
        // runtime refuses the allocation outright and the test uses no memory.
        Assert.Throws<MemoryException>(
            () => Evaluate(ArithmeticEvaluator.Multiply, S("a"), L(int.MaxValue)));
    }

    [Test]
    public void Multiplication_StrFloat_RaisesTypeError()
    {
        // Python: "a" * 2.5 -> TypeError
        AssertTypeError(
            () => Evaluate(ArithmeticEvaluator.Multiply, S("a"), D(2.5)),
            "*",
            "str",
            "float");
    }

    #endregion

    #region Division  (Python: /)

    [Test]
    public void Division_IntInt_ReturnsFloat()
    {
        // Python: 9 / 3 -> 3.0
        AssertResult(ArithmeticEvaluator.Divide, L(9), L(3), DataType.Double, 3.0);
    }

    [Test]
    public void Division_IntInt_WithRemainder_ReturnsFloat()
    {
        // Python: 7 / 2 -> 3.5
        AssertResult(ArithmeticEvaluator.Divide, L(7), L(2), DataType.Double, 3.5);
    }

    [Test]
    public void Division_ByZero_RaisesZeroDivisionError()
    {
        // Python: 1 / 0 -> ZeroDivisionError
        Assert.Throws<ZeroDivisionException>(
            () => Evaluate(ArithmeticEvaluator.Divide, L(1), L(0)));
    }

    [Test]
    public void Division_IntNone_RaisesTypeError()
    {
        // Python: 2 / None -> TypeError
        AssertTypeError(
            () => Evaluate(ArithmeticEvaluator.Divide, L(2), SourceValue.None),
            "/",
            "int",
            "NoneType");
    }

    [Test]
    public void Division_ListInt_RaisesTypeError()
    {
        // Python: [] / 2 -> TypeError
        AssertTypeError(
            () => Evaluate(ArithmeticEvaluator.Divide, List(), L(2)),
            "/",
            "list",
            "int");
    }

    #endregion

    #region Modulus  (Python: %)

    [Test]
    public void Modulus_PositiveOperands_ReturnsInt()
    {
        // Python: 7 % 3 -> 1
        AssertResult(ArithmeticEvaluator.Mod, L(7), L(3), DataType.Long, 1L);
    }

    [Test]
    public void Modulus_NegativeDividend_ReturnsInt()
    {
        // Python: -3 % 2 -> 1
        AssertResult(ArithmeticEvaluator.Mod, L(-3), L(2), DataType.Long, 1L);
    }

    [Test]
    public void Modulus_NegativeDivisor_ReturnsInt()
    {
        // Python: 3 % -2 -> -1
        AssertResult(ArithmeticEvaluator.Mod, L(3), L(-2), DataType.Long, -1L);
    }

    [Test]
    public void Modulus_BothNegative_ReturnsInt()
    {
        // Python: -17 % -4 -> -1
        AssertResult(ArithmeticEvaluator.Mod, L(-17), L(-4), DataType.Long, -1L);
    }

    [Test]
    public void Modulus_ByZero_RaisesZeroDivisionError()
    {
        // Python: 7 % 0 -> ZeroDivisionError
        Assert.Throws<ZeroDivisionException>(
            () => Evaluate(ArithmeticEvaluator.Mod, L(7), L(0)));
    }

    // Python: left % right -> expected
    [TestCase(5L, long.MaxValue, 5L)]
    [TestCase(-5L, long.MaxValue, 9223372036854775802L)]
    [TestCase(5L, -long.MaxValue, -9223372036854775802L)]
    [TestCase(-5L, -long.MaxValue, -5L)]
    [TestCase(4611686018427387904L, 4611686018427387905L, 4611686018427387904L)]
    [TestCase(-4611686018427387904L, 4611686018427387905L, 1L)]
    [TestCase(long.MinValue, long.MaxValue, 9223372036854775806L)]
    [TestCase(long.MaxValue, long.MinValue, -1L)]
    [TestCase(5L, long.MinValue, -9223372036854775803L)]
    [TestCase(-5L, long.MinValue, -5L)]
    [TestCase(long.MinValue, -1L, 0L)]
    [TestCase(long.MaxValue, -1L, 0L)]
    [TestCase(7L, -1L, 0L)]
    [TestCase(-7L, -1L, 0L)]
    [TestCase(6L, -3L, 0L)]
    public void Modulus_LargeOrMinusOneOperand_ReturnsPythonResult(long left, long right, long expected)
    {
        AssertResult(ArithmeticEvaluator.Mod, L(left), L(right), DataType.Long, expected);
    }

    [Test]
    public void ModulusAndFloorDivision_EveryEdgeValuePair_MatchUnboundedIntegers()
    {
        long[] edgeValues =
        [
            long.MinValue, long.MinValue + 1, -(1L << 62) - 1, -(1L << 62), -7, -3, -2, -1,
            0, 1, 2, 3, 7, 1L << 62, (1L << 62) + 1, long.MaxValue - 1, long.MaxValue
        ];

        foreach (var left in edgeValues)
        {
            foreach (var right in edgeValues)
            {
                if (right == 0)
                {
                    continue;
                }

                // Floor division done in integers of any size, as Python does it.
                var quotient = BigInteger.DivRem(left, right, out var remainder);

                if (!remainder.IsZero && remainder.Sign != Math.Sign(right))
                {
                    quotient -= 1;
                    remainder += right;
                }

                Assert.That(
                    Evaluate(ArithmeticEvaluator.Mod, L(left), L(right)).ToLong(),
                    Is.EqualTo((long)remainder),
                    $"{left} % {right}");

                // One quotient doesn't fit in 64 bits, the smallest integer divided by -1, and
                // comes back as a bigger int.
                AssertSameValue(
                    Evaluate(ArithmeticEvaluator.EvaluateFloorDivision, L(left), L(right)),
                    new SourceValue(quotient),
                    $"{left} // {right}");
            }
        }
    }

    #endregion

    #region Floor Division  (Python: //)

    [Test]
    public void FloorDivision_PositiveOperands_ReturnsInt()
    {
        // Python: 17 // 4 -> 4
        AssertResult(ArithmeticEvaluator.EvaluateFloorDivision, L(17), L(4), DataType.Long, 4L);
    }

    [Test]
    public void FloorDivision_NegativeDividend_ReturnsInt()
    {
        // Python: -17 // 4 -> -5
        AssertResult(ArithmeticEvaluator.EvaluateFloorDivision, L(-17), L(4), DataType.Long, -5L);
    }

    [Test]
    public void FloorDivision_NegativeDivisor_ReturnsInt()
    {
        // Python: 17 // -4 -> -5
        AssertResult(ArithmeticEvaluator.EvaluateFloorDivision, L(17), L(-4), DataType.Long, -5L);
    }

    [Test]
    public void FloorDivision_BothNegative_ReturnsInt()
    {
        // Python: -17 // -4 -> 4
        AssertResult(ArithmeticEvaluator.EvaluateFloorDivision, L(-17), L(-4), DataType.Long, 4L);
    }

    [Test]
    public void FloorDivision_FloatOperands_ReturnsFloat()
    {
        // Python: 7.5 // 2.1 -> 3.0
        AssertResult(ArithmeticEvaluator.EvaluateFloorDivision, D(7.5), D(2.1), DataType.Double, 3.0);
    }

    // Python: left // right -> expected
    [TestCase(long.MaxValue, -1L, -long.MaxValue)]
    [TestCase(7L, -1L, -7L)]
    [TestCase(-7L, -1L, 7L)]
    [TestCase(long.MinValue, long.MaxValue, -2L)]
    [TestCase(long.MaxValue, long.MinValue, -1L)]
    [TestCase(long.MinValue, 3L, -3074457345618258603L)]
    [TestCase(long.MinValue, -3L, 3074457345618258602L)]
    public void FloorDivision_LargeOrMinusOneOperand_ReturnsPythonResult(long left, long right, long expected)
    {
        AssertResult(ArithmeticEvaluator.EvaluateFloorDivision, L(left), L(right), DataType.Long, expected);
    }

    [Test]
    public void FloorDivision_SmallestIntByMinusOne_ReturnsIntPast64Bits()
    {
        // Python: (-9223372036854775807 - 1) // -1 -> 9223372036854775808, one past the largest
        // 64-bit integer.
        var result = Evaluate(ArithmeticEvaluator.EvaluateFloorDivision, L(long.MinValue), L(-1));

        AssertSameValue(result, Value("9223372036854775808"), "(-9223372036854775807 - 1) // -1");
    }

    [Test]
    public void FloorDivision_ListInt_RaisesTypeErrorWithFloorDivideOperator()
    {
        // Python: [] // 2 -> TypeError
        AssertTypeError(
            () => Evaluate(ArithmeticEvaluator.EvaluateFloorDivision, List(), L(2)),
            "//",
            "list",
            "int");
    }

    #endregion

    #region Exponentiation  (Python: **)

    [Test]
    public void Exponentiation_IntInt_ReturnsInt()
    {
        // Python: 2 ** 3 -> 8
        AssertResult(ArithmeticEvaluator.Pow, L(2), L(3), DataType.Long, 8L);
    }

    [Test]
    public void Exponentiation_NegativeExponent_ReturnsFloat()
    {
        // Python: 2 ** -3 -> 0.125
        AssertResult(ArithmeticEvaluator.Pow, L(2), L(-3), DataType.Double, 0.125);
    }

    [Test]
    public void Exponentiation_ZeroToZero_ReturnsInt()
    {
        // Python: 0 ** 0 -> 1
        AssertResult(ArithmeticEvaluator.Pow, L(0), L(0), DataType.Long, 1L);
    }

    [Test]
    public void Exponentiation_ZeroToNegative_RaisesZeroDivisionError()
    {
        // Python: 0 ** -1 -> ZeroDivisionError
        Assert.Throws<ZeroDivisionException>(
            () => Evaluate(ArithmeticEvaluator.Pow, L(0), L(-1)));
    }

    [Test]
    public void Exponentiation_LargeIntExponent_ReturnsExactInt()
    {
        // Python: 10 ** 16 -> 10000000000000000
        AssertResult(ArithmeticEvaluator.Pow, L(10), L(16), DataType.Long, 10_000_000_000_000_000L);
    }

    [Test]
    public void Exponentiation_FloatBase_ReturnsFloat()
    {
        // Python: 2.0 ** 3 -> 8.0
        AssertResult(ArithmeticEvaluator.Pow, D(2.0), L(3), DataType.Double, 8.0);
    }

    [Test]
    public void Exponentiation_NegativeBase_ReturnsInt()
    {
        // Python: (-2) ** 3 -> -8
        AssertResult(ArithmeticEvaluator.Pow, L(-2), L(3), DataType.Long, -8L);
    }

    [Test]
    public void Exponentiation_NegativeExponentLargerBase_ReturnsFloat()
    {
        // Python: 11 ** -3 -> 0.0007513148009015778
        AssertResult(
            ArithmeticEvaluator.Pow,
            L(11),
            L(-3),
            DataType.Double,
            0.0007513148009015778);
    }

    #endregion

    #region Negation  (Python: unary -)

    [Test]
    public void Negation_True_ReturnsInt()
    {
        // Python: -True -> -1
        AssertUnaryResult(ArithmeticEvaluator.EvaluateNegation, B(true), DataType.Long, -1L);
    }

    [Test]
    public void Negation_False_ReturnsInt()
    {
        // Python: -False -> 0
        AssertUnaryResult(ArithmeticEvaluator.EvaluateNegation, B(false), DataType.Long, 0L);
    }

    [Test]
    public void Negation_Int_ReturnsInt()
    {
        // Python: -3 -> -3
        AssertUnaryResult(ArithmeticEvaluator.EvaluateNegation, L(3), DataType.Long, -3L);
    }

    [Test]
    public void Negation_Float_ReturnsFloat()
    {
        // Python: -3.5 -> -3.5
        AssertUnaryResult(ArithmeticEvaluator.EvaluateNegation, D(3.5), DataType.Double, -3.5);
    }

    [Test]
    public void Negation_Str_RaisesTypeError()
    {
        // Python: -"a" -> TypeError
        AssertUnaryTypeError(
            () => Evaluate(ArithmeticEvaluator.EvaluateNegation, S("a")),
            "-",
            "str");
    }

    #endregion

    #region Ints past 64 bits

    // Python: left <op> right -> expected. Verified against Python 3.11.0 on 2026-12-26.
    [TestCase("+", "9223372036854775807", "1", "9223372036854775808")]
    [TestCase("+", "-9223372036854775808", "-1", "-9223372036854775809")]
    [TestCase("+", "9223372036854775807", "9223372036854775807", "18446744073709551614")]
    [TestCase("+", "-9223372036854775808", "-9223372036854775808", "-18446744073709551616")]
    [TestCase("+", "2**64", "1", "18446744073709551617")]
    [TestCase("+", "2**64", "-(2**64)", "0")]
    [TestCase("+", "-(2**64)", "2**64 - 5", "-5")]
    [TestCase("+", "2**64", "2**64", "36893488147419103232")]
    [TestCase("+", "2**64", "True", "18446744073709551617")]
    [TestCase("+", "True", "2**64", "18446744073709551617")]
    [TestCase("+", "2**64", "1.5", "1.8446744073709552e+19")]
    [TestCase("+", "1.5", "2**64", "1.8446744073709552e+19")]
    [TestCase("-", "-9223372036854775808", "1", "-9223372036854775809")]
    [TestCase("-", "9223372036854775807", "-1", "9223372036854775808")]
    [TestCase("-", "0", "-9223372036854775808", "9223372036854775808")]
    [TestCase("-", "-9223372036854775808", "9223372036854775807", "-18446744073709551615")]
    [TestCase("-", "2**64", "1", "18446744073709551615")]
    [TestCase("-", "1", "2**64", "-18446744073709551615")]
    [TestCase("-", "2**64", "2**64", "0")]
    [TestCase("-", "2**64", "2**64 - 7", "7")]
    [TestCase("-", "2**64", "False", "18446744073709551616")]
    [TestCase("-", "2**64", "0.5", "1.8446744073709552e+19")]
    [TestCase("-", "0.5", "2**64", "-1.8446744073709552e+19")]
    [TestCase("*", "9223372036854775807", "2", "18446744073709551614")]
    [TestCase("*", "3037000499", "3037000499", "9223372030926249001")]
    [TestCase("*", "3037000500", "3037000500", "9223372037000250000")]
    [TestCase("*", "-3037000500", "3037000500", "-9223372037000250000")]
    [TestCase("*", "4294967296", "2147483648", "9223372036854775808")]
    [TestCase("*", "4294967296", "-2147483648", "-9223372036854775808")]
    [TestCase("*", "-9223372036854775808", "-1", "9223372036854775808")]
    [TestCase("*", "-1", "-9223372036854775808", "9223372036854775808")]
    [TestCase("*", "2**32", "2**32", "18446744073709551616")]
    [TestCase("*", "2**64", "2**64", "340282366920938463463374607431768211456")]
    [TestCase("*", "2**64", "-1", "-18446744073709551616")]
    [TestCase("*", "2**64", "0", "0")]
    [TestCase("*", "2**64", "False", "0")]
    [TestCase("*", "True", "2**64", "18446744073709551616")]
    [TestCase("*", "2**64", "0.5", "9.223372036854776e+18")]
    [TestCase("*", "0.5", "2**64", "9.223372036854776e+18")]
    [TestCase("/", "2**64", "2**10", "1.8014398509481984e+16")]
    [TestCase("/", "2**64 + 1", "3", "6.148914691236517e+18")]
    [TestCase("/", "2**64", "-7", "-2.6352491533870787e+18")]
    [TestCase("/", "10**400", "10**399", "10.0")]
    [TestCase("/", "1", "10**400", "0.0")]
    [TestCase("/", "-1", "10**400", "-0.0")]
    [TestCase("/", "2**64", "0.5", "3.6893488147419103e+19")]
    [TestCase("/", "1.5", "2**64", "8.131516293641283e-20")]
    [TestCase("/", "2**64", "True", "1.8446744073709552e+19")]
    [TestCase("//", "-9223372036854775808", "-1", "9223372036854775808")]
    [TestCase("//", "2**64", "7", "2635249153387078802")]
    [TestCase("//", "-(2**64)", "7", "-2635249153387078803")]
    [TestCase("//", "2**64", "-7", "-2635249153387078803")]
    [TestCase("//", "7", "-(2**64)", "-1")]
    [TestCase("//", "-7", "2**64", "-1")]
    [TestCase("//", "2**64", "2**64", "1")]
    [TestCase("//", "2**70", "2**64 + 1", "63")]
    [TestCase("//", "2**64", "2.5", "7.378697629483821e+18")]
    [TestCase("%", "-9223372036854775808", "-1", "0")]
    [TestCase("%", "2**64", "-7", "-5")]
    [TestCase("%", "-(2**64)", "7", "5")]
    [TestCase("%", "7", "-(2**64)", "-18446744073709551609")]
    [TestCase("%", "-7", "2**64", "18446744073709551609")]
    [TestCase("%", "2**64", "2**64", "0")]
    [TestCase("%", "2**64 + 5", "2**64", "5")]
    [TestCase("%", "2**64", "2.5", "1.0")]
    [TestCase("**", "2", "62", "4611686018427387904")]
    [TestCase("**", "2", "63", "9223372036854775808")]
    [TestCase("**", "2", "64", "18446744073709551616")]
    [TestCase("**", "-2", "63", "-9223372036854775808")]
    [TestCase("**", "-2", "64", "18446744073709551616")]
    [TestCase("**", "3", "39", "4052555153018976267")]
    [TestCase("**", "3", "40", "12157665459056928801")]
    [TestCase("**", "3", "41", "36472996377170786403")]
    [TestCase("**", "7", "22", "3909821048582988049")]
    [TestCase("**", "7", "23", "27368747340080916343")]
    [TestCase("**", "10", "18", "1000000000000000000")]
    [TestCase("**", "10", "19", "10000000000000000000")]
    [TestCase("**", "-10", "19", "-10000000000000000000")]
    [TestCase("**", "5", "30", "931322574615478515625")]
    [TestCase("**", "2**64", "2", "340282366920938463463374607431768211456")]
    [TestCase("**", "2**64", "0", "1")]
    [TestCase("**", "0", "2**64", "0")]
    [TestCase("**", "1", "2**64", "1")]
    [TestCase("**", "-1", "2**64", "1")]
    [TestCase("**", "-1", "2**64 + 1", "-1")]
    [TestCase("**", "True", "2**64", "1")]
    [TestCase("**", "2**64", "-1", "5.421010862427522e-20")]
    [TestCase("**", "2**64", "0.5", "4294967296.0")]
    [TestCase("**", "2", "-(2**64)", "0.0")]
    public void Operator_OperandOrResultPast64Bits_MatchesPython(string op, string left, string right, string expected)
    {
        var result = Evaluate(BinaryOperators[op], Value(left), Value(right));

        AssertSameValue(result, Value(expected), $"{left} {op} {right}");
    }

    // Python: left <op> right -> OverflowError with this message
    [TestCase("*", "10**400", "1.0", "int too large to convert to float")]
    [TestCase("+", "10**400", "1.5", "int too large to convert to float")]
    [TestCase("-", "1.5", "10**400", "int too large to convert to float")]
    [TestCase("/", "10**400", "1.5", "int too large to convert to float")]
    [TestCase("//", "10**400", "1.5", "int too large to convert to float")]
    [TestCase("%", "10**400", "1.5", "int too large to convert to float")]
    [TestCase("**", "10**400", "0.5", "int too large to convert to float")]
    [TestCase("**", "10**400", "-1", "int too large to convert to float")]
    [TestCase("/", "10**400", "3", "integer division result too large for a float")]
    [TestCase("/", "2**1024", "1", "integer division result too large for a float")]
    [TestCase("*", "'a'", "2**64", "cannot fit 'int' into an index-sized integer")]
    [TestCase("*", "2**64", "'a'", "cannot fit 'int' into an index-sized integer")]
    [TestCase("*", "'a'", "-(2**64)", "cannot fit 'int' into an index-sized integer")]
    [TestCase("*", "''", "2**64", "cannot fit 'int' into an index-sized integer")]
    public void Operator_IntTooLargeForItsUse_RaisesOverflowError(string op, string left, string right, string expectedMessage)
    {
        var exception = Assert.Throws<OverflowErrorException>(
            () => Evaluate(BinaryOperators[op], Value(left), Value(right)));

        Assert.That(exception!.Message, Is.EqualTo("OverflowError: " + expectedMessage));
    }

    [Test]
    public void Multiplication_ListByIntPast64Bits_RaisesOverflowError()
    {
        // Python: [1] * 2**64, 2**64 * [1], [1] * -(2**64) and [] * 2**64
        //         -> OverflowError: cannot fit 'int' into an index-sized integer
        var count = Value("2**64");
        var negativeCount = Value("-(2**64)");

        Assert.Throws<OverflowErrorException>(() => Evaluate(ArithmeticEvaluator.Multiply, List(L(1)), count));
        Assert.Throws<OverflowErrorException>(() => Evaluate(ArithmeticEvaluator.Multiply, count, List(L(1))));
        Assert.Throws<OverflowErrorException>(() => Evaluate(ArithmeticEvaluator.Multiply, List(L(1)), negativeCount));
        Assert.Throws<OverflowErrorException>(() => Evaluate(ArithmeticEvaluator.Multiply, List(), count));
    }

    // Python: 2**64 / 0, 2**64 // 0 and 2**64 % 0 -> ZeroDivisionError, and the same by 0.0
    [TestCase("/")]
    [TestCase("//")]
    [TestCase("%")]
    public void Operator_IntPast64BitsByZero_RaisesZeroDivisionError(string op)
    {
        Assert.Throws<ZeroDivisionException>(() => Evaluate(BinaryOperators[op], Value("2**64"), L(0)));
        Assert.Throws<ZeroDivisionException>(() => Evaluate(BinaryOperators[op], Value("2**64"), D(0.0)));
    }

    // Python: 2**64 + 'a', 'a' - 2**64, 2**64 / None -> TypeError naming 'int'
    [Test]
    public void Operator_IntPast64BitsWithNonNumber_RaisesTypeErrorNamingInt()
    {
        AssertTypeError(() => Evaluate(ArithmeticEvaluator.Add, Value("2**64"), S("a")), "+", "int", "str");
        AssertTypeError(() => Evaluate(ArithmeticEvaluator.Subtract, S("a"), Value("2**64")), "-", "str", "int");
        AssertTypeError(
            () => Evaluate(ArithmeticEvaluator.Divide, Value("2**64"), SourceValue.None),
            "/",
            "int",
            "NoneType");
    }

    // Python: -operand -> expected
    [TestCase("0", "0")]
    [TestCase("True", "-1")]
    [TestCase("9223372036854775807", "-9223372036854775807")]
    [TestCase("-9223372036854775808", "9223372036854775808")]
    [TestCase("9223372036854775808", "-9223372036854775808")]
    [TestCase("2**64", "-18446744073709551616")]
    [TestCase("-(2**64)", "18446744073709551616")]
    public void Negation_Int_ReturnsIntOfEitherSize(string operand, string expected)
    {
        var result = Evaluate(ArithmeticEvaluator.EvaluateNegation, Value(operand));

        AssertSameValue(result, Value(expected), $"-({operand})");
    }

    [Test]
    public void AdditionSubtractionAndMultiplication_EveryEdgeValuePair_MatchUnboundedIntegers()
    {
        // The square root of the 64-bit range sits between 3037000499 and 3037000500.
        long[] edgeValues =
        [
            long.MinValue, long.MinValue + 1, -(1L << 62) - 1, -(1L << 62), -3037000500, -3037000499, -(1L << 32),
            -(1L << 31), -7, -2, -1, 0, 1, 2, 7, (1L << 31) - 1, 1L << 31, 1L << 32, 3037000499, 3037000500,
            1L << 62, (1L << 62) + 1, long.MaxValue - 1, long.MaxValue
        ];

        foreach (var left in edgeValues)
        {
            foreach (var right in edgeValues)
            {
                AssertSameValue(
                    Evaluate(ArithmeticEvaluator.Add, L(left), L(right)),
                    new SourceValue((BigInteger)left + right),
                    $"{left} + {right}");

                AssertSameValue(
                    Evaluate(ArithmeticEvaluator.Subtract, L(left), L(right)),
                    new SourceValue((BigInteger)left - right),
                    $"{left} - {right}");

                AssertSameValue(
                    Evaluate(ArithmeticEvaluator.Multiply, L(left), L(right)),
                    new SourceValue((BigInteger)left * right),
                    $"{left} * {right}");
            }
        }
    }

    // Chow's own limit: a power that could need more than 2**31 - 1 bits is refused before it is
    // built. CPython has no limit and works on one until memory runs out, so these were not run.
    [TestCase("2", "2**31")]
    [TestCase("2", "2**64")]
    [TestCase("2**64", "2**40")]
    public void Exponentiation_ResultPastTheSizeLimit_RaisesMemoryError(string left, string right)
    {
        Assert.Throws<MemoryException>(() => Evaluate(ArithmeticEvaluator.Pow, Value(left), Value(right)));
    }

    #endregion

    #region Helpers

    static readonly Dictionary<string, EvaluateBinary> BinaryOperators = new()
    {
        ["+"] = ArithmeticEvaluator.Add,
        ["-"] = ArithmeticEvaluator.Subtract,
        ["*"] = ArithmeticEvaluator.Multiply,
        ["/"] = ArithmeticEvaluator.Divide,
        ["//"] = ArithmeticEvaluator.EvaluateFloorDivision,
        ["%"] = ArithmeticEvaluator.Mod,
        ["**"] = ArithmeticEvaluator.Pow
    };

    static SourceValue Value(string text) => PythonNotation.Value(text);

    // The same kind of value with the same contents: an int of the same size, a float with the
    // same bits (so 0.0 is not -0.0), the same bool or the same string.
    static void AssertSameValue(SourceValue actual, SourceValue expected, string what)
    {
        Assert.That(actual.DataType, Is.EqualTo(expected.DataType), what);
        Assert.That(actual.Equals(expected), Is.True, $"{what}: expected {expected}, but was {actual}");
    }

    static SourceValue L(long value) => new SourceValue(value);

    static SourceValue D(double value) => new SourceValue(value);

    static SourceValue B(bool value) => new SourceValue(value);

    static SourceValue S(string value) => new SourceValue(value);

    static SourceValue List(params SourceValue[] values)
    {
        var list = new SourceList();

        foreach (var value in values)
        {
            list.AppendItem(value);
        }

        return new SourceValue(list);
    }

    static SourceValue Evaluate(EvaluateBinary evaluate, SourceValue left, SourceValue right)
    {
        return evaluate(ref right, ref left);
    }

    static SourceValue Evaluate(EvaluateUnary evaluate, SourceValue operand)
    {
        return evaluate(ref operand);
    }

    static void AssertResult(
        EvaluateBinary evaluate,
        SourceValue left,
        SourceValue right,
        DataType expectedDataType,
        long expectedLong)
    {
        var result = Evaluate(evaluate, left, right);

        Assert.That(result.DataType, Is.EqualTo(expectedDataType));
        Assert.That(result.ToLong(), Is.EqualTo(expectedLong));
    }

    static void AssertResult(
        EvaluateBinary evaluate,
        SourceValue left,
        SourceValue right,
        DataType expectedDataType,
        double expectedDouble)
    {
        var result = Evaluate(evaluate, left, right);

        Assert.That(result.DataType, Is.EqualTo(expectedDataType));
        Assert.That(result.ToDouble(), Is.EqualTo(expectedDouble).Within(Tolerance));
    }

    static void AssertResult(
        EvaluateBinary evaluate,
        SourceValue left,
        SourceValue right,
        DataType expectedDataType,
        string expectedString)
    {
        var result = Evaluate(evaluate, left, right);

        Assert.That(result.DataType, Is.EqualTo(expectedDataType));
        Assert.That(result.ToString(), Is.EqualTo(expectedString));
    }

    static void AssertValueResult(
        EvaluateBinary evaluate,
        SourceValue left,
        SourceValue right,
        SourceValue expectedValue)
    {
        var result = Evaluate(evaluate, left, right);

        Assert.That(
            ComparisonEvaluator.EvaluateEqual(ref result, ref expectedValue).ToBool(),
            Is.True,
            $"Expected {expectedValue}, but was {result}");
    }

    static void AssertUnaryResult(
        EvaluateUnary evaluate,
        SourceValue operand,
        DataType expectedDataType,
        long expectedLong)
    {
        var result = Evaluate(evaluate, operand);

        Assert.That(result.DataType, Is.EqualTo(expectedDataType));
        Assert.That(result.ToLong(), Is.EqualTo(expectedLong));
    }

    static void AssertUnaryResult(
        EvaluateUnary evaluate,
        SourceValue operand,
        DataType expectedDataType,
        double expectedDouble)
    {
        var result = Evaluate(evaluate, operand);

        Assert.That(result.DataType, Is.EqualTo(expectedDataType));
        Assert.That(result.ToDouble(), Is.EqualTo(expectedDouble).Within(Tolerance));
    }

    static void AssertTypeError(TestDelegate action, string op, string leftType, string rightType)
    {
        var ex = Assert.Throws<DataTypeException>(action);

        Assert.That(ex.Message, Does.Contain("TypeError: unsupported operand type(s) for " + op));
        Assert.That(ex.Message, Does.Contain("'" + leftType + "'"));
        Assert.That(ex.Message, Does.Contain("'" + rightType + "'"));
    }

    static void AssertUnaryTypeError(TestDelegate action, string op, string operandType)
    {
        var ex = Assert.Throws<DataTypeException>(action);

        Assert.That(ex.Message, Does.Contain("TypeError: bad operand type for unary " + op));
        Assert.That(ex.Message, Does.Contain("'" + operandType + "'"));
    }

    delegate SourceValue EvaluateBinary(ref SourceValue r, ref SourceValue l);

    delegate SourceValue EvaluateUnary(ref SourceValue operand);

    #endregion
}
