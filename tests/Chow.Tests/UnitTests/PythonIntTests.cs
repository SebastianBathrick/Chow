using System.Globalization;
using System.Numerics;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Tests of <see cref="PythonInt"/>, and of how an int moves between its two sizes,
/// <see cref="DataType.Long"/> and <see cref="DataType.BigInt"/>.
/// <para>
/// Every table row was produced by CPython 3.11.0 on 2026-12-26, from the Python expression
/// written above its table. Ints are written the way Python writes them, such as
/// <c>2**64 + 1</c>, because most don't fit a C# literal; <see cref="PythonNotation"/> reads them.
/// Floats are written as the 64 bits of the double, so a result one unit off in the last place
/// fails.
/// </para>
/// <para>
/// The tests of 64-bit arithmetic use <see cref="BigInteger"/> as a reference model instead, over
/// seeded random operands.
/// </para>
/// </summary>
public class PythonIntTests
{
    const int OperationsPerSeed = 20000;
    const int PowersPerSeed = 4000;

    // Where 64-bit arithmetic changes behaviour: both ends of the range, the square root of the
    // range (3037000499 squared fits and 3037000500 squared doesn't), and the 32-bit limits that
    // the multiplication fast path tests for.
    static readonly long[] EdgeLongs =
    [
        long.MinValue, long.MinValue + 1, -(1L << 62) - 1, -(1L << 62), -3037000500, -3037000499,
        -(1L << 32), -(1L << 31) - 1, -(1L << 31), -(1L << 31) + 1, -7, -2, -1,
        0, 1, 2, 7, (1L << 31) - 1, 1L << 31, 1L << 32, 3037000499, 3037000500,
        1L << 62, (1L << 62) + 1, long.MaxValue - 1, long.MaxValue
    ];

    #region The two sizes of an int

    // A number that fits in 64 bits is always a Long. Equality, hashing and the operators' fast
    // paths all rely on it.
    [TestCase("0", false)]
    [TestCase("9223372036854775807", false)]
    [TestCase("-9223372036854775808", false)]
    [TestCase("9223372036854775808", true)]
    [TestCase("-9223372036854775809", true)]
    [TestCase("2**64", true)]
    [TestCase("-(2**64)", true)]
    [TestCase("2**64 - 2**64 + 5", false)]
    public void SourceValue_FromInt_IsBigIntOnlyPast64Bits(string value, bool isPast64Bits)
    {
        var result = new SourceValue(Int(value));

        Assert.That(result.DataType, Is.EqualTo(isPast64Bits ? DataType.BigInt : DataType.Long));
        Assert.That(result.ToBigInteger(), Is.EqualTo(Int(value)));
    }

    [Test]
    public void SourceValue_FromBoxedBigInteger_IsAnInt()
    {
        // What a host's BigInteger becomes on its way into Chow.
        object small = new BigInteger(5);
        object large = BigInteger.Pow(2, 64);

        Assert.That(new SourceValue(small).DataType, Is.EqualTo(DataType.Long));
        Assert.That(new SourceValue(large).DataType, Is.EqualTo(DataType.BigInt));
        Assert.That(new SourceValue(large).ToObject(), Is.EqualTo(large));
    }

    [Test]
    public void Equals_SameIntPast64Bits_IsEqualWithTheSameHashCode()
    {
        // The constant pool finds duplicates with Equals and GetHashCode.
        var value = new SourceValue(Int("2**64"));
        var same = new SourceValue(Int("2**63") * 2);
        var other = new SourceValue(Int("2**64 + 1"));

        Assert.That(value.Equals(same), Is.True);
        Assert.That(value.GetHashCode(), Is.EqualTo(same.GetHashCode()));
        Assert.That(value.Equals(other), Is.False);
    }

    [Test]
    public void ToLong_IntPast64Bits_RaisesOverflowError()
    {
        var exception = Assert.Throws<OverflowErrorException>(() => new SourceValue(Int("2**64")).ToLong());

        Assert.That(exception!.Message, Is.EqualTo("OverflowError: Python int too large to convert to C long"));
    }

    [TestCase("2**64")]
    [TestCase("-(2**64)")]
    public void ToBool_IntPast64Bits_IsTrue(string value)
    {
        Assert.That(new SourceValue(Int(value)).ToBool(), Is.True);
    }

    // Python: int(True), int(5), int(2**64), int(9.9), int(1e30), int('18446744073709551616')
    [Test]
    public void ToInteger_EachKindOfNumber_ReturnsTheIntOfEitherSize()
    {
        AssertInt(new SourceValue(true).ToInteger(), 1, "int(True)");
        AssertInt(new SourceValue(5L).ToInteger(), 5, "int(5)");
        AssertInt(new SourceValue(Int("2**64")).ToInteger(), Int("2**64"), "int(2**64)");
        AssertInt(new SourceValue(9.9).ToInteger(), 9, "int(9.9)");
        AssertInt(new SourceValue(1e30).ToInteger(), Int("1000000000000000019884624838656"), "int(1e30)");
        AssertInt(new SourceValue("18446744073709551616").ToInteger(), Int("2**64"), "int('18446744073709551616')");
    }

    #endregion

    #region 64-bit arithmetic that grows

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Arithmetic_OnRandom64BitInts_MatchesUnboundedIntegers(int seed)
    {
        var random = new Random(seed);

        for (var i = 0; i < OperationsPerSeed; i++)
        {
            AssertArithmetic(NextLong(random), NextLong(random));
        }
    }

