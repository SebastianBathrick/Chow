using Chow;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Expected values verified against Python 3.11.0 subprocess (2026-06-05), and the cases with an
/// int past 64 bits against Python 3.11.0 on 2026-12-26.
/// </summary>
public class ComparisonEvaluatorTests
{
    #region Equality  (Python: ==)

    [Test]
    public void Equality_IntInt_ReturnsTrue()
    {
        // Python: 1 == 1 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, L(1), L(1), true);
    }

    [Test]
    public void Equality_IntFloat_ReturnsTrue()
    {
        // Python: 1 == 1.0 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, L(1), D(1.0), true);
    }

    [Test]
    public void Equality_BoolInt_ReturnsTrue()
    {
        // Python: True == 1 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, B(true), L(1), true);
    }

    [Test]
    public void Equality_FalseIntZero_ReturnsTrue()
    {
        // Python: False == 0 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, B(false), L(0), true);
    }

    [Test]
    public void Equality_StrStr_ReturnsTrue()
    {
        // Python: "a" == "a" -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, S("a"), S("a"), true);
    }

    [Test]
    public void Equality_NoneNone_ReturnsTrue()
    {
        // Python: None == None -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, SourceValue.None, SourceValue.None, true);
    }

    [Test]
    public void Equality_IntStr_ReturnsFalse()
    {
        // Python: 1 == "1" -> False
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, L(1), S("1"), false);
    }

    [Test]
    public void Equality_NoneInt_ReturnsFalse()
    {
        // Python: None == 0 -> False
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, SourceValue.None, L(0), false);
    }

    [Test]
    public void Equality_ListListSameElements_ReturnsTrue()
    {
        // Python: [1, 2] == [1, 2] -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, List(L(1), L(2)), List(L(1), L(2)), true);
    }

    [Test]
    public void Equality_ListListDifferentElements_ReturnsFalse()
    {
        // Python: [1, 2] == [1, 3] -> False
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, List(L(1), L(2)), List(L(1), L(3)), false);
    }

    [Test]
    public void Equality_DictDictSameEntries_ReturnsTrue()
    {
        // Python: {'a': 1} == {'a': 1} -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, Dict(S("a"), L(1)), Dict(S("a"), L(1)), true);
    }

    [Test]
    public void Equality_DictDictDifferentEntries_ReturnsFalse()
    {
        // Python: {'a': 1} == {'a': 2} -> False
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, Dict(S("a"), L(1)), Dict(S("a"), L(2)), false);
    }

    #endregion

    #region Not Equal  (Python: !=)

    [Test]
    public void NotEqual_IntInt_ReturnsTrue()
    {
        // Python: 1 != 2 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateNotEqual, L(1), L(2), true);
    }

    [Test]
    public void NotEqual_IntFloat_ReturnsFalse()
    {
        // Python: 1 != 1.0 -> False
        AssertBoolResult(ComparisonEvaluator.EvaluateNotEqual, L(1), D(1.0), false);
    }

    [Test]
    public void NotEqual_BoolInt_ReturnsTrue()
    {
        // Python: True != 0 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateNotEqual, B(true), L(0), true);
    }

    [Test]
    public void NotEqual_StrStr_ReturnsTrue()
    {
        // Python: "a" != "b" -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateNotEqual, S("a"), S("b"), true);
    }

    [Test]
    public void NotEqual_NoneNone_ReturnsFalse()
    {
        // Python: None != None -> False
        AssertBoolResult(ComparisonEvaluator.EvaluateNotEqual, SourceValue.None, SourceValue.None, false);
    }

    [Test]
    public void NotEqual_IntStr_ReturnsTrue()
    {
        // Python: 1 != "1" -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateNotEqual, L(1), S("1"), true);
    }

    #endregion

    #region Less Than  (Python: <)

    [Test]
    public void Less_IntInt_ReturnsTrue()
    {
        // Python: 1 < 2 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateLess, L(1), L(2), true);
    }

    [Test]
    public void Less_IntFloat_ReturnsTrue()
    {
        // Python: 1 < 2.0 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateLess, L(1), D(2.0), true);
    }

    [Test]
    public void Less_BoolInt_ReturnsTrue()
    {
        // Python: True < 2 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateLess, B(true), L(2), true);
    }

    [Test]
    public void Less_FalseTrue_ReturnsTrue()
    {
        // Python: False < True -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateLess, B(false), B(true), true);
    }

    [Test]
    public void Less_StrStrAscending_ReturnsTrue()
    {
        // Python: "a" < "b" -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateLess, S("a"), S("b"), true);
    }

    [Test]
    public void Less_StrStrDescending_ReturnsFalse()
    {
        // Python: "b" < "a" -> False
        AssertBoolResult(ComparisonEvaluator.EvaluateLess, S("b"), S("a"), false);
    }

    [Test]
    public void Less_IntNone_RaisesTypeError()
    {
        // Python: 1 < None -> TypeError
        AssertTypeError(
            () => Evaluate(ComparisonEvaluator.EvaluateLess, L(1), SourceValue.None),
            "<",
            "int",
            "NoneType");
    }

    [Test]
    public void Less_StrInt_RaisesTypeError()
    {
        // Python: "a" < 1 -> TypeError
        AssertTypeError(
            () => Evaluate(ComparisonEvaluator.EvaluateLess, S("a"), L(1)),
            "<",
            "str",
            "int");
    }

    [Test]
    public void Less_NoneNone_RaisesTypeError()
    {
        // Python: None < None -> TypeError
        AssertTypeError(
            () => Evaluate(ComparisonEvaluator.EvaluateLess, SourceValue.None, SourceValue.None),
            "<",
            "NoneType",
            "NoneType");
    }

    #endregion

    #region Less Or Equal  (Python: <=)

    [Test]
    public void LessEqual_IntInt_ReturnsTrue()
    {
        // Python: 1 <= 1 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateLessEqual, L(1), L(1), true);
    }

    [Test]
    public void LessEqual_IntFloat_ReturnsTrue()
    {
        // Python: 1 <= 2.0 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateLessEqual, L(1), D(2.0), true);
    }

    [Test]
    public void LessEqual_StrStr_ReturnsTrue()
    {
        // Python: "a" <= "a" -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateLessEqual, S("a"), S("a"), true);
    }

    [Test]
    public void LessEqual_BoolInt_ReturnsTrue()
    {
        // Python: True <= 1 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateLessEqual, B(true), L(1), true);
    }

    [Test]
    public void LessEqual_NoneInt_RaisesTypeError()
    {
        // Python: None <= 1 -> TypeError
        AssertTypeError(
            () => Evaluate(ComparisonEvaluator.EvaluateLessEqual, SourceValue.None, L(1)),
            "<=",
            "NoneType",
            "int");
    }

    #endregion

    #region Greater Than  (Python: >)

    [Test]
    public void Greater_IntInt_ReturnsTrue()
    {
        // Python: 2 > 1 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateGreater, L(2), L(1), true);
    }

    [Test]
    public void Greater_FloatInt_ReturnsTrue()
    {
        // Python: 2.0 > 1 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateGreater, D(2.0), L(1), true);
    }

    [Test]
    public void Greater_BoolInt_ReturnsTrue()
    {
        // Python: True > 0 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateGreater, B(true), L(0), true);
    }

    [Test]
    public void Greater_StrStr_ReturnsTrue()
    {
        // Python: "b" > "a" -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateGreater, S("b"), S("a"), true);
    }

    [Test]
    public void Greater_IntNone_RaisesTypeError()
    {
        // Python: 1 > None -> TypeError
        AssertTypeError(
            () => Evaluate(ComparisonEvaluator.EvaluateGreater, L(1), SourceValue.None),
            ">",
            "int",
            "NoneType");
    }

    #endregion

    #region Greater Or Equal  (Python: >=)

    [Test]
    public void GreaterEqual_IntInt_ReturnsTrue()
    {
        // Python: 1 >= 1 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateGreaterEqual, L(1), L(1), true);
    }

    [Test]
    public void GreaterEqual_FloatInt_ReturnsTrue()
    {
        // Python: 2.0 >= 1 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateGreaterEqual, D(2.0), L(1), true);
    }

    [Test]
    public void GreaterEqual_StrStr_ReturnsTrue()
    {
        // Python: "a" >= "a" -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateGreaterEqual, S("a"), S("a"), true);
    }

    [Test]
    public void GreaterEqual_BoolInt_ReturnsTrue()
    {
        // Python: True >= 0 -> True
        AssertBoolResult(ComparisonEvaluator.EvaluateGreaterEqual, B(true), L(0), true);
    }

    [Test]
    public void GreaterEqual_NoneInt_RaisesTypeError()
    {
        // Python: None >= 0 -> TypeError
        AssertTypeError(
            () => Evaluate(ComparisonEvaluator.EvaluateGreaterEqual, SourceValue.None, L(0)),
            ">=",
            "NoneType",
            "int");
    }

    #endregion

    #region Ints past 64 bits

    // Python: (left > right) - (left < right), with 2 for a pair that has no order because one side
    // is NaN. Verified against Python 3.11.0 on 2026-12-26, where no pair raises: an int too large
    // for a float still compares with one.
    [TestCase("2**64", "2**64", 0)]
    [TestCase("2**64", "2**64 + 1", -1)]
    [TestCase("2**64 + 1", "2**64", 1)]
    [TestCase("2**64", "5", 1)]
    [TestCase("5", "2**64", -1)]
    [TestCase("-(2**64)", "5", -1)]
    [TestCase("5", "-(2**64)", 1)]
    [TestCase("-(2**64)", "-(2**64) - 1", 1)]
    [TestCase("2**64", "9223372036854775807", 1)]
    [TestCase("-(2**64)", "-9223372036854775808", -1)]
    [TestCase("9223372036854775808", "9223372036854775807", 1)]
    [TestCase("2**64", "True", 1)]
    [TestCase("False", "2**64", -1)]
    [TestCase("2**64", "1.8446744073709552e+19", 0)]
    [TestCase("1.8446744073709552e+19", "2**64", 0)]
    [TestCase("2**64 + 1", "1.8446744073709552e+19", 1)]
    [TestCase("1.8446744073709552e+19", "2**64 + 1", -1)]
    [TestCase("2**64 - 1", "1.8446744073709552e+19", -1)]
    [TestCase("10**30", "1e+30", -1)]
    [TestCase("1e+30", "10**30", 1)]
    [TestCase("1000000000000000019884624838656", "1e+30", 0)]
    [TestCase("2**64", "0.5", 1)]
    [TestCase("-(2**64)", "-0.5", -1)]
    [TestCase("10**400", "1.5", 1)]
    [TestCase("1.5", "10**400", -1)]
    [TestCase("-(10**400)", "1.5", -1)]
    [TestCase("10**400", "1.7976931348623157e+308", 1)]
    [TestCase("10**400", "inf", -1)]
    [TestCase("inf", "10**400", 1)]
    [TestCase("10**400", "-inf", 1)]
    [TestCase("-(10**400)", "-inf", 1)]
    [TestCase("-(10**400)", "inf", -1)]
    [TestCase("10**400", "nan", 2)]
    [TestCase("nan", "10**400", 2)]
    [TestCase("2**64", "nan", 2)]
    public void Comparison_IntPast64Bits_IsExact(string left, string right, int order)
    {
        var l = PythonNotation.Value(left);
        var r = PythonNotation.Value(right);

        AssertBoolResult(ComparisonEvaluator.EvaluateLess, l, r, order == -1);
        AssertBoolResult(ComparisonEvaluator.EvaluateLessEqual, l, r, order == -1 || order == 0);
        AssertBoolResult(ComparisonEvaluator.EvaluateGreater, l, r, order == 1);
        AssertBoolResult(ComparisonEvaluator.EvaluateGreaterEqual, l, r, order == 1 || order == 0);
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, l, r, order == 0);
        AssertBoolResult(ComparisonEvaluator.EvaluateNotEqual, l, r, order != 0);
    }

    [Test]
    public void Equality_IntPast64BitsWithAnotherType_ReturnsFalse()
    {
        // Python: 2**64 == 'a' -> False, 2**64 != 'a' -> True, 2**64 == None -> False
        var value = PythonNotation.Value("2**64");

        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, value, S("a"), false);
        AssertBoolResult(ComparisonEvaluator.EvaluateNotEqual, value, S("a"), true);
        AssertBoolResult(ComparisonEvaluator.EvaluateEqual, value, SourceValue.None, false);
    }

    [Test]
    public void Equality_ListsOfEqualIntAndFloatPast64Bits_ReturnsTrue()
    {
        // Python: [2**64] == [18446744073709551616.0] -> True
        AssertBoolResult(
            ComparisonEvaluator.EvaluateEqual,
            List(PythonNotation.Value("2**64")),
            List(D(18446744073709551616.0)),
            true);
    }

    [Test]
    public void Ordering_IntPast64BitsWithStr_RaisesTypeError()
    {
        // Python: 2**64 < 'a' -> TypeError
        AssertTypeError(
            () => Evaluate(ComparisonEvaluator.EvaluateLess, PythonNotation.Value("2**64"), S("a")),
            "<",
            "int",
            "str");
    }

    [Test]
    public void Identity_EqualIntsPast64Bits_IsByValue()
    {
        // Chow's own: `is` compares ints by value at every size. In CPython, 2**64 is 2**64 + 0 is
        // False, because the two are separate objects.
        var value = PythonNotation.Value("2**64");
        var same = PythonNotation.Value("2**63 * 2");
        var other = PythonNotation.Value("2**64 + 1");

        AssertBoolResult(ComparisonEvaluator.EvaluateIs, value, same, true);
        AssertBoolResult(ComparisonEvaluator.EvaluateIsNot, value, same, false);
        AssertBoolResult(ComparisonEvaluator.EvaluateIs, value, other, false);
        AssertBoolResult(ComparisonEvaluator.EvaluateIs, value, D(18446744073709551616.0), false);
    }

    #endregion

    #region Helpers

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

    static SourceValue Dict(SourceValue key, SourceValue value)
    {
        var dict = new SourceDict();
        dict.Add(key, value);
        return new SourceValue(dict);
    }

    static SourceValue Evaluate(EvaluateBinary evaluate, SourceValue left, SourceValue right)
    {
        return evaluate(ref right, ref left);
    }

    static void AssertBoolResult(
        EvaluateBinary evaluate,
        SourceValue left,
        SourceValue right,
        bool expectedBool)
    {
        var result = Evaluate(evaluate, left, right);

        Assert.That(result.DataType, Is.EqualTo(DataType.Bool));
        Assert.That(result.ToBool(), Is.EqualTo(expectedBool));
    }

    static void AssertTypeError(TestDelegate action, string op, string leftType, string rightType)
    {
        var ex = Assert.Throws<DataTypeException>(action);

        Assert.That(ex.Message, Does.Contain("TypeError: unsupported operand type(s) for " + op));
        Assert.That(ex.Message, Does.Contain("'" + leftType + "'"));
        Assert.That(ex.Message, Does.Contain("'" + rightType + "'"));
    }

    delegate SourceValue EvaluateBinary(ref SourceValue r, ref SourceValue l);

    #endregion
}
