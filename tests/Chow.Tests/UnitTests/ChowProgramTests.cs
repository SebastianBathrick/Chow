using Chow;
using Chow.Interpreter.Exceptions;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Covers compiling source code once through <see cref="ChowEngine.Compile"/> and running the
/// resulting <see cref="ChowProgram"/> many times, plus the compile errors <c>Compile</c> raises.
/// </summary>
[TestFixture]
public class ChowProgramTests
{
    #region Running Programs

    [Test]
    public void Run_CompiledProgram_ReturnsLastExpressionValue()
    {
        var program = ChowEngine.Compile("40 + 2");

        ChowObject result = ChowEngine.Run(program);

        Assert.That(result == 42L, Is.True);
    }

    // List literals are built fresh on every run rather than stored in the constant pool, so one
    // run's mutations must not be visible to the next.
    [Test]
    public void Run_SameProgramTwice_DoesNotShareListLiteral()
    {
        var program = ChowEngine.Compile(
            """
            x = []
            x.append(1)
            len(x)
            """);

        ChowObject first = ChowEngine.Run(program, new ChowScope());
        ChowObject second = ChowEngine.Run(program, new ChowScope());

        Assert.That(first == 1L, Is.True);
        Assert.That(second == 1L, Is.True);
    }

    [Test]
    public void Run_SameProgramDifferentScopes_ReadsEachScope()
    {
        var program = ChowEngine.Compile("n * 10");
        var firstScope = new ChowScope();
        var secondScope = new ChowScope();
        firstScope["n"] = 2L;
        secondScope["n"] = 5L;

        ChowObject first = ChowEngine.Run(program, firstScope);
        ChowObject second = ChowEngine.Run(program, secondScope);

        Assert.That(first == 20L, Is.True);
        Assert.That(second == 50L, Is.True);
    }

    [Test]
    public void Run_SameProgramSharedScope_PersistsState()
    {
        var program = ChowEngine.Compile("count = count + 1");
        var scope = new ChowScope();
        scope["count"] = 1L;

        ChowEngine.Run(program, scope);
        ChowEngine.Run(program, scope);

        Assert.That(scope["count"] == 3L, Is.True);
    }

    [Test]
    public void Run_CompiledProgram_LeavesItsResultOutOfTheScope()
    {
        var program = ChowEngine.Compile("40 + 2");
        var scope = new ChowScope();

        ChowObject result = ChowEngine.Run(program, scope);

        Assert.Multiple(() =>
        {
            Assert.That(result == 42L, Is.True);
            Assert.That(scope.Length, Is.EqualTo(0));
        });
    }

    [Test]
    public void Run_ProgramDefiningFunction_FunctionCallableFromHost()
    {
        var program = ChowEngine.Compile(
            """
            def double(a):
                return a * 2
            """);
        var scope = new ChowScope();

        ChowEngine.Run(program, scope);
        ChowObject result = scope["double"].CallSelf(21L);

        Assert.That(result == 42L, Is.True);
    }

    [Test]
    public void Run_RuntimeError_ThrowsOnRunNotCompile()
    {
        var program = ChowEngine.Compile("1 / 0");

        Assert.Throws<ZeroDivisionException>(() => ChowEngine.Run(program));
    }