    [Test]
    public void Arithmetic_OnEveryEdgeValuePair_MatchesUnboundedIntegers()
    {
        foreach (var left in EdgeLongs)
        {
            foreach (var right in EdgeLongs)
            {
                AssertArithmetic(left, right);
            }
        }
    }

    [TestCase(1)]
    [TestCase(2)]
    public void Pow_OnRandom64BitInts_MatchesUnboundedIntegers(int seed)
    {
        var random = new Random(seed);

        for (var i = 0; i < PowersPerSeed; i++)
        {
            // Mostly small bases, whose powers cross the 64-bit edge at many different exponents.
            var value = random.Next(4) == 0 ? NextLong(random) : random.Next(-40, 41);
            var exponent = random.Next(0, 70);

            AssertInt(PythonInt.Pow(value, exponent), BigInteger.Pow(value, exponent), $"{value} ** {exponent}");
        }
    }

    // Python: 0 ** n, 1 ** n and (-1) ** n for n = 9223372036854775807 and 9223372036854775806
    [TestCase(0L, long.MaxValue, 0L)]
    [TestCase(1L, long.MaxValue, 1L)]
    [TestCase(-1L, long.MaxValue, -1L)]
    [TestCase(-1L, long.MaxValue - 1, 1L)]
    public void Pow_BaseWhosePowersNeverGrow_ReturnsWithoutBuildingThePower(long value, long exponent, long expected)
    {
        AssertInt(PythonInt.Pow(value, exponent), expected, $"{value} ** {exponent}");
    }

    #endregion

    #region Floor division and modulo  (Python: //, %)

    // Python: left // right, left % right
    [TestCase("2**64", "7", "2635249153387078802", "2")]
    [TestCase("-(2**64)", "7", "-2635249153387078803", "5")]
    [TestCase("2**64", "-7", "-2635249153387078803", "-5")]
    [TestCase("-(2**64)", "-7", "2635249153387078802", "-2")]
    [TestCase("7", "-(2**64)", "-1", "-18446744073709551609")]
    [TestCase("-7", "2**64", "-1", "18446744073709551609")]
    [TestCase("7", "2**64", "0", "7")]
    [TestCase("-7", "-(2**64)", "0", "-7")]
    [TestCase("2**64", "2**32", "4294967296", "0")]
    [TestCase("-(2**64)", "2**32", "-4294967296", "0")]
    [TestCase("2**64", "-(2**64)", "-1", "0")]
    [TestCase("0", "2**64", "0", "0")]
    [TestCase("0", "-(2**64)", "0", "0")]
    [TestCase("2**70", "2**64 + 1", "63", "18446744073709551553")]
    [TestCase("-(2**70)", "2**64 + 1", "-64", "64")]
    [TestCase("2**70", "-(2**64) - 1", "-64", "-64")]
    [TestCase("10**30", "10**15 + 1", "999999999999999", "1")]
    [TestCase("-(10**30)", "10**15 + 1", "-1000000000000000", "1000000000000000")]
    [TestCase("10**30 + 7", "-(10**15)", "-1000000000000001", "-999999999999993")]
    [TestCase("-9223372036854775808", "-1", "9223372036854775808", "0")]
    [TestCase("7", "-2", "-4", "-1")]
    public void FloorDivideAndMod_EitherSign_MatchPython(string left, string right, string quotient, string remainder)
    {
        Assert.That(PythonInt.FloorDivide(Int(left), Int(right)), Is.EqualTo(Int(quotient)), $"{left} // {right}");
        Assert.That(PythonInt.Mod(Int(left), Int(right)), Is.EqualTo(Int(remainder)), $"{left} % {right}");
    }

    [TestCase("2**64")]
    [TestCase("-(2**64)")]
    [TestCase("0")]
    public void FloorDivideAndMod_ByZero_RaiseZeroDivisionError(string left)
    {
        Assert.Throws<ZeroDivisionException>(() => PythonInt.FloorDivide(Int(left), BigInteger.Zero));
        Assert.Throws<ZeroDivisionException>(() => PythonInt.Mod(Int(left), BigInteger.Zero));
    }

    #endregion

    #region True division  (Python: /)

