using Chow;
using Chow.Interpreter.Exceptions;

namespace Chow.Tests.UnitTests;

[TestFixture]
public class ChowScopeTests
{
    [Test]
    public void Indexer_SetThenGet_ReturnsStoredValue()
    {
        var scope = new ChowScope();

        scope["x"] = 5L;

        Assert.That(scope["x"] == 5L, Is.True);
    }

    [Test]
    public void Indexer_SeededVariable_VisibleToExecute()
    {
        var scope = new ChowScope();
        scope["x"] = 5L;

        ChowObject result = ChowEngine.Run("x + 1", scope);

        Assert.That(result == 6L, Is.True);
    }

    [Test]
    public void ExpressionResult_AfterExecute_HoldsLastExpressionValue()
    {
        ChowObject result = ChowEngine.Run("40 + 2", new ChowScope());

        Assert.That(result == 42L, Is.True);
    }

    [Test]
    public void Length_FreshScope_ReturnsZero()
    {
        var scope = new ChowScope();

        Assert.That(scope.Length, Is.EqualTo(0));
    }

    [Test]
    public void Length_AfterTwoAssignments_ReturnsTwo()
    {
        var scope = new ChowScope();

        scope["a"] = 1L;
        scope["b"] = 2L;

        Assert.That(scope.Length, Is.EqualTo(2));
    }

    [Test]
    public void ImplicitConversions_RoundTripThroughChowValue_PreservesState()
    {
        var scope = new ChowScope();
        scope["x"] = 7L;

        ChowObject asObject = scope;
        ChowScope backToScope = asObject;

        Assert.That(backToScope["x"] == 7L, Is.True);
    }

    [Test]
    public void TryGetValue_VariableThatIsSet_ReturnsIt()
    {
        var scope = new ChowScope { ["x"] = 7L };

        Assert.Multiple(() =>
        {
            Assert.That(scope.TryGetValue("x", out var value), Is.True);
            Assert.That(value == 7L, Is.True);
        });
    }

    [TestCase("missing")]
    [TestCase("len")]
    [TestCase("__name__")]
    public void TryGetValue_VariableThatIsNotSet_ReturnsFalseAndNone(string name)
    {
        var scope = new ChowScope();
        ChowEngine.Run("x = len([1])", scope);

        Assert.Multiple(() =>
        {
            Assert.That(scope.TryGetValue(name, out var value), Is.False);
            Assert.That(value.IsNone, Is.True);
        });
    }