    [Test]
    public void Run_NullProgram_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ChowEngine.Run((ChowProgram)null!));
    }

    [Test]
    public void Run_ExcludeBuiltIns_BuiltInUndefined()
    {
        var program = ChowEngine.Compile("len([1])");
        var settings = new ChowRunSettings().WithExcludeBuiltIns();

        Assert.Throws<UndefinedNameException>(() => ChowEngine.Run(program, settings: settings));
    }

    // Source code is compiled before the scope is set up, so a compile error must not leave the
    // built-in functions (or anything else) behind in the host's scope.
    [Test]
    public void Run_SourceWithCompileError_LeavesScopeUnchanged()
    {
        var scope = new ChowScope();

        Assert.Catch<CompileException>(() => ChowEngine.Run("x = ", scope));

        Assert.That(scope.Length, Is.EqualTo(0));
    }

    #endregion

    #region Function Locals

    // Up to 64 locals are kept in slots and more are kept by name. Both have to read and assign
    // correctly, from the function itself and from a closure.
    [TestCase(64)]
    [TestCase(65)]
    public void Run_FunctionWithManyLocals_ReadsEveryLocal(int localCount)
    {
        // The parameter, the counter and the closure are locals as well.
        var numbered = localCount - 3;
        var last = numbered - 1;
        var assignments = string.Concat(Enumerable.Range(0, numbered).Select(i => $"    v{i} = p + {i}\n"));
        var sum = string.Join(" + ", Enumerable.Range(0, numbered).Select(i => $"v{i}"));

        var source =
            "def f(p):\n"
            + assignments
            + "    count = 0\n"
            + "    def bump():\n"
            + "        nonlocal count\n"
            + $"        count = count + v{last}\n"
            + "    bump()\n"
            + "    bump()\n"
            + $"    return {sum} + count * 1000000\n"
            + "f(100)";

        ChowObject result = ChowEngine.Run(source);

        var expectedSum = Enumerable.Range(0, numbered).Sum(i => 100L + i);
        var expectedCount = 2L * (100L + last);
        Assert.That(result == expectedSum + expectedCount * 1000000L, Is.True);
    }

    // The slot table is shared by every run of the program. The values must not be.
    [Test]
    public void Run_SameProgramOnManyThreads_KeepsLocalsApart()
    {
        const int threadCount = 8;
        const int runsPerThread = 50;

        var program = ChowEngine.Compile(
            """
            def total(n):
                own = n
                rest = 0
                if n > 0:
                    rest = total(n - 1)
                return own + rest
            total(start)
            """);

        Parallel.For(0, threadCount, thread =>
        {
            for (var run = 0; run < runsPerThread; run++)
            {
                var start = (long)(thread * 10 + run);
                var scope = new ChowScope();
                scope["start"] = start;

                ChowObject result = ChowEngine.Run(program, scope);

                Assert.That(result == start * (start + 1L) / 2L, Is.True);
            }
        });
    }

    // Whether a local has been assigned is up to each call, and a global of its name doesn't stand in.
    [Test]
    public void Run_LocalAssignedInSomeCallsOnly_IsUnboundInTheOthers()
    {
        var program = ChowEngine.Compile(
            """
            x = 1
            def f(assign):
                if assign:
                    x = 2
                return x
            f(True)
            f(False)
            """);

        for (var run = 0; run < 2; run++)
        {
            var exception = Assert.Throws<UnboundLocalException>(() => ChowEngine.Run(program));

            Assert.That(exception!.LineNumber, Is.EqualTo(5));
            Assert.That(exception.ErrorName, Is.EqualTo("UnboundLocalError"));
            Assert.That(exception.UndefinedName, Is.EqualTo("x"));
        }
    }

    // A host may catch every kind of unset name as one.
    [Test]
    public void Run_LocalReadBeforeAssignment_ThrowsAKindOfNameError()
    {
        Assert.Catch<UndefinedNameException>(() => ChowEngine.Run("def f():\n    return x\n    x = 2\nf()"));
    }

    // A failed `+=` must leave the operand stack and the variable as they were.
    [Test]
    public void Run_AugmentedAssignmentFails_LeavesTheVariable()
    {
        var scope = new ChowScope { ["x"] = 1L };

        Assert.Throws<DataTypeException>(() => ChowEngine.Run("x += 'a'", scope));
        ChowEngine.Run("x += 1", scope);

        Assert.That(scope["x"] == 2L, Is.True);
    }

    #endregion

    #region Compile Errors

    [TestCase("x = \"abc", typeof(ScannerException))]
    [TestCase("x = ", typeof(SyntaxException))]
    [TestCase("nonlocal x", typeof(SemanticException))]
    [TestCase("x = 1 $ 2", typeof(ScannerException))]
    [TestCase("a = [1, 2]\na[0:1] = [3]", typeof(SyntaxException))]
    [TestCase("x = None\nx is", typeof(SyntaxException))]
    [TestCase("x = None\nx is not", typeof(SyntaxException))]
    public void Compile_InvalidSource_ThrowsCompileException(string sourceCode, Type expectedType)
    {
        var exception = Assert.Catch<CompileException>(() => ChowEngine.Compile(sourceCode));

        Assert.That(exception, Is.InstanceOf(expectedType));
    }

    [Test]
    public void Compile_IntLiteralPast64Bits_Compiles()
    {
        // An int literal has no size limit until it reaches 4300 digits.
        var program = ChowEngine.Compile("99999999999999999999");

        Assert.That(ChowEngine.Run(program).ToString(), Is.EqualTo("99999999999999999999"));
    }

    [Test]
    public void Compile_IntLiteralOfMoreThan4300Digits_ReportsDigitCountAndLine()
    {
        // Python 3.11: the same SyntaxError, raised by its limit on converting text to an int.
        var exception = Assert.Catch<CompileException>(
            () => ChowEngine.Compile("x = 1\ny = " + new string('9', 4301)));

        Assert.That(exception, Is.InstanceOf<ScannerException>());
        Assert.That(exception!.LineNumber, Is.EqualTo(2));
        Assert.That(
            exception.Message,
            Is.EqualTo(
                "SyntaxError: Exceeds the limit (4300) for integer string conversion: value has 4301 digits; "
                + "use sys.set_int_max_str_digits() to increase the limit - Consider hexadecimal for huge "
                + "integer literals to avoid decimal conversion limits. on line 2"));
    }

    [Test]
    public void Compile_IntLiteralOf4300Digits_Compiles()
    {
        var digits = new string('9', 4300);

        Assert.DoesNotThrow(() => ChowEngine.Compile("x = " + digits));
    }

    [Test]
    public void Compile_BreakOutsideLoop_HasPlainMessage()
    {
        var exception = Assert.Catch<CompileException>(() => ChowEngine.Compile("break"));

        Assert.That(exception!.LineNumber, Is.EqualTo(1));
        Assert.That(exception.Message, Is.EqualTo("SyntaxError: 'break' outside loop on line 1"));
    }

    [Test]
    public void Compile_ContinueOutsideLoop_HasPlainMessage()
    {
        var exception = Assert.Catch<CompileException>(() => ChowEngine.Compile("x = 1\ncontinue"));

        Assert.That(exception!.LineNumber, Is.EqualTo(2));
        Assert.That(exception.Message, Is.EqualTo("SyntaxError: 'continue' not properly in loop on line 2"));
    }

    #endregion
}