    // Python: left / right
    [TestCase("10**400", "10**399", 0x4024000000000000UL)] // 10.0
    [TestCase("2**64 + 1", "3", 0x43D5555555555555UL)] // 6.148914691236517e+18
    [TestCase("2**64", "-7", 0xC3C2492492492492UL)] // -2.6352491533870787e+18
    [TestCase("-(2**64)", "-7", 0x43C2492492492492UL)] // 2.6352491533870787e+18
    [TestCase("2**1024", "2", 0x7FE0000000000000UL)] // 8.98846567431158e+307
    [TestCase("9007199254740993", "3", 0x4325555555555556UL)] // 3002399751580331.0
    [TestCase("1", "3", 0x3FD5555555555555UL)] // 0.3333333333333333
    [TestCase("-1", "3", 0xBFD5555555555555UL)] // -0.3333333333333333
    [TestCase("1", "10**400", 0x0000000000000000UL)] // 0.0
    [TestCase("-1", "10**400", 0x8000000000000000UL)] // -0.0
    [TestCase("0", "2**64", 0x0000000000000000UL)] // 0.0
    [TestCase("0", "-(2**64)", 0x8000000000000000UL)] // -0.0
    [TestCase("1", "2**1074", 0x0000000000000001UL)] // 5e-324
    [TestCase("1", "2**1075", 0x0000000000000000UL)] // 0.0
    [TestCase("1", "2**1075 - 1", 0x0000000000000001UL)] // 5e-324
    [TestCase("3", "2**1075", 0x0000000000000002UL)] // 1e-323
    [TestCase("-3", "2**1075", 0x8000000000000002UL)] // -1e-323
    [TestCase("2**53 - 1", "2**1075", 0x0010000000000000UL)] // 2.2250738585072014e-308
    [TestCase("2**53 - 1", "2**1074", 0x001FFFFFFFFFFFFFUL)] // 4.4501477170144023e-308
    [TestCase("2**60 + 1", "2**1134", 0x0000000000000001UL)] // 5e-324
    [TestCase("2**1024 - 2**970 - 1", "1", 0x7FEFFFFFFFFFFFFFUL)] // 1.7976931348623157e+308
    [TestCase("3 * (2**1024 - 2**971)", "3", 0x7FEFFFFFFFFFFFFFUL)] // 1.7976931348623157e+308
    [TestCase("10**400 + 1", "10**92", 0x7FE1CCF385EBC8A0UL)] // 1e+308
    [TestCase("17 * 10**399", "-(10**92) - 1", 0xFFEE42D130773B76UL)] // -1.7e+308
    [TestCase("-10754229399889538", "1703225164522177", 0xC01941935461E241UL)] // -6.3140385803931744
    [TestCase("78589684377404121904082005430816588859634", "105411924217013395341", 0x44443547E162B8D3UL)] // 7.455483329913431e+20
    [TestCase("3077113300906035601553757595688713", "1383634625444847840327672964946465324044342345", 0x3D838FDB2C238387UL)] // 2.2239348772561418e-12
    [TestCase("-119036384315", "-2819728979865753379907871534905426859551", 0x3A0AC1DCF778B68CUL)] // 4.221554098460459e-29
    [TestCase("7542299103949463669108", "-841224470608629837", 0xC0C182EDD12A6B7EUL)] // -8965.857945730673
    [TestCase("-141375679708801100357654102472481504165183986156", "-48180250439732446523507375", 0x4463E23662F970ECUL)] // 2.9343076970022117e+21
    [TestCase("7", "-237170939367074378136915761191", 0xBA02B50392678136UL)] // -2.9514577201914077e-29
    [TestCase("550424226207275", "-127641555915649878561249", 0xBE328562B793C7B6UL)] // -4.3122650946923205e-09
    [TestCase("1139158257384981470608023", "64152777", 0x434F8AEE2508FA30UL)] // 1.77569594124504e+16
    [TestCase("1139158257384981470608024", "64152777", 0x434F8AEE2508FA30UL)] // 1.77569594124504e+16
    [TestCase("1139158257384981470608022", "-64152777", 0xC34F8AEE2508FA2FUL)] // -1.7756959412450398e+16
    [TestCase("1063000683789845497695453", "64152777", 0x434D6F163A59EABAUL)] // 1.6569831167087988e+16
    [TestCase("1063000683789845497695454", "64152777", 0x434D6F163A59EABBUL)] // 1.656983116708799e+16
    [TestCase("1063000683789845497695452", "-64152777", 0xC34D6F163A59EABAUL)] // -1.6569831167087988e+16
    [TestCase("26294471472370371564021229568", "1155321553", 0x43F3BD9C6057D7BAUL)] // 2.2759439918775902e+19
    [TestCase("26294471472370371564021229569", "1155321553", 0x43F3BD9C6057D7BBUL)] // 2.2759439918775906e+19
    [TestCase("26294471472370371564021229567", "-1155321553", 0xC3F3BD9C6057D7BAUL)] // -2.2759439918775902e+19
    [TestCase("26294471472370371562865908015", "1155321553", 0x43F3BD9C6057D7BAUL)] // 2.2759439918775902e+19
    [TestCase("26294471472370371562865908016", "1155321553", 0x43F3BD9C6057D7BAUL)] // 2.2759439918775902e+19
    [TestCase("26294471472370371562865908014", "-1155321553", 0xC3F3BD9C6057D7BAUL)] // -2.2759439918775902e+19
    [TestCase("33648594230320131836758960431", "1155321553", 0x43F943056410ACAFUL)] // 2.9124873627558932e+19
    [TestCase("33648594230320131836758960432", "1155321553", 0x43F943056410ACAFUL)] // 2.9124873627558932e+19
    [TestCase("33648594230320131836758960430", "-1155321553", 0xC3F943056410ACAFUL)] // -2.9124873627558932e+19
    [TestCase("20692369165430472539764195672826936944584818688", "20747597", 0x48077282A9DFE778UL)] // 9.973381093449267e+38
    [TestCase("20692369165430472539764195672826936944584818689", "20747597", 0x48077282A9DFE778UL)] // 9.973381093449267e+38
    [TestCase("20692369165430472539764195672826936944584818687", "-20747597", 0xC8077282A9DFE777UL)] // -9.973381093449266e+38
    [TestCase("18415457531629212638099450332370094802752804173", "20747597", 0x4804DE0432CC1425UL)] // 8.875947191199643e+38
    [TestCase("18415457531629212638099450332370094802752804174", "20747597", 0x4804DE0432CC1425UL)] // 8.875947191199643e+38
    [TestCase("18415457531629212638099450332370094802752804172", "-20747597", 0xC804DE0432CC1425UL)] // -8.875947191199643e+38
    [TestCase("18415457531629212638099450332370094802711308979", "20747597", 0x4804DE0432CC1424UL)] // 8.875947191199642e+38
    [TestCase("18415457531629212638099450332370094802711308980", "20747597", 0x4804DE0432CC1424UL)] // 8.875947191199642e+38
    [TestCase("18415457531629212638099450332370094802711308978", "-20747597", 0xC804DE0432CC1424UL)] // -8.875947191199642e+38
    public void TrueDivide_Ints_ReturnsTheNearestFloat(string left, string right, ulong expectedBits)
    {
        var result = PythonInt.TrueDivide(Int(left), Int(right));

        Assert.That(Bits(result), Is.EqualTo(expectedBits), $"{left} / {right} gave {result:R}");
    }

