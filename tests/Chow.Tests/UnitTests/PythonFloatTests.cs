using System.Globalization;
using System.Numerics;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Tests of <see cref="PythonFloat"/>: the text of a float, reading a float from text, and
/// <c>round()</c> to a number of digits.
/// <para>
/// Every table row was produced by CPython 3.11.0 on 2026-12-26, from the Python expression named
/// above its table. Floats are written as the 64 bits of the double, so a result one unit off in
/// the last place fails.
/// </para>
/// <para>
/// The random tests check what can be worked out without CPython, over seeded random doubles: that
/// a float's text reads back as the same float, that no shorter text does and that none of its
/// length is nearer, that a number exactly halfway between two doubles goes to the even one, and
/// that reading and rounding agree
/// with the runtime. They lean on this project running on .NET 10, where <c>double.Parse</c> and
/// the <c>F</c> and <c>E</c> formats work from the exact value. That is not so on .NET Framework or
/// Mono, which is why <see cref="PythonFloat"/> exists.
/// </para>
/// </summary>
public class PythonFloatTests
{
    const int DoublesPerSeed = 20000;
    const int TextsPerSeed = 20000;
    const int HalfwayPointsPerSeed = 2000;

    const int FormatsAcrossThreads = 200000;

    // Every digit of a double's exact value: the longest has 767.
    const string ExactDigitsFormat = "E770";

    #region Text

    // Python: repr(x), which is also str(x)
    static readonly object[][] ReprCases =
    [
        // Two texts of 16 or 17 digits read back, and the value is past halfway between them only
        // by what lies beyond the 17th or 18th digit
        [0x3D950072D3D87CFEUL, "4.7752455723044185e-12"],
        [0x3E2CEA8796975E0EUL, "3.3662807443718337e-09"],
        [0x3D798F3D5A478E30UL, "1.4528910649693863e-12"],
        [0x3FEE69B44F8F1745UL, "0.9504033616910667"],

        [0x0000000000000000UL, "0.0"], // 0.0
        [0x8000000000000000UL, "-0.0"], // -0.0
        [0x3FF0000000000000UL, "1.0"], // 1.0
        [0xBFF0000000000000UL, "-1.0"], // -1.0
        [0x3FB999999999999AUL, "0.1"], // 0.1
        [0x3FE0000000000000UL, "0.5"], // 0.5
        [0x3FF8000000000000UL, "1.5"], // 1.5
        [0xC004000000000000UL, "-2.5"], // -2.5
        [0x4059000000000000UL, "100.0"], // 100.0
        [0x40FE240C9FBE76C9UL, "123456.789"], // 123456.789
        [0x3FD3333333333334UL, "0.30000000000000004"], // 0.1 + 0.2
        [0x3FD5555555555555UL, "0.3333333333333333"], // 1 / 3
        [0x3FE5555555555555UL, "0.6666666666666666"], // 2 / 3
        [0xBFD5555555555555UL, "-0.3333333333333333"], // -1 / 3
        [0x4040AAAAAAAAAAABUL, "33.333333333333336"], // 100 / 3
        [0x3FF6A09E667F3BCDUL, "1.4142135623730951"], // 2.0 ** 0.5
        [0x430C6BF526340000UL, "1000000000000000.0"], // 1e15
        [0x4341C37937E08000UL, "1e+16"], // 1e16
        [0x4376345785D8A000UL, "1e+17"], // 1e17
        [0x4480F0CF064DD592UL, "1e+22"], // 1e22
        [0x44B52D02C7E14AF6UL, "1e+23"], // 1e23
        [0x44B52D02C7E14AF6UL, "1e+23"], // 9.999999999999999e22
        [0x54B249AD2594C37DUL, "1e+100"], // 1e100
        [0x4341C37937E07FFFUL, "9999999999999998.0"], // 9999999999999998.0
        [0x4340000000000000UL, "9007199254740992.0"], // 9007199254740992.0
        [0x4340000000000001UL, "9007199254740994.0"], // 9007199254740994.0
        [0x437B69B4BA630F35UL, "1.2345678901234568e+17"], // 123456789012345678.0
        [0x430C6BF52633FFFFUL, "999999999999999.9"], // 999999999999999.9
        [0x43118B54F22AEB03UL, "1234567890123456.8"], // 1234567890123456.8
        [0x3F50624DD2F1A9FCUL, "0.001"], // 0.001
        [0x3F1A36E2EB1C432DUL, "0.0001"], // 0.0001
        [0x3EE4F8B588E368F1UL, "1e-05"], // 0.00001
        [0x3F201F31F46ED246UL, "0.000123"], // 0.000123
        [0x3EE9CB8320B15070UL, "1.23e-05"], // 0.0000123
        [0x3E8421F5F40D8376UL, "1.5e-07"], // 1.5e-7
        [0x3E7AD7F29ABCAF48UL, "1e-07"], // 1e-7
        [0x3E60000000000000UL, "2.9802322387695312e-08"], // 2.0 ** -25
        [0x3E70000000000000UL, "5.960464477539063e-08"], // 2.0 ** -24
        [0x4450000000000000UL, "1.1805916207174113e+21"], // 2.0 ** 70
        [0x0010000000000000UL, "2.2250738585072014e-308"], // 2.0 ** -1022
        [0x7FE0000000000000UL, "8.98846567431158e+307"], // 2.0 ** 1023
        [0x0000000000000001UL, "5e-324"], // 5e-324
        [0x0000000000000002UL, "1e-323"], // 1e-323
        [0x0010000000000000UL, "2.2250738585072014e-308"], // 2.2250738585072014e-308
        [0x000FFFFFFFFFFFFFUL, "2.225073858507201e-308"], // 2.225073858507201e-308
        [0x7FEFFFFFFFFFFFFFUL, "1.7976931348623157e+308"], // 1.7976931348623157e308
        [0x0410000000000000UL, "4.1045368012983762e-289"], // 4.1045368012983762e-289
        [0x00000000000000C0UL, "9.5e-322"], // 9.5e-322
        [0x7FF0000000000000UL, "inf"], // float('inf')
        [0xFFF0000000000000UL, "-inf"], // float('-inf')
        [0x7FF8000000000000UL, "nan"], // float('nan')
        [0x40091EB851EB851FUL, "3.14"], // 3.14
        [0x4005BF0A8B145769UL, "2.718281828459045"], // 2.718281828459045
        [0x444B1AE4D6E2EF51UL, "1.0000000000000001e+21"], // 1e21 + 1e5
        [0x3F0A36E2EB1C432DUL, "5e-05"], // 5e-5
        [0x41678C29DCCCCCCDUL, "12345678.9"], // 12345678.9
        [0x4011666666666666UL, "4.35"], // 4.35
        [0x3FD3333333333333UL, "0.3"], // 0.3
        [0x4005666666666666UL, "2.675"], // 2.675
        [0x3FF0147AE147AE14UL, "1.005"], // 1.005
        [0x400A666666666667UL, "3.3000000000000003"], // 1.1 * 3
        [0x0000000000000001UL, "5e-324"], // 4.9406564584124654e-324
        [0x447C7E83209E90B2UL, "8.41e+21"], // 8.41e21
        [0x44A52D02C7E14AF6UL, "5e+22"], // 5e22
    ];