    [Test]
    public void TryGetValue_NullName_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ChowScope().TryGetValue(null!, out _));
    }

    // Lambdas with no cast, which the indexer can't take.
    [Test]
    public void AddFunction_LambdasThatReturnAValue_AreCallableFromScripts()
    {
        var scope = new ChowScope();
        scope.AddFunction("zero", () => 10L);
        scope.AddFunction("one", a => a);
        scope.AddFunction("two", (a, b) => (long)a + (long)b);
        scope.AddFunction("three", (a, b, c) => $"{a}{b}{c}");

        var result = ChowEngine.Run("str([zero(), one(1), two(1, 2), three(1, 2, 3)])", scope);

        Assert.That(result.ToString(), Is.EqualTo("[10, 1, 3, '123']"));
    }

    [Test]
    public void AddFunction_LambdasThatReturnNothing_ReturnNone()
    {
        var calls = new List<string>();
        var scope = new ChowScope();
        scope.AddFunction("zero", () => calls.Add("0"));
        scope.AddFunction("one", a => calls.Add($"{a}"));
        scope.AddFunction("two", (a, b) => calls.Add($"{a}{b}"));
        scope.AddFunction("three", (a, b, c) => calls.Add($"{a}{b}{c}"));

        var result = ChowEngine.Run("str([zero(), one(1), two(1, 2), three(1, 2, 3)])", scope);

        Assert.Multiple(() =>
        {
            Assert.That(result.ToString(), Is.EqualTo("[None, None, None, None]"));
            Assert.That(calls, Is.EqualTo(new[] { "0", "1", "12", "123" }));
        });
    }

    [Test]
    public void AddFunction_NullFunction_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ChowScope().AddFunction("f", (Action)null!));
    }

    // Covers the wrapper delegating the class type-check flags to the object it wraps.
    [Test]
    public void ClassTypeChecks_Scope_ReportFalse()
    {
        var scope = new ChowScope();

        Assert.Multiple(() =>
        {
            Assert.That(scope.IsClass, Is.False);
            Assert.That(scope.IsClassInstance, Is.False);
            Assert.That(scope.IsScope, Is.True);
        });
    }

    #region Built-Ins

    // The built-ins are shared by every scope and are none of its variables, as in CPython, where a
    // module has no attribute called len.
    [Test]
    public void Length_AfterARun_CountsOnlyTheScopesOwnVariables()
    {
        var scope = new ChowScope();

        ChowEngine.Run("x = len([1, 2])", scope);

        Assert.That(scope.Length, Is.EqualTo(1));
    }

    [Test]
    public void Indexer_NameOfABuiltIn_IsNotSet()
    {
        var scope = new ChowScope();
        ChowEngine.Run("x = len([1, 2])", scope);

        Assert.Throws<KeyNotFoundException>(() => _ = scope["len"]);
    }

    [Test]
    public void Run_BuiltInNameSetBeforeTheFirstRun_ScriptSeesTheHostsValue()
    {
        var scope = new ChowScope();
        scope["max"] = 5L;

        var first = ChowEngine.Run("max", scope);
        var second = ChowEngine.Run("max", scope);

        Assert.Multiple(() =>
        {
            Assert.That(first == 5L, Is.True);
            Assert.That(second == 5L, Is.True);
            Assert.That(scope["max"] == 5L, Is.True);
        });
    }

    [Test]
    public void Run_BuiltInReplacedInOneScope_OtherScopesKeepIt()
    {
        var replaced = new ChowScope();
        var other = new ChowScope();
        ChowEngine.Run("len = 5", replaced);

        Assert.Multiple(() =>
        {
            Assert.That(ChowEngine.Run("len", replaced) == 5L, Is.True);
            Assert.That(ChowEngine.Run("len([1, 2])", other) == 2L, Is.True);
        });
    }

    #endregion

    #region Functions Called From Another Scope

    // The expected values are what CPython 3.11 gives when the library is a module of its own and the
    // caller imports it.
    const string LibrarySource =
        """
        count = 0

        def bump():
            global count
            count = count + 1
            return count

        def make_fresh():
            global fresh
            fresh = 99

        class Recorder:
            def record(self):
                global count
                count = count + 10
                return count

        recorder = Recorder()

        def outer():
            def inner():
                global count
                count = count + 100
                return count
            return inner()

        def run_twice(callback):
            bump()
            return str([callback(), callback()])

        n = 5

        def read_early():
            def inner():
                nonlocal n
                return n
            result = inner()
            n = 1
            return result
        """;

    [TestCase("bump()", 1L)]
    [TestCase("recorder.record()", 10L)]
    [TestCase("outer()", 100L)]
    public void Global_FunctionFromAnotherScope_UsesTheScopeItWasDefinedIn(string call, long expected)
    {
        var library = RunLibrary();
        var caller = ShareWith(library, "bump", "recorder", "outer");

        ChowObject result = ChowEngine.Run($"count = 1000\n{call}", caller);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo((ChowObject)expected));
            Assert.That(library["count"], Is.EqualTo((ChowObject)expected));
            Assert.That(caller["count"], Is.EqualTo((ChowObject)1000L));
        });
    }

    [Test]
    public void Global_CallerHasNoSuchVariable_StillFindsIt()
    {
        var library = RunLibrary();
        var caller = ShareWith(library, "bump");

        ChowEngine.Run("bump()\nbump()", caller);

        Assert.That(library["count"], Is.EqualTo((ChowObject)2L));
        Assert.Throws<UndefinedNameException>(() => ChowEngine.Run("count", caller));
    }

    [Test]
    public void Global_NewVariable_IsMadeInTheScopeTheFunctionWasDefinedIn()
    {
        var library = RunLibrary();
        var caller = ShareWith(library, "make_fresh");

        ChowEngine.Run("make_fresh()", caller);

        Assert.That(library["fresh"], Is.EqualTo((ChowObject)99L));
        Assert.Throws<UndefinedNameException>(() => ChowEngine.Run("fresh", caller));
    }

    // Goes from the caller's code into the library's and back, so each call has to switch scopes.
    [Test]
    public void Global_CallbackFromTheCaller_EachFunctionUsesItsOwnScope()
    {
        var library = RunLibrary();
        var caller = ShareWith(library, "run_twice");

        ChowObject result = ChowEngine.Run(
            """
            count = 1000
            def bump_caller():
                global count
                count = count + 1
                return count
            run_twice(bump_caller)
            """,
            caller);

        Assert.Multiple(() =>
        {
            Assert.That(result.ToString(), Is.EqualTo("[1001, 1002]"));
            Assert.That(library["count"], Is.EqualTo((ChowObject)1L));
            Assert.That(caller["count"], Is.EqualTo((ChowObject)1002L));
        });
    }

    // The library has a module-level `n`, which `nonlocal` must not reach.
    [Test]
    public void Nonlocal_NotYetAssigned_DoesNotFindTheModuleVariable()
    {
        var library = RunLibrary();
        var caller = ShareWith(library, "read_early");

        Assert.Throws<UndefinedNameException>(() => ChowEngine.Run("read_early()", library));
        Assert.Throws<UndefinedNameException>(() => ChowEngine.Run("read_early()", caller));
    }

    static ChowScope RunLibrary()
    {
        var library = new ChowScope();
        ChowEngine.Run(LibrarySource, library);
        return library;
    }

    static ChowScope ShareWith(ChowScope library, params string[] names)
    {
        var caller = new ChowScope();

        foreach (var name in names)
        {
            caller[name] = library[name];
        }

        return caller;
    }

    #endregion
}