    // Python: left / right -> OverflowError: integer division result too large for a float
    [TestCase("10**400", "3")]
    [TestCase("2**1024", "1")]
    [TestCase("2**1024 - 2**970", "1")]
    [TestCase("-(2**1024)", "1")]
    [TestCase("10**400", "-1")]
    [TestCase("2**2000", "2**900")]
    public void TrueDivide_QuotientPastTheFloatRange_RaisesOverflowError(string left, string right)
    {
        var exception = Assert.Throws<OverflowErrorException>(() => PythonInt.TrueDivide(Int(left), Int(right)));

        Assert.That(exception!.Message, Is.EqualTo("OverflowError: integer division result too large for a float"));
    }

    [TestCase("2**64")]
    [TestCase("-(2**64)")]
    [TestCase("0")]
    public void TrueDivide_ByZero_RaisesZeroDivisionError(string left)
    {
        Assert.Throws<ZeroDivisionException>(() => PythonInt.TrueDivide(Int(left), BigInteger.Zero));
    }

    #endregion

    #region Conversion to a float  (Python: float(int))

    // Python: float(value)
    [TestCase("0", 0x0000000000000000UL)] // 0.0
    [TestCase("1", 0x3FF0000000000000UL)] // 1.0
    [TestCase("-1", 0xBFF0000000000000UL)] // -1.0
    [TestCase("2**53 + 1", 0x4340000000000000UL)] // 9007199254740992.0
    [TestCase("2**53 + 3", 0x4340000000000002UL)] // 9007199254740996.0
    [TestCase("9223372036854775807", 0x43E0000000000000UL)] // 9.223372036854776e+18
    [TestCase("-9223372036854775808", 0xC3E0000000000000UL)] // -9.223372036854776e+18
    [TestCase("2**64", 0x43F0000000000000UL)] // 1.8446744073709552e+19
    [TestCase("2**64 + 2**11", 0x43F0000000000000UL)] // 1.8446744073709552e+19
    [TestCase("2**64 + 2**11 + 1", 0x43F0000000000001UL)] // 1.8446744073709556e+19
    [TestCase("2**64 + 3 * 2**11", 0x43F0000000000002UL)] // 1.844674407370956e+19
    [TestCase("-(2**64) - 3 * 2**11", 0xC3F0000000000002UL)] // -1.844674407370956e+19
    [TestCase("10**30", 0x46293E5939A08CEAUL)] // 1e+30
    [TestCase("-(10**30)", 0xC6293E5939A08CEAUL)] // -1e+30
    [TestCase("10**308", 0x7FE1CCF385EBC8A0UL)] // 1e+308
    [TestCase("2**1023", 0x7FE0000000000000UL)] // 8.98846567431158e+307
    [TestCase("2**1024 - 2**971", 0x7FEFFFFFFFFFFFFFUL)] // 1.7976931348623157e+308
    [TestCase("2**1024 - 2**970 - 1", 0x7FEFFFFFFFFFFFFFUL)] // 1.7976931348623157e+308
    [TestCase("-(2**1024 - 2**970 - 1)", 0xFFEFFFFFFFFFFFFFUL)] // -1.7976931348623157e+308
    [TestCase("-15361339667926863", 0xC34B49874D1727A8UL)] // -1.5361339667926864e+16
    [TestCase("-10449036549654385", 0xC3428FABF3E4C3B8UL)] // -1.0449036549654384e+16
    [TestCase("28054287243430184959", 0x43F8554D99C236DCUL)] // 2.8054287243430183e+19
    [TestCase("-30388917105237399551", 0xC3FA5BB1F198E779UL)] // -3.0388917105237398e+19
    [TestCase("-30388917105237399553", 0xC3FA5BB1F198E77AUL)] // -3.03889171052374e+19
    [TestCase("-28054287243430184961", 0xC3F8554D99C236DDUL)] // -2.8054287243430187e+19
    [TestCase("28054287243430184960", 0x43F8554D99C236DCUL)] // 2.8054287243430183e+19
    [TestCase("482898453149863838328854495214341980161", 0x47F6B4ADBEE1B25FUL)] // 4.828984531498639e+38
    [TestCase("-558016096935504273063087057299532939264", 0xC7FA3CDFDB5B3F82UL)] // -5.580160969355043e+38
    [TestCase("482898453149863838328854495214341980159", 0x47F6B4ADBEE1B25EUL)] // 4.828984531498638e+38
    [TestCase("558016096935504273063087057299532939263", 0x47FA3CDFDB5B3F81UL)] // 5.580160969355042e+38
    [TestCase("482898453149863838328854495214341980160", 0x47F6B4ADBEE1B25EUL)] // 4.828984531498638e+38
    public void ToDouble_Int_ReturnsTheNearestFloat(string value, ulong expectedBits)
    {
        var result = PythonInt.ToDouble(Int(value));

        Assert.That(Bits(result), Is.EqualTo(expectedBits), $"float({value}) gave {result:R}");
    }

