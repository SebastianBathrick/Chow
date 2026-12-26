using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Checks the argument-count errors a <see cref="BuiltInSignature"/> raises, one wording per
/// <see cref="BuiltInArity"/>. Every expected message was produced by Python 3.11.0, by the call
/// named beside it.
/// </summary>
public class BuiltInSignatureTests
{
    // [].clear(1), [].clear(1, 2)
    [TestCase(1, "list.clear() takes no arguments (1 given)")]
    [TestCase(2, "list.clear() takes no arguments (2 given)")]
    public void ThrowIfArityMismatch_NoArguments_UsesQualifiedName(int argumentCount, string expected)
    {
        var signature = new BuiltInSignature("clear", BuiltInArity.NoArguments, "list");

        AssertArityError(signature, argumentCount, expected);
    }

    // [].append(), [].append(1, 2)
    [TestCase(0, "list.append() takes exactly one argument (0 given)")]
    [TestCase(2, "list.append() takes exactly one argument (2 given)")]
    public void ThrowIfArityMismatch_OneArgument_UsesQualifiedName(int argumentCount, string expected)
    {
        var signature = new BuiltInSignature("append", BuiltInArity.OneArgument, "list");

        AssertArityError(signature, argumentCount, expected);
    }

    // len(), a function, has no type in front of its name.
    [Test]
    public void ThrowIfArityMismatch_OneArgumentFunction_UsesBareName()
    {
        var signature = new BuiltInSignature("len", BuiltInArity.OneArgument);

        AssertArityError(signature, 0, "len() takes exactly one argument (0 given)");
    }

    // range(), range(1, 2, 3, 4), [].insert(1), reversed(), min(), [1].pop(1, 2)
    [TestCase("range", 1, 3, 0, "range expected at least 1 argument, got 0")]
    [TestCase("range", 1, 3, 4, "range expected at most 3 arguments, got 4")]
    [TestCase("insert", 2, 2, 1, "insert expected 2 arguments, got 1")]
    [TestCase("reversed", 1, 1, 0, "reversed expected 1 argument, got 0")]
    [TestCase("min", 1, BuiltInSignature.Unlimited, 0, "min expected at least 1 argument, got 0")]
    [TestCase("pop", 0, 1, 2, "pop expected at most 1 argument, got 2")]
    public void ThrowIfArityMismatch_Expected_NamesTheBrokenLimit(
        string name, int minimum, int maximum, int argumentCount, string expected)
    {
        // The owner's type name is left out of this wording, as CPython leaves it out.
        var signature = new BuiltInSignature(name, BuiltInArity.Expected, minimum, maximum, "list");

        AssertArityError(signature, argumentCount, expected);
    }

    // int(1, 2, 3), "".startswith(), "".startswith(1, 2, 3, 4), socket.htons(), socket.htons(1, 2)
    [TestCase("int", 0, 2, 3, "int() takes at most 2 arguments (3 given)")]
    [TestCase("startswith", 1, 3, 0, "startswith() takes at least 1 argument (0 given)")]
    [TestCase("startswith", 1, 3, 4, "startswith() takes at most 3 arguments (4 given)")]
    [TestCase("htons", 1, 1, 0, "htons() takes exactly 1 argument (0 given)")]
    [TestCase("htons", 1, 1, 2, "htons() takes exactly 1 argument (2 given)")]
    public void ThrowIfArityMismatch_Takes_NamesTheBrokenLimit(
        string name, int minimum, int maximum, int argumentCount, string expected)
    {
        var signature = new BuiltInSignature(name, BuiltInArity.Takes, minimum, maximum);

        AssertArityError(signature, argumentCount, expected);
    }

    [TestCase(nameof(BuiltInArity.Any), 0)]
    [TestCase(nameof(BuiltInArity.Any), 1)]
    [TestCase(nameof(BuiltInArity.Any), 500)]
    [TestCase(nameof(BuiltInArity.NoArguments), 0)]
    [TestCase(nameof(BuiltInArity.OneArgument), 1)]
    public void ThrowIfArityMismatch_AcceptedCount_DoesNotThrow(string arity, int argumentCount)
    {
        var signature = new BuiltInSignature("name", ParseArity(arity));

        Assert.DoesNotThrow(() => signature.ThrowIfArityMismatch(argumentCount));
    }

    [TestCase(nameof(BuiltInArity.Expected))]
    [TestCase(nameof(BuiltInArity.Takes))]
    public void ThrowIfArityMismatch_CountInsideRange_DoesNotThrow(string arity)
    {
        var signature = new BuiltInSignature("name", ParseArity(arity), 1, 3);

        Assert.Multiple(() =>
        {
            Assert.DoesNotThrow(() => signature.ThrowIfArityMismatch(1));
            Assert.DoesNotThrow(() => signature.ThrowIfArityMismatch(2));
            Assert.DoesNotThrow(() => signature.ThrowIfArityMismatch(3));
        });
    }

    [Test]
    public void QualifiedName_Method_PutsTheTypeInFront()
    {
        var signature = new BuiltInSignature("append", BuiltInArity.OneArgument, "list");

        Assert.Multiple(() =>
        {
            Assert.That(signature.Name, Is.EqualTo("append"));
            Assert.That(signature.QualifiedName, Is.EqualTo("list.append"));
        });
    }

    [Test]
    public void QualifiedName_Function_IsItsName()
    {
        var signature = new BuiltInSignature("len", BuiltInArity.OneArgument);

        Assert.That(signature.QualifiedName, Is.EqualTo("len"));
    }

    [Test]
    public void UsesConsole_NewSignature_IsFalse()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new BuiltInSignature("len", BuiltInArity.OneArgument).UsesConsole, Is.False);
            Assert.That(new BuiltInSignature("pop", BuiltInArity.Expected, 0, 1, "list").UsesConsole, Is.False);
        });
    }

    // input(1, 2)
    [Test]
    public void ForConsoleFunction_ReturnsMarkedCopyWithTheSameNamesAndLimits()
    {
        var signature = new BuiltInSignature("input", BuiltInArity.Expected, 0, 1);

        var marked = signature.ForConsoleFunction();

        Assert.Multiple(() =>
        {
            Assert.That(marked.UsesConsole, Is.True);
            Assert.That(signature.UsesConsole, Is.False);
            Assert.That(marked.Name, Is.EqualTo("input"));
            Assert.That(marked.QualifiedName, Is.EqualTo("input"));
            Assert.DoesNotThrow(() => marked.ThrowIfArityMismatch(0));
            Assert.DoesNotThrow(() => marked.ThrowIfArityMismatch(1));
        });
        AssertArityError(marked, 2, "input expected at most 1 argument, got 2");
    }

    // A ranged arity can't say what its limits are, so leaving them out is a mistake in the
    // interpreter and not something a script can cause.
    [TestCase(nameof(BuiltInArity.Expected))]
    [TestCase(nameof(BuiltInArity.Takes))]
    public void Constructor_RangedArityWithoutLimits_Throws(string arity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new BuiltInSignature("name", ParseArity(arity)));
    }

    // BuiltInArity is internal, so a public test method can't take one. Cases pass its name.
    static BuiltInArity ParseArity(string name)
    {
        return Enum.Parse<BuiltInArity>(name);
    }

    static void AssertArityError(BuiltInSignature signature, int argumentCount, string expected)
    {
        var exception = Assert.Throws<DataTypeException>(() => signature.ThrowIfArityMismatch(argumentCount));

        // Raised away from the VM, so no line number follows the message.
        Assert.That(exception!.Message, Is.EqualTo($"TypeError: {expected}"));
    }
}
