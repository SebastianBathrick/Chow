using System.Globalization;
using System.Numerics;
using Chow.SourceData;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Reads test operands and expected values written the way Python writes them, so that a table
/// row can be the expression that was run in CPython: <c>2**64 + 1</c>, <c>-1.5</c>, <c>True</c>,
/// <c>'ab'</c>. Most ints past 64 bits don't fit a C# literal, and a public test method can't
/// take a <see cref="SourceValue"/> as a parameter, so the fixtures pass strings and read them
/// here.
/// </summary>
static class PythonNotation
{
    /// <summary>
    /// Reads a value: <c>None</c>, <c>True</c>, <c>False</c>, a string in single quotes with no
    /// escapes, a float as Python's repr prints it (with a point, an exponent, or <c>inf</c> or
    /// <c>nan</c>), or anything <see cref="Int"/> reads.
    /// </summary>
    public static SourceValue Value(string text)
    {
        switch (text)
        {
            case "None":
                return SourceValue.None;
            case "True":
                return new SourceValue(true);
            case "False":
                return new SourceValue(false);
            case "inf":
                return new SourceValue(double.PositiveInfinity);
            case "-inf":
                return new SourceValue(double.NegativeInfinity);
            case "nan":
                return new SourceValue(double.NaN);
        }

        if (text.Length >= 2 && text[0] == '\'' && text[^1] == '\'')
        {
            return new SourceValue(text[1..^1]);
        }

        // Python's repr of a float is the shortest text that reads back as the same float.
        if (text.Contains('.') || text.Contains('e'))
        {
            return new SourceValue(double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture));
        }

        return new SourceValue(Int(text));
    }

    /// <summary>
    /// Reads an int: decimal digits, <c>+ - * **</c>, unary minus and brackets, with Python's
    /// precedence, so <c>-2**64</c> is <c>-(2**64)</c>.
    /// </summary>
    public static BigInteger Int(string expression)
    {
        var position = 0;
        var value = ReadSum(expression, ref position);

        Assert.That(position, Is.EqualTo(expression.Length), $"Unread text in '{expression}'");
        return value;
    }

    static BigInteger ReadSum(string text, ref int position)
    {
        var value = ReadProduct(text, ref position);

        while (true)
        {
            if (TryRead(text, ref position, '+'))
            {
                value += ReadProduct(text, ref position);
            }
            else if (TryRead(text, ref position, '-'))
            {
                value -= ReadProduct(text, ref position);
            }
            else
            {
                return value;
            }
        }
    }

    static BigInteger ReadProduct(string text, ref int position)
    {
        var value = ReadUnary(text, ref position);

        // ReadPower has already taken any ** there was, so a * here is a multiplication.
        while (TryRead(text, ref position, '*'))
        {
            value *= ReadUnary(text, ref position);
        }

        return value;
    }

    static BigInteger ReadUnary(string text, ref int position)
    {
        return TryRead(text, ref position, '-')
            ? -ReadUnary(text, ref position)
            : ReadPower(text, ref position);
    }

    static BigInteger ReadPower(string text, ref int position)
    {
        var value = ReadAtom(text, ref position);
        var mark = position;

        if (TryRead(text, ref position, '*') && position < text.Length && text[position] == '*')
        {
            position++;
            return BigInteger.Pow(value, (int)ReadUnary(text, ref position));
        }

        position = mark;
        return value;
    }

    static BigInteger ReadAtom(string text, ref int position)
    {
        if (TryRead(text, ref position, '('))
        {
            var inner = ReadSum(text, ref position);

            Assert.That(TryRead(text, ref position, ')'), Is.True, $"Unclosed bracket in '{text}'");
            return inner;
        }

        var start = position;

        while (position < text.Length && char.IsAsciiDigit(text[position]))
        {
            position++;
        }

        Assert.That(position, Is.GreaterThan(start), $"Expected a number at {start} in '{text}'");
        return BigInteger.Parse(text.AsSpan(start, position - start), CultureInfo.InvariantCulture);
    }

    // Skips spaces, then takes the symbol if it is next.
    static bool TryRead(string text, ref int position, char symbol)
    {
        while (position < text.Length && text[position] == ' ')
        {
            position++;
        }

        if (position < text.Length && text[position] == symbol)
        {
            position++;
            return true;
        }

        return false;
    }
}