    // Python: float(value) -> OverflowError: int too large to convert to float
    [TestCase("2**1024")]
    [TestCase("2**1024 - 2**970")]
    [TestCase("-(2**1024)")]
    [TestCase("-(2**1024 - 2**970)")]
    [TestCase("10**400")]
    [TestCase("-(10**400)")]
    [TestCase("2**2000")]
    public void ToDouble_IntPastTheFloatRange_RaisesOverflowError(string value)
    {
        var exception = Assert.Throws<OverflowErrorException>(() => PythonInt.ToDouble(Int(value)));

        Assert.That(exception!.Message, Is.EqualTo("OverflowError: int too large to convert to float"));
    }

    #endregion

    #region Conversion from a float  (Python: int(float))

    // Python: int(value), the float given as its bits
    [TestCase(0x46293E5939A08CEAUL, "1000000000000000019884624838656")] // int(1e+30)
    [TestCase(0xC6293E5939A08CEAUL, "-1000000000000000019884624838656")] // int(-1e+30)
    [TestCase(0x4023CCCCCCCCCCCDUL, "9")] // int(9.9)
    [TestCase(0xC023CCCCCCCCCCCDUL, "-9")] // int(-9.9)
    [TestCase(0x3FE0000000000000UL, "0")] // int(0.5)
    [TestCase(0xBFE0000000000000UL, "0")] // int(-0.5)
    [TestCase(0x0000000000000000UL, "0")] // int(0.0)
    [TestCase(0x8000000000000000UL, "0")] // int(-0.0)
    [TestCase(0x43E0000000000000UL, "9223372036854775808")] // int(9.223372036854776e+18)
    [TestCase(0xC3E0000000000000UL, "-9223372036854775808")] // int(-9.223372036854776e+18)
    [TestCase(0x43DFFFFFFFFFFFFFUL, "9223372036854774784")] // int(9.223372036854775e+18)
    [TestCase(0xC3E0000000000001UL, "-9223372036854777856")] // int(-9.223372036854778e+18)
    [TestCase(0x43F0000000000000UL, "18446744073709551616")] // int(1.8446744073709552e+19)
    [TestCase(0x4630000000000000UL, "1267650600228229401496703205376")] // int(1.2676506002282294e+30)
    [TestCase(0x7FEFFFFFFFFFFFFFUL, "179769313486231570814527423731704356798070567525844996598917476803157260780028538760589558632766878171540458953514382464234321326889464182768467546703537516986049910576551282076245490090389328944075868508455133942304583236903222948165808559332123348274797826204144723168738177180919299881250404026184124858368")] // int(1.7976931348623157e+308)
    [TestCase(0x0000000000000001UL, "0")] // int(5e-324)
    public void FromDouble_Float_DropsTheFractionExactly(ulong bits, string expected)
    {
        AssertInt(PythonInt.FromDouble(Double(bits)), Int(expected), $"int({Double(bits):R})");
    }

    // Python: int(float('inf')) -> OverflowError: cannot convert float infinity to integer
    [TestCase(double.PositiveInfinity)]
    [TestCase(double.NegativeInfinity)]
    public void FromDouble_Infinity_RaisesOverflowError(double value)
    {
        var exception = Assert.Throws<OverflowErrorException>(() => PythonInt.FromDouble(value));

        Assert.That(exception!.Message, Is.EqualTo("OverflowError: cannot convert float infinity to integer"));
    }

    // Python: int(float('nan')) -> ValueError: cannot convert float NaN to integer
    [Test]
    public void FromDouble_NaN_RaisesValueError()
    {
        var exception = Assert.Throws<ValueException>(() => PythonInt.FromDouble(double.NaN));

        Assert.That(exception!.Message, Is.EqualTo("ValueError: cannot convert float NaN to integer"));
    }

    #endregion

    #region Comparison with a float  (Python: <, ==, >)