    [TestCaseSource(nameof(ReprCases))]
    public void Format_Double_MatchesCPythonRepr(ulong bits, string expected)
    {
        Assert.That(PythonFloat.Format(Double(bits)), Is.EqualTo(expected));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Format_RandomDoubles_IsTheShortestTextThatReadsBack(int seed)
    {
        var random = new Random(seed);

        for (var i = 0; i < DoublesPerSeed; i++)
        {
            var value = NextFiniteDouble(random);
            var text = PythonFloat.Format(value);

            Assert.That(Bits(PythonFloat.Parse(text)), Is.EqualTo(Bits(value)), $"{text} read by PythonFloat");
            Assert.That(Bits(RuntimeParse(text)), Is.EqualTo(Bits(value)), $"{text} read by the runtime");

            var digits = SignificantDigits(text);

            // The two numbers with as many digits as the text that the value lies between. The
            // text is the nearer one, or the even one when the value is halfway, unless only the
            // other reads back.
            var (below, exponent, side) = CutToDigits(value, digits.Length);
            var isAboveNearer = side > 0 || side == 0 && !below.IsEven;
            var nearer = isAboveNearer ? below + 1 : below;
            var farther = isAboveNearer ? below : below + 1;
            var expected = ReadsBackAs(value, nearer, exponent) ? nearer : farther;

            Assert.That(digits, Is.EqualTo(expected.ToString().TrimEnd('0')), $"{text} is not the nearest");

            if (digits.Length == 1)
            {
                continue;
            }

            // The same two with one digit fewer. If neither reads back as the value, nothing that
            // short does.
            (below, exponent, _) = CutToDigits(value, digits.Length - 1);

            Assert.That(ReadsBackAs(value, below, exponent), Is.False, $"{text} could have been {below}e{exponent}");
            Assert.That(ReadsBackAs(value, below + 1, exponent), Is.False, $"{text} could have been {below + 1}e{exponent}");
        }
    }

    [Test]
    public void Format_FromSeveralThreadsAtOnce_MixesNoText()
    {
        // Each thread lays its text out in a buffer it keeps, which must be its own.
        var expected = new string[FormatsAcrossThreads];

        for (var i = 0; i < expected.Length; i++)
        {
            expected[i] = PythonFloat.Format(i / 7.0);
        }

        var mismatches = 0;

        Parallel.For(0, expected.Length, i =>
        {
            if (PythonFloat.Format(i / 7.0) != expected[i])
            {
                Interlocked.Increment(ref mismatches);
            }
        });

        Assert.That(mismatches, Is.Zero);
    }

    #endregion

    #region Reading text

    // Python: float(text)
    static readonly object[][] ParseCases =
    [
        ["0", 0x0000000000000000UL],
        ["-0", 0x8000000000000000UL],
        ["1", 0x3FF0000000000000UL],
        ["+1", 0x3FF0000000000000UL],
        ["-1", 0xBFF0000000000000UL],
        ["1.5", 0x3FF8000000000000UL],
        ["  2.5  ", 0x4004000000000000UL],
        ["\t3.25\n", 0x400A000000000000UL],
        [".5", 0x3FE0000000000000UL],
        ["5.", 0x4014000000000000UL],
        ["-.5", 0xBFE0000000000000UL],
        ["+5.", 0x4014000000000000UL],
        ["00012.50", 0x4029000000000000UL],
        ["1e5", 0x40F86A0000000000UL],
        ["1E5", 0x40F86A0000000000UL],
        ["1e+5", 0x40F86A0000000000UL],
        ["1e-5", 0x3EE4F8B588E368F1UL],
        ["1.5e3", 0x4097700000000000UL],
        ["15e-1", 0x3FF8000000000000UL],
        ["0e0", 0x0000000000000000UL],
        ["0.0e999999999", 0x0000000000000000UL],
        ["1e-999999999", 0x0000000000000000UL],
        ["1e999999999", 0x7FF0000000000000UL],
        ["inf", 0x7FF0000000000000UL],
        ["-inf", 0xFFF0000000000000UL],
        ["+inf", 0x7FF0000000000000UL],
        ["Infinity", 0x7FF0000000000000UL],
        ["-INFINITY", 0xFFF0000000000000UL],
        ["iNf", 0x7FF0000000000000UL],
        ["0.1", 0x3FB999999999999AUL],
        ["0.2", 0x3FC999999999999AUL],
        ["0.3", 0x3FD3333333333333UL],
        ["0.30000000000000004", 0x3FD3333333333334UL],
        ["3.14159", 0x400921F9F01B866EUL],
        ["42", 0x4045000000000000UL],
        ["123456789012345", 0x42DC12218377DE40UL],
        ["1234567890123456", 0x43118B54F22AEB00UL],
        ["12345678901234567", 0x4345EE2A2EB5A5C4UL],
        ["123456789012345678", 0x437B69B4BA630F35UL],
        ["1234567890123456789", 0x43B12210F47DE981UL],
        ["12345678901234567890", 0x43E56A95319D63E1UL],
        ["9007199254740993", 0x4340000000000000UL],
        ["9007199254740993.0000000000000000001", 0x4340000000000001UL],
        ["9007199254740992.9999999999999999999", 0x4340000000000000UL],
        ["9007199254740995", 0x4340000000000002UL],
        ["9223372036854775808", 0x43E0000000000000UL],
        ["1e22", 0x4480F0CF064DD592UL],
        ["1e23", 0x44B52D02C7E14AF6UL],
        ["9e22", 0x44B30EE8E7179044UL],
        ["1.2345678901234567e22", 0x4484EA15B273B38AUL],
        ["1.2345678901234567e-5", 0x3EE9E409302678BAUL],
        ["1.2345678901234567e-25", 0x3AC31AA094E075F2UL],
        ["1.7976931348623157e308", 0x7FEFFFFFFFFFFFFFUL],
        ["1.7976931348623158e308", 0x7FEFFFFFFFFFFFFFUL],
        ["1.7976931348623159e308", 0x7FF0000000000000UL],
        ["1.8e308", 0x7FF0000000000000UL],
        ["1e308", 0x7FE1CCF385EBC8A0UL],
        ["1e309", 0x7FF0000000000000UL],
        ["-1e309", 0xFFF0000000000000UL],
        ["5e-324", 0x0000000000000001UL],
        ["4.9e-324", 0x0000000000000001UL],
        ["2.4703282292062328e-324", 0x0000000000000001UL],
        ["2.4703282292062327e-324", 0x0000000000000000UL],
        ["2.5e-324", 0x0000000000000001UL],
        ["3e-324", 0x0000000000000001UL],
        ["7.4e-324", 0x0000000000000001UL],
        ["7.5e-324", 0x0000000000000002UL],
        ["2.2250738585072014e-308", 0x0010000000000000UL],
        ["2.2250738585072011e-308", 0x000FFFFFFFFFFFFFUL],
        ["2.2250738585072012e-308", 0x0010000000000000UL],
        ["1e-320", 0x00000000000007E8UL],
        ["1e-400", 0x0000000000000000UL],
        ["0.000000000000000000000000000000000000001", 0x37D5C72FB1552D83UL],
        ["1000000000000000000000000000000", 0x46293E5939A08CEAUL],
        ["1111111111111111111111111111111111111111", 0x480A1F41BA74C421UL],
        ["0.00000000000000000000000000000000000000001", 0x376BE03D0BF225C7UL],
        ["4.35", 0x4011666666666666UL],
        ["0.1e1", 0x3FF0000000000000UL],
        ["100e-2", 0x3FF0000000000000UL],
        ["1.e1", 0x4024000000000000UL],
        [".1e1", 0x3FF0000000000000UL],

        // 400 ones: past the float range
        [new string('1', 400), 0x7FF0000000000000UL],

        // 60 threes after the point
        ["0." + new string('3', 60), 0x3FD5555555555555UL],

        // 2**53 + 1 is exactly halfway between two doubles. A 1 that lies 900 digits further on is
        // past the digits that are read in full, and still tips the number up.
        ["9007199254740993." + new string('0', 900), 0x4340000000000000UL],
        ["9007199254740993." + new string('0', 900) + "1", 0x4340000000000001UL],

        // The top 64 bits of these products sit exactly on a tie, and the bits below them don't
        ["6516315304224647091e15", 0x46F41477654EFED3UL],
        ["9990972408965454683e8", 0x4589D3788FA447F9UL],
        ["9105116743071793840e10", 0x45F2633C2ACC94A5UL],
        ["8392061012473242107e7", 0x45515AB85900DAEDUL],

        // An exponent past 64 bits. This one is 2**64, which would wrap to 0.
        ["1e18446744073709551616", 0x7FF0000000000000UL],
        ["-1e18446744073709551616", 0xFFF0000000000000UL],
        ["1e-18446744073709551616", 0x0000000000000000UL],
        ["0e99999999999999999999", 0x0000000000000000UL],
    ];

    [Test]
    public void Parse_ExponentThatMakesUpForTenMillionZeros_IsReadInFull()
    {
        const int zeros = 10_000_000;

        // Python: float('0.' + '0' * 10000000 + '1e10000001') -> 1.0
        Assert.That(PythonFloat.Parse("0." + new string('0', zeros) + $"1e{zeros + 1}"), Is.EqualTo(1.0));
    }

    [TestCaseSource(nameof(ParseCases))]
    public void Parse_Text_ReturnsTheNearestDouble(string text, ulong expectedBits)
    {
        Assert.That(Bits(PythonFloat.Parse(text)), Is.EqualTo(expectedBits), $"gave {PythonFloat.Parse(text):R}");
    }

    // Python: float(text) != float(text), which only a NaN is
    [TestCase("nan")]
    [TestCase("NaN")]
    [TestCase("-nan")]
    [TestCase("+nan")]
    public void Parse_NanInAnySpelling_ReturnsNan(string text)
    {
        Assert.That(double.IsNaN(PythonFloat.Parse(text)), Is.True);
    }

    // Python: float(text) -> ValueError with this message
    static readonly object[][] ParseErrorCases =
    [
        ["", "could not convert string to float: ''"],
        [" ", "could not convert string to float: ' '"],
        ["abc", "could not convert string to float: 'abc'"],
        ["0x10", "could not convert string to float: '0x10'"],
        [".", "could not convert string to float: '.'"],
        ["e5", "could not convert string to float: 'e5'"],
        ["1e", "could not convert string to float: '1e'"],
        ["1e+", "could not convert string to float: '1e+'"],
        ["--1", "could not convert string to float: '--1'"],
        ["1..2", "could not convert string to float: '1..2'"],
        ["in", "could not convert string to float: 'in'"],
        ["infinit", "could not convert string to float: 'infinit'"],
        ["nan1", "could not convert string to float: 'nan1'"],
        ["1 2", "could not convert string to float: '1 2'"],
        ["1e5.0", "could not convert string to float: '1e5.0'"],
        ["+-1", "could not convert string to float: '+-1'"],
        ["1e 5", "could not convert string to float: '1e 5'"],
        ["- 1", "could not convert string to float: '- 1'"],
        ["infinityy", "could not convert string to float: 'infinityy'"],
        ["1f", "could not convert string to float: '1f'"],
        ["1,5", "could not convert string to float: '1,5'"],
        ["nane", "could not convert string to float: 'nane'"],
        ["a'b", "could not convert string to float: \"a'b\""],
        ["a\nb", "could not convert string to float: 'a\\nb'"],
        ["tab\there", "could not convert string to float: 'tab\\there'"],
        ["back\\slash", "could not convert string to float: 'back\\\\slash'"],
        ["\n", "could not convert string to float: '\\n'"],
    ];

    [TestCaseSource(nameof(ParseErrorCases))]
    public void Parse_TextThatIsNotAFloat_RaisesValueError(string text, string expectedMessage)
    {
        var exception = Assert.Throws<ValueException>(() => PythonFloat.Parse(text));

        Assert.That(exception!.Message, Is.EqualTo($"ValueError: {expectedMessage}"));
        Assert.That(PythonFloat.TryParse(text, out _), Is.False);
    }

    // Differ from CPython, which reads all three: 1000.5, 12.0 and 1.5. Chow reads neither digit
    // separators nor digits and spaces outside ASCII, in float() as in int(). See "Numbers" in
    // docs/CPYTHON_DIFFERENCES.md.
    [TestCase("1_000.5")]
    [TestCase("\uFF11\uFF12")]
    [TestCase("\u00A01.5")]
    public void Parse_DigitSeparatorOrTextOutsideAscii_RaisesValueError(string text)
    {
        Assert.Throws<ValueException>(() => PythonFloat.Parse(text));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Parse_RandomDecimalText_AgreesWithTheRuntime(int seed)
    {
        var random = new Random(seed);

        for (var i = 0; i < TextsPerSeed; i++)
        {
            var text = NextDecimalText(random);

            Assert.That(Bits(PythonFloat.Parse(text)), Is.EqualTo(Bits(RuntimeParse(text))), text);
        }
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Parse_TextHalfwayBetweenTwoDoubles_GoesToTheEvenOneUnlessNudged(int seed)
    {
        var random = new Random(seed);

        for (var i = 0; i < HalfwayPointsPerSeed; i++)
        {
            double below;

            do
            {
                below = Math.Abs(NextFiniteDouble(random));
            }
            while (below == double.MaxValue);

            var above = Math.BitIncrement(below);
            var even = (Bits(below) & 1UL) == 0UL ? below : above;

            // The halfway point, written out in full: digits * 10**-scale. One more digit, a place
            // lower, puts a number just above or just below it.
            HalfwayPoint(below, out var digits, out var scale);

            var halfway = $"{digits}e-{scale}";
            var justAbove = $"{digits}1e-{scale + 1}";
            var justBelow = $"{digits * 10 - 1}e-{scale + 1}";

            Assert.That(Bits(PythonFloat.Parse(halfway)), Is.EqualTo(Bits(even)), halfway);
            Assert.That(Bits(PythonFloat.Parse(justAbove)), Is.EqualTo(Bits(above)), justAbove);
            Assert.That(Bits(PythonFloat.Parse(justBelow)), Is.EqualTo(Bits(below)), justBelow);
        }
    }

    #endregion

    #region Rounding

    // Python: round(x, digits)
    static readonly object[][] RoundCases =
    [
        [0x4005666666666666UL, 2, 0x40055C28F5C28F5CUL], // round(2.675, 2) = 2.67
        [0x400551EB851EB852UL, 2, 0x40055C28F5C28F5CUL], // round(2.665, 2) = 2.67
        [0x3FF0147AE147AE14UL, 2, 0x3FF0000000000000UL], // round(1.005, 2) = 1.0
        [0x3FC0000000000000UL, 2, 0x3FBEB851EB851EB8UL], // round(0.125, 2) = 0.12
        [0x3FD8000000000000UL, 2, 0x3FD851EB851EB852UL], // round(0.375, 2) = 0.38
        [0x3FE0000000000000UL, 0, 0x0000000000000000UL], // round(0.5, 0) = 0.0
        [0x3FF8000000000000UL, 0, 0x4000000000000000UL], // round(1.5, 0) = 2.0
        [0x4004000000000000UL, 0, 0x4000000000000000UL], // round(2.5, 0) = 2.0
        [0xC004000000000000UL, 0, 0xC000000000000000UL], // round(-2.5, 0) = -2.0
        [0xBFE0000000000000UL, 0, 0x8000000000000000UL], // round(-0.5, 0) = -0.0
        [0x3FC3333333333333UL, 1, 0x3FB999999999999AUL], // round(0.15, 1) = 0.1
        [0x3FD0000000000000UL, 1, 0x3FC999999999999AUL], // round(0.25, 1) = 0.2
        [0x3FD6666666666666UL, 1, 0x3FD3333333333333UL], // round(0.35, 1) = 0.3
        [0x40934A456D5CFAADUL, 2, 0x40934A47AE147AE1UL], // round(1234.5678, 2) = 1234.57
        [0x40934A456D5CFAADUL, -2, 0x4092C00000000000UL], // round(1234.5678, -2) = 1200.0
        [0x40934A0000000000UL, -2, 0x4092C00000000000UL], // round(1234.5, -2) = 1200.0
        [0x4093880000000000UL, -2, 0x4092C00000000000UL], // round(1250.0, -2) = 1200.0
        [0x4095180000000000UL, -2, 0x4095E00000000000UL], // round(1350.0, -2) = 1400.0
        [0x402E000000000000UL, -1, 0x4034000000000000UL], // round(15.0, -1) = 20.0
        [0x4039000000000000UL, -1, 0x4034000000000000UL], // round(25.0, -1) = 20.0
        [0xC02E000000000000UL, -1, 0xC034000000000000UL], // round(-15.0, -1) = -20.0
        [0xC039000000000000UL, -1, 0xC034000000000000UL], // round(-25.0, -1) = -20.0
        [0x0000000000000001UL, 323, 0x0000000000000000UL], // round(5e-324, 323) = 0.0
        [0x0000000000000001UL, 324, 0x0000000000000001UL], // round(5e-324, 324) = 5e-324
        [0x7E37E43C8800759CUL, -299, 0x7E37E43C8800759CUL], // round(1e300, -299) = 1e+300
        [0x405EDD2F1A9FBE77UL, 400, 0x405EDD2F1A9FBE77UL], // round(123.456, 400) = 123.456
        [0x405EDD2F1A9FBE77UL, -400, 0x0000000000000000UL], // round(123.456, -400) = 0.0
        [0xC05EDD2F1A9FBE77UL, -400, 0x8000000000000000UL], // round(-123.456, -400) = -0.0
        [0x0000000000000000UL, 2, 0x0000000000000000UL], // round(0.0, 2) = 0.0
        [0x8000000000000000UL, 2, 0x8000000000000000UL], // round(-0.0, 2) = -0.0
        [0xBF50624DD2F1A9FCUL, 2, 0x8000000000000000UL], // round(-0.001, 2) = -0.0
        [0x4480F0CF064DD592UL, 2, 0x4480F0CF064DD592UL], // round(1e22, 2) = 1e+22
        [0x419D6F34547E6B75UL, 5, 0x419D6F34547E6C4CUL], // round(123456789.123456789, 5) = 123456789.12346
        [0x3FD3333333333334UL, 15, 0x3FD3333333333333UL], // round(0.1 + 0.2, 15) = 0.3
        [0x3FD3333333333334UL, 16, 0x3FD3333333333333UL], // round(0.1 + 0.2, 16) = 0.3
        [0x3FD3333333333334UL, 17, 0x3FD3333333333334UL], // round(0.1 + 0.2, 17) = 0.30000000000000004
        [0x4004000000000000UL, 1, 0x4004000000000000UL], // round(2.5, 1) = 2.5
        [0x4023FD70A3D70A3DUL, 2, 0x4023FAE147AE147BUL], // round(9.995, 2) = 9.99
        [0x3FD23D70A3D70A3DUL, 2, 0x3FD1EB851EB851ECUL], // round(0.285, 2) = 0.28
        [0x4341C37937E08001UL, -1, 0x4341C37937E08000UL], // round(1e16 + 2, -1) = 1e+16
        [0x4330000000000002UL, 0, 0x4330000000000002UL], // round(4503599627370497.5, 0) = 4503599627370498.0
        [0x3FE0000000000001UL, 0, 0x3FF0000000000000UL], // round(0.5000000000000001, 0) = 1.0
        [0x3FDFFFFFFFFFFFFFUL, 0, 0x0000000000000000UL], // round(0.49999999999999994, 0) = 0.0
        [0x7FF0000000000000UL, 2, 0x7FF0000000000000UL], // round(float('inf'), 2) = inf
        [0xFFF0000000000000UL, -2, 0xFFF0000000000000UL], // round(float('-inf'), -2) = -inf
        [0x3F0CD5F99C38B04BUL, 4, 0x3F1A36E2EB1C432DUL], // round(5.5e-5, 4) = 0.0001
        [0x3EFA36E2EB1C432DUL, 5, 0x3EFF75104D551D69UL], // round(2.5e-5, 5) = 3e-05
        [0x00000000000007E8UL, 322, 0x00000000000007E8UL], // round(1e-320, 322) = 1e-320
        [0x4020B0A3D70A3D71UL, 2, 0x4020B33333333333UL], // round(8.345, 2) = 8.35
        [0x7FE1CCF385EBC8A0UL, -308, 0x7FE1CCF385EBC8A0UL], // round(1e308, -308) = 1e+308
        [0x7FE005419221015DUL, -308, 0x7FE1CCF385EBC8A0UL], // round(0.9e308, -308) = 1e+308
    ];

    [TestCaseSource(nameof(RoundCases))]
    public void Round_DoubleToDigits_MatchesCPython(ulong bits, int digits, ulong expectedBits)
    {
        var result = PythonFloat.Round(Double(bits), digits);

        Assert.That(Bits(result), Is.EqualTo(expectedBits), $"round({Double(bits):R}, {digits}) gave {result:R}");
    }

    // Python: round(x)
    [TestCase(4503599627370497.0, 4503599627370497.0)]
    [TestCase(-4503599627370497.0, -4503599627370497.0)]
    [TestCase(8542406671359435.0, 8542406671359435.0)]
    [TestCase(9007199254740991.0, 9007199254740991.0)]
    [TestCase(-9007199254740991.0, -9007199254740991.0)]
    [TestCase(9007199254740992.0, 9007199254740992.0)]
    [TestCase(4503599627370495.5, 4503599627370496.0)]
    [TestCase(4503599627370494.5, 4503599627370494.0)]
    [TestCase(-4503599627370495.5, -4503599627370496.0)]
    [TestCase(2251799813685247.75, 2251799813685248.0)]
    [TestCase(0.49999999999999994, 0.0)]
    [TestCase(-0.49999999999999994, 0.0)]
    [TestCase(0.5, 0.0)]
    [TestCase(1.5, 2.0)]
    [TestCase(2.5, 2.0)]
    [TestCase(-0.5, 0.0)]
    [TestCase(-1.5, -2.0)]
    [TestCase(-2.5, -2.0)]
    [TestCase(0.0, 0.0)]
    [TestCase(5e-324, 0.0)]
    [TestCase(1e300, 1e300)]
    [TestCase(double.PositiveInfinity, double.PositiveInfinity)]
    [TestCase(double.NegativeInfinity, double.NegativeInfinity)]
    [TestCase(double.NaN, double.NaN)]
    public void RoundToWhole_Double_MatchesCPython(double value, double expected)
    {
        Assert.That(PythonFloat.RoundToWhole(value), Is.EqualTo(expected), $"round({value:R})");
    }

    // .NET 10 rounds to the nearest whole number correctly, where Unity's IL2CPP doesn't.
    [TestCase(1)]
    [TestCase(2)]
    public void RoundToWhole_RandomDoubles_AgreesWithMathRound(int seed)
    {
        var random = new Random(seed);

        for (var i = 0; i < 100_000; i++)
        {
            // From well below a half to well past 2**53, half of them exactly between two ints.
            var value = Math.ScaleB(random.NextDouble() - 0.5, random.Next(0, 60));

            if (i % 2 == 0)
            {
                value = Math.Floor(value) + 0.5;
            }

            Assert.That(PythonFloat.RoundToWhole(value), Is.EqualTo(Math.Round(value)), $"round({value:R})");
        }
    }

    // Python: round(x, digits) -> OverflowError: rounded value too large to represent
    [TestCase(0x7FEFFFFFFFFFFFFFUL, -307)]
    [TestCase(0xFFEFFFFFFFFFFFFFUL, -307)]
    [TestCase(0x7FEFFFFFFFFFFFFFUL, -308)]
    public void Round_ResultPastTheFloatRange_RaisesOverflowError(ulong bits, int digits)
    {
        var exception = Assert.Throws<OverflowErrorException>(() => PythonFloat.Round(Double(bits), digits));

        Assert.That(exception!.Message, Is.EqualTo("OverflowError: rounded value too large to represent"));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Round_RandomDoubles_AgreesWithRoundingTheExactDecimalText(int seed)
    {
        const int maxDigits = 20;

        var random = new Random(seed);

        for (var i = 0; i < DoublesPerSeed; i++)
        {
            // Below 2**20 with all 52 fraction bits random, so that none sits exactly on a tie,
            // which the F format rounds away from zero and Python to even. The tables cover ties.
            var value = (random.NextDouble() + 1.0) * Math.Pow(2.0, random.Next(-17, 20));

            if (random.Next(2) == 0)
            {
                value = -value;
            }

            var digits = random.Next(maxDigits + 1);
            var expected = RuntimeParse(value.ToString("F" + digits, CultureInfo.InvariantCulture));

            Assert.That(
                Bits(PythonFloat.Round(value, digits)),
                Is.EqualTo(Bits(expected)),
                $"round({value:R}, {digits})");
        }
    }

    #endregion

    #region Helpers

    static ulong Bits(double value) => BitConverter.DoubleToUInt64Bits(value);

    static double Double(ulong bits) => BitConverter.UInt64BitsToDouble(bits);

    static double RuntimeParse(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    // Any bit pattern that is a number: every exponent is as likely as any other, subnormals
    // included.
    static double NextFiniteDouble(Random random)
    {
        while (true)
        {
            var value = BitConverter.Int64BitsToDouble(random.NextInt64());

            if (double.IsFinite(value))
            {
                return value;
            }
        }
    }

    // A decimal number of 1 to 40 digits, with a point anywhere or nowhere, and half the time an
    // exponent that reaches past both ends of the float range.
    static string NextDecimalText(Random random)
    {
        const int maxDigits = 40;
        const int maxExponent = 340;

        var digitCount = random.Next(1, maxDigits + 1);
        var pointAt = random.Next(-1, digitCount + 1);
        var text = new System.Text.StringBuilder();

        if (random.Next(3) == 0)
        {
            text.Append('-');
        }

        for (var i = 0; i < digitCount; i++)
        {
            if (i == pointAt)
            {
                text.Append('.');
            }

            text.Append((char)('0' + random.Next(10)));
        }

        if (random.Next(2) == 0)
        {
            text.Append('e').Append(random.Next(-maxExponent, maxExponent + 1));
        }

        return text.ToString();
    }

    // The digits of a float's text that carry its value: "12" for "1200.0", "125" for "1.25e-07".
    static string SignificantDigits(string text)
    {
        return text.TrimStart('-').Split('e')[0].Replace(".", "").TrimStart('0').TrimEnd('0');
    }

    // A value's magnitude cut to that many digits, as digits * 10**exponent, and whether what was
    // cut off is less than (-1), exactly (0) or more than (1) half a unit of the last digit.
    static (BigInteger Digits, int Exponent, int Side) CutToDigits(double value, int digitCount)
    {
        // "d.ddd...E+XXX", with every digit of the exact value.
        var parts = Math.Abs(value).ToString(ExactDigitsFormat, CultureInfo.InvariantCulture).Split('E');
        var digits = parts[0].Replace(".", "");
        var cutOff = digits[digitCount..];
        var exponent = int.Parse(parts[1], CultureInfo.InvariantCulture) - (digitCount - 1);

        return (
            BigInteger.Parse(digits[..digitCount], CultureInfo.InvariantCulture),
            exponent,
            Math.Sign(string.CompareOrdinal(cutOff, "5".PadRight(cutOff.Length, '0'))));
    }

    static bool ReadsBackAs(double value, BigInteger digits, int exponent)
    {
        return Bits(RuntimeParse($"{digits}e{exponent}")) == Bits(Math.Abs(value));
    }

    // The number exactly halfway between a positive double and the next one up, as
    // digits * 10**-scale.
    static void HalfwayPoint(double below, out BigInteger digits, out int scale)
    {
        const int fractionBits = 52;
        const int exponentBias = 1075;
        const ulong fractionMask = (1UL << fractionBits) - 1UL;

        var bits = Bits(below);
        var biasedExponent = (int)(bits >> fractionBits);
        var mantissa = biasedExponent == 0 ? bits & fractionMask : (bits & fractionMask) | (1UL << fractionBits);

        // below is mantissa * 2**exponent, so halfway to the next is (2 * mantissa + 1) * 2**(exponent - 1).
        var exponent = Math.Max(biasedExponent, 1) - exponentBias - 1;
        digits = 2 * (BigInteger)mantissa + 1;

        if (exponent >= 0)
        {
            digits <<= exponent;
            scale = 0;
            return;
        }

        // Dividing by 2**n is multiplying by 5**n and moving the point n places.
        scale = -exponent;
        digits *= BigInteger.Pow(5, scale);
    }

    #endregion
}