    // Python: (value > other) - (value < other), the float given as its bits
    [TestCase("2**64", 0x43F0000000000000UL, 0)] // 2**64 against 1.8446744073709552e+19
    [TestCase("2**64 + 1", 0x43F0000000000000UL, 1)] // 2**64 + 1 against 1.8446744073709552e+19
    [TestCase("2**64 - 1", 0x43F0000000000000UL, -1)] // 2**64 - 1 against 1.8446744073709552e+19
    [TestCase("-(2**64)", 0xC3F0000000000000UL, 0)] // -(2**64) against -1.8446744073709552e+19
    [TestCase("-(2**64) - 1", 0xC3F0000000000000UL, -1)] // -(2**64) - 1 against -1.8446744073709552e+19
    [TestCase("-(2**64) + 1", 0xC3F0000000000000UL, 1)] // -(2**64) + 1 against -1.8446744073709552e+19
    [TestCase("10**400", 0x7FE1CCF385EBC8A0UL, 1)] // 10**400 against 1e+308
    [TestCase("-(10**400)", 0xFFE1CCF385EBC8A0UL, -1)] // -(10**400) against -1e+308
    [TestCase("10**400", 0x7FF0000000000000UL, -1)] // 10**400 against inf
    [TestCase("10**400", 0xFFF0000000000000UL, 1)] // 10**400 against -inf
    [TestCase("-(10**400)", 0xFFF0000000000000UL, 1)] // -(10**400) against -inf
    [TestCase("-(10**400)", 0x7FF0000000000000UL, -1)] // -(10**400) against inf
    [TestCase("2**64", 0x3FE0000000000000UL, 1)] // 2**64 against 0.5
    [TestCase("-(2**64)", 0xBFE0000000000000UL, -1)] // -(2**64) against -0.5
    [TestCase("5", 0x4016000000000000UL, -1)] // 5 against 5.5
    [TestCase("6", 0x4016000000000000UL, 1)] // 6 against 5.5
    [TestCase("-5", 0xC016000000000000UL, 1)] // -5 against -5.5
    [TestCase("-6", 0xC016000000000000UL, -1)] // -6 against -5.5
    [TestCase("5", 0x4014000000000000UL, 0)] // 5 against 5.0
    [TestCase("0", 0x8000000000000000UL, 0)] // 0 against -0.0
    [TestCase("10**30", 0x46293E5939A08CEAUL, -1)] // 10**30 against 1e+30
    [TestCase("1000000000000000019884624838656", 0x46293E5939A08CEAUL, 0)] // 1000000000000000019884624838656 against 1e+30
    [TestCase("2**1024", 0x7FEFFFFFFFFFFFFFUL, 1)] // 2**1024 against 1.7976931348623157e+308
    [TestCase("2**1023", 0x7FE0000000000000UL, 0)] // 2**1023 against 8.98846567431158e+307
    [TestCase("2**1024 - 2**971", 0x7FEFFFFFFFFFFFFFUL, 0)] // 2**1024 - 2**971 against 1.7976931348623157e+308
    public void Compare_IntWithFloat_IsExact(string value, ulong bits, int expected)
    {
        Assert.That(Math.Sign(PythonInt.Compare(Int(value), Double(bits))), Is.EqualTo(expected));
    }

    #endregion

    #region Text  (Python: int(str), str(int))

    // Python: int(text)
    [TestCase("0", "0")]
    [TestCase("-0", "0")]
    [TestCase("7", "7")]
    [TestCase("007", "7")]
    [TestCase("-12", "-12")]
    [TestCase("+12", "12")]
    [TestCase(" 12 ", "12")]
    [TestCase("\t12\n", "12")]
    [TestCase("9223372036854775807", "9223372036854775807")]
    [TestCase("9223372036854775808", "9223372036854775808")]
    [TestCase("-9223372036854775808", "-9223372036854775808")]
    [TestCase("-9223372036854775809", "-9223372036854775809")]
    [TestCase("18446744073709551616", "18446744073709551616")]
    [TestCase(" -18446744073709551616 ", "-18446744073709551616")]
    [TestCase("+18446744073709551616", "18446744073709551616")]
    [TestCase("000000000000000000000000000012", "12")]
    [TestCase("340282366920938463463374607431768211456", "340282366920938463463374607431768211456")]
    public void Parse_Digits_ReturnsTheInt(string text, string expected)
    {
        AssertInt(PythonInt.Parse(text), Int(expected), $"int('{text}')");
    }

    // Python: int(text) -> ValueError: invalid literal for int() with base 10: 'text'
    [TestCase("")]
    [TestCase(" ")]
    [TestCase("12a")]
    [TestCase("1 2")]
    [TestCase("--5")]
    [TestCase("+")]
    [TestCase("-")]
    [TestCase("1.5")]
    [TestCase("0x10")]
    [TestCase("99999999999999999999x")]
    [TestCase("- 5")]
    [TestCase("five")]
    public void Parse_NotAnInt_RaisesValueError(string text)
    {
        var exception = Assert.Throws<ValueException>(() => PythonInt.Parse(text));

        Assert.That(
            exception!.Message,
            Is.EqualTo($"ValueError: invalid literal for int() with base 10: '{text}'"));
    }

    // Python: int('1' * 4300) and int('-' + '9' * 4300) are read.
    [Test]
    public void Parse_AtTheDigitLimit_ReturnsTheInt()
    {
        var ones = new string('1', PythonInt.MaxTextDigits);
        var nines = "-" + new string('9', PythonInt.MaxTextDigits);

        Assert.That(PythonInt.Parse(ones).ToBigInteger(), Is.EqualTo(BigInteger.Parse(ones)));
        Assert.That(PythonInt.Parse(nines).ToBigInteger(), Is.EqualTo(BigInteger.Parse(nines)));
    }

    // Python: int('1' * 4301), int('0' * 5000), int('-' + '1' * 4301), int(' ' + '9' * 4400 + ' ')
    [TestCase("", '1', 4301, "")]
    [TestCase("", '0', 5000, "")]
    [TestCase("-", '1', 4301, "")]
    [TestCase(" ", '9', 4400, " ")]
    public void Parse_PastTheDigitLimit_RaisesValueError(string prefix, char digit, int digitCount, string suffix)
    {
        var text = prefix + new string(digit, digitCount) + suffix;

        var exception = Assert.Throws<ValueException>(() => PythonInt.Parse(text));

        Assert.That(
            exception!.Message,
            Is.EqualTo(
                $"ValueError: Exceeds the limit (4300) for integer string conversion: value has {digitCount} digits; "
                + "use sys.set_int_max_str_digits() to increase the limit"));
    }

    // Python: len(str(10**4299)) -> 4300, len(str(-(10**4299))) -> 4301
    [Test]
    public void Format_AtTheDigitLimit_ReturnsTheDigits()
    {
        Assert.That(PythonInt.Format(Int("10**4299")).Length, Is.EqualTo(4300));
        Assert.That(PythonInt.Format(Int("-(10**4299)")).Length, Is.EqualTo(4301));
    }

    // Python: str(10**4300), str(-(10**4300))
    [TestCase("10**4300")]
    [TestCase("-(10**4300)")]
    public void Format_PastTheDigitLimit_RaisesValueError(string value)
    {
        var exception = Assert.Throws<ValueException>(() => PythonInt.Format(Int(value)));

        Assert.That(
            exception!.Message,
            Is.EqualTo(
                "ValueError: Exceeds the limit (4300) for integer string conversion; "
                + "use sys.set_int_max_str_digits() to increase the limit"));
    }

    [Test]
    public void FormatAndParse_UnderAHostCultureWithItsOwnMinusSign_UsePythonsNotation()
    {
        // BigInteger formats and parses with the current culture unless told otherwise, and some
        // cultures write a negative number with a sign other than '-'.
        var previous = CultureInfo.CurrentCulture;
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NegativeSign = "~";
        CultureInfo.CurrentCulture = culture;

        try
        {
            var value = Int("-(2**64)");

            Assert.That(PythonInt.Format(value), Is.EqualTo("-18446744073709551616"));
            Assert.That(new SourceValue(value).ToString(), Is.EqualTo("-18446744073709551616"));
            Assert.That(PythonInt.Parse("-18446744073709551616").ToBigInteger(), Is.EqualTo(value));
            Assert.Throws<ValueException>(() => PythonInt.Parse("~18446744073709551616"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    #endregion

    #region Rounding and bit length  (Python: round(int, -n), int.bit_length())

    // Python: round(value, -places)
    [TestCase("15", 1, "20")]
    [TestCase("25", 1, "20")]
    [TestCase("-15", 1, "-20")]
    [TestCase("-25", 1, "-20")]
    [TestCase("35", 1, "40")]
    [TestCase("5", 1, "0")]
    [TestCase("-5", 1, "0")]
    [TestCase("6", 1, "10")]
    [TestCase("-6", 1, "-10")]
    [TestCase("4", 1, "0")]
    [TestCase("50", 2, "0")]
    [TestCase("150", 2, "200")]
    [TestCase("250", 2, "200")]
    [TestCase("-250", 2, "-200")]
    [TestCase("251", 2, "300")]
    [TestCase("249", 2, "200")]
    [TestCase("1234", 2, "1200")]
    [TestCase("1250", 2, "1200")]
    [TestCase("1350", 2, "1400")]
    [TestCase("1234", 30, "0")]
    [TestCase("0", 3, "0")]
    [TestCase("2**70", 3, "1180591620717411303000")]
    [TestCase("2**70", 21, "1000000000000000000000")]
    [TestCase("2**70", 22, "0")]
    [TestCase("10**30 + 5 * 10**9", 10, "1000000000000000000000000000000")]
    [TestCase("10**30 + 15 * 10**9", 10, "1000000000000000000020000000000")]
    [TestCase("-(10**30) - 5 * 10**9", 10, "-1000000000000000000000000000000")]
    [TestCase("9223372036854775807", 1, "9223372036854775810")]
    [TestCase("9223372036854775807", 19, "10000000000000000000")]
    [TestCase("-9223372036854775808", 19, "-10000000000000000000")]
    [TestCase("5 * 10**18", 19, "0")]
    [TestCase("15 * 10**18", 19, "20000000000000000000")]
    [TestCase("5 * 10**18 + 1", 19, "10000000000000000000")]
    [TestCase("10**400 + 5 * 10**199", 200, "10000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000")]
    [TestCase("10**400 + 15 * 10**199", 200, "10000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000200000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000")]
    public void RoundToPowerOfTen_Int_RoundsHalfToEven(string value, int places, string expected)
    {
        Assert.That(PythonInt.RoundToPowerOfTen(Int(value), places), Is.EqualTo(Int(expected)));
    }

    // CPython builds 10 ** places before it rounds, so round(1234, -(2**64)) never returns there
    // and was not run. No int is large enough for the answer to be anything but zero.
    [TestCase("1234")]
    [TestCase("2**70")]
    [TestCase("-(2**70)")]
    [TestCase("0")]
    public void RoundToPowerOfTen_MorePlacesThanTheIntHas_ReturnsZeroWithoutBuildingThePower(string value)
    {
        Assert.That(PythonInt.RoundToPowerOfTen(Int(value), Int("2**64")), Is.EqualTo(BigInteger.Zero));
    }

    // Python: value.bit_length()
    [TestCase("0", 0)]
    [TestCase("1", 1)]
    [TestCase("-1", 1)]
    [TestCase("2", 2)]
    [TestCase("255", 8)]
    [TestCase("256", 9)]
    [TestCase("-256", 9)]
    [TestCase("2**63 - 1", 63)]
    [TestCase("2**63", 64)]
    [TestCase("-(2**63)", 64)]
    [TestCase("2**64 - 1", 64)]
    [TestCase("2**64", 65)]
    [TestCase("-(2**64)", 65)]
    [TestCase("2**64 + 1", 65)]
    [TestCase("2**71 - 1", 71)]
    [TestCase("2**72", 73)]
    [TestCase("2**1000", 1001)]
    [TestCase("10**30", 100)]
    public void BitLength_Int_CountsTheBitsOfItsSize(string value, long expected)
    {
        Assert.That(PythonInt.BitLength(Int(value)), Is.EqualTo(expected));
    }

    #endregion

    #region Powers  (Python: **)

    // Python: value ** exponent
    [TestCase("2**64", "3", "6277101735386680763835789423207666416102355444464034512896")]
    [TestCase("-(2**64)", "3", "-6277101735386680763835789423207666416102355444464034512896")]
    [TestCase("-(2**64)", "2", "340282366920938463463374607431768211456")]
    [TestCase("10", "30", "1000000000000000000000000000000")]
    [TestCase("-3", "41", "-36472996377170786403")]
    [TestCase("2", "200", "1606938044258990275541962092341162602522202993782792835301376")]
    [TestCase("2**64", "0", "1")]
    [TestCase("0", "0", "1")]
    [TestCase("0", "2**64", "0")]
    [TestCase("1", "2**64", "1")]
    [TestCase("-1", "2**64", "1")]
    [TestCase("-1", "2**64 + 1", "-1")]
    [TestCase("2**64 + 1", "1", "18446744073709551617")]
    public void Pow_Ints_ReturnsTheExactInt(string value, string exponent, string expected)
    {
        Assert.That(PythonInt.Pow(Int(value), Int(exponent)), Is.EqualTo(Int(expected)));
    }

    // Chow's own limit: a power that could need more than 2**31 - 1 bits is refused before it is
    // built. CPython has no limit and works on one until memory runs out, so these were not run.
    [TestCase("2", "2**31")]
    [TestCase("2", "2**64")]
    [TestCase("3", "2**31 - 1")]
    [TestCase("-2", "2**62")]
    [TestCase("2**64", "2**40")]
    public void Pow_ResultPastTheSizeLimit_RaisesMemoryError(string value, string exponent)
    {
        Assert.Throws<MemoryException>(() => PythonInt.Pow(Int(value), Int(exponent)));
    }

    // The limit is on what a power could need, the base's bit length times the exponent, so that
    // it is known before anything is built. Each pair of rows is the last exponent a base is
    // allowed and the first it is refused: 2 bits * (2**30 - 1) is 2**31 - 2.
    [TestCase("2", "2**30 - 1", false)]
    [TestCase("2", "2**30", true)]
    [TestCase("4", "715827882", false)]
    [TestCase("4", "715827883", true)]
    [TestCase("-4", "715827882", false)]
    [TestCase("-4", "715827883", true)]
    [TestCase("2**62", "34087042", false)]
    [TestCase("2**62", "34087043", true)]
    [TestCase("2", "2**31 - 1", true)]
    [TestCase("2", "2**64", true)]
    public void IsPowTooLarge_EitherSideOfTheSizeLimit_ComparesBitLengthTimesExponent(
        string value, string exponent, bool expected)
    {
        Assert.That(PythonInt.IsPowTooLarge(Int(value), Int(exponent)), Is.EqualTo(expected));
    }

    #endregion

    #region Helpers

    static void AssertArithmetic(long left, long right)
    {
        AssertInt(PythonInt.Add(left, right), (BigInteger)left + right, $"{left} + {right}");
        AssertInt(PythonInt.Subtract(left, right), (BigInteger)left - right, $"{left} - {right}");
        AssertInt(PythonInt.Multiply(left, right), (BigInteger)left * right, $"{left} * {right}");
        AssertInt(PythonInt.Negate(left), -(BigInteger)left, $"-({left})");
    }

    // An int result has the right value and the right size: a Long whenever it fits in one.
    static void AssertInt(SourceValue actual, BigInteger expected, string what)
    {
        var fitsIn64Bits = expected >= long.MinValue && expected <= long.MaxValue;

        Assert.That(actual.DataType, Is.EqualTo(fitsIn64Bits ? DataType.Long : DataType.BigInt), what);
        Assert.That(actual.ToBigInteger(), Is.EqualTo(expected), what);
    }

    // An edge value, a value just beside one, any 64-bit value, or any 32-bit value.
    static long NextLong(Random random)
    {
        switch (random.Next(4))
        {
            case 0:
                return EdgeLongs[random.Next(EdgeLongs.Length)];
            case 1:
                return unchecked(EdgeLongs[random.Next(EdgeLongs.Length)] + random.Next(-3, 4));
            case 2:
                return random.NextInt64(long.MinValue, long.MaxValue);
            default:
                return random.Next(int.MinValue, int.MaxValue);
        }
    }

    static ulong Bits(double value) => BitConverter.DoubleToUInt64Bits(value);

    static double Double(ulong bits) => BitConverter.UInt64BitsToDouble(bits);

    static BigInteger Int(string expression) => PythonNotation.Int(expression);

    #endregion
}
