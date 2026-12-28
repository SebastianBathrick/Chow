using Chow;
using Chow.Bytecode;
using Chow.Interpreter;
using Chow.Interpreter.Exceptions;

namespace Chow.Tests;

/// <summary>
/// Classes: what a class body may hold and which names it sees, private names, construction, and
/// the type of a value. Each case is a script that leaves its results in <c>log</c>. The expected
/// log and error, line number included, are what CPython 3.11 gives for the same text. A case never
/// shows the repr of a class or instance, which leaves out the module name in Chow.
/// </summary>
[TestFixture]
public class ClassTests
{
    [TestCaseSource(nameof(ClassBodyCases))]
    [TestCaseSource(nameof(ClassScopeCases))]
    [TestCaseSource(nameof(PrivateNameCases))]
    [TestCaseSource(nameof(ConstructionCases))]
    [TestCaseSource(nameof(TypeCases))]
    [TestCaseSource(nameof(ImplicitNameCases))]
    [TestCaseSource(nameof(PlainBodyNameCases))]
    public void Run_Script_MatchesPython(string program, string expectedLog, string expectedError)
    {
        var scope = new ChowScope();
        var error = "";

        try
        {
            ChowEngine.Run(program, scope);
        }
        catch (ChowException ex)
        {
            error = ex.Message;
        }

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.EqualTo(expectedError));
            Assert.That(scope.TryGetValue("log", out var log) ? log.ToString() : "", Is.EqualTo(expectedLog));
        });
    }

    // A failed class body leaves nothing behind: the class isn't bound, and the scope runs again.
    [Test]
    public void Run_ClassBodyFails_ScopeStaysUsable()
    {
        var scope = new ChowScope();

        Assert.Throws<UndefinedNameException>(() => ChowEngine.Run("class A:\n    x = 1\n    y = missing", scope));

        Assert.Multiple(() =>
        {
            Assert.That(scope.TryGetValue("A", out _), Is.False);
            Assert.That(scope.TryGetValue("x", out _), Is.False);
            Assert.That(ChowEngine.Run("class A:\n    x = 2\nA.x", scope), Is.EqualTo(new ChowObject(2)));
        });
    }

    // A class that is its own __init__, or the __init__ of its own __init__, could never be made.
    // CPython words it "maximum recursion depth exceeded while calling a Python object".
    [TestCase("class A:\n    pass\nA.__init__ = A\nA()", 1000)]
    [TestCase("class A:\n    pass\nA.__init__ = A\nA()", ChowRunSettings.NoRecursionLimit)]
    [TestCase("class A:\n    pass\nclass B:\n    __init__ = A\nA.__init__ = B\nA(1)", 1000)]
    [TestCase("class A:\n    pass\nclass B:\n    __init__ = A\nclass C:\n    __init__ = B\nA.__init__ = C\nC()", 3)]
    [TestCase("class A:\n    pass\nclass B:\n    __init__ = A\nclass C:\n    __init__ = B\nclass D:\n    __init__ = C\nA.__init__ = B\nD()", 1000)]
    public void Run_ClassIsItsOwnInit_RaisesRecursionError(string program, int maxRecursionDepth)
    {
        var settings = new ChowRunSettings().WithMaxRecursionDepth(maxRecursionDepth);

        var error = Assert.Throws<RecursionException>(() => ChowEngine.Run(program, settings: settings));

        Assert.That(
            error!.Message,
            Does.StartWith(maxRecursionDepth == ChowRunSettings.NoRecursionLimit
                ? "RecursionError: maximum recursion depth exceeded on line"
                : $"RecursionError: maximum recursion depth of {maxRecursionDepth} exceeded on line"));
    }

    // A host function as __init__ is called as a built-in function is: with the arguments alone.
    [Test]
    public void Run_HostFunctionAsInit_GetsTheArgumentsAndNotTheInstance()
    {
        var received = new List<object>();
        var scope = new ChowScope();
        scope["hook"] = ChowObject.Create((Action<object>)(value => received.Add(value)));

        ChowEngine.Run("class A:\n    __init__ = hook\na = A(4)\nb = A('x')\nok = type(a) == A", scope);

        Assert.Multiple(() =>
        {
            Assert.That(received, Is.EqualTo(new object[] { 4L, "x" }));
            Assert.That(scope["ok"] == true, Is.True);
        });
    }

    [Test]
    public void Run_HostFunctionAsInitReturnsAValue_RaisesTypeError()
    {
        var scope = new ChowScope();
        scope["hook"] = ChowObject.Create((Func<object, object>)(value => value));

        var error = Assert.Throws<DataTypeException>(
            () => ChowEngine.Run("class A:\n    __init__ = hook\nx = 1\na = A(4)", scope));

        Assert.That(error!.Message, Is.EqualTo("TypeError: __init__() should return None, not 'int' on line 4"));
    }

    // The host's own call of a class goes the same way as a script's.
    [Test]
    public void CallSelf_ClassWithInitThatIsNotAFunction_MatchesAScriptsCall()
    {
        var scope = new ChowScope();
        ChowEngine.Run(
            """
            store = []
            class A:
                __init__ = store.append
            class B:
                __init__ = 5
            class C:
                def __init__(self, x):
                    store.append(x)
            class D:
                __init__ = C
            class E:
                def __init__(self):
                    return 5
            """,
            scope);

        var instance = scope["A"].CallSelf(3L);

        Assert.Multiple(() =>
        {
            Assert.That(instance.IsNone, Is.False);
            Assert.That(scope["store"].ToString(), Is.EqualTo("[3]"));
            Assert.That(
                Assert.Throws<DataTypeException>(() => scope["B"].CallSelf())!.Message,
                Does.StartWith("TypeError: 'int' object is not callable"));
            Assert.That(
                Assert.Throws<DataTypeException>(() => scope["D"].CallSelf(8L))!.Message,
                Does.StartWith("TypeError: __init__() should return None, not 'C'"));
            Assert.That(scope["store"].ToString(), Is.EqualTo("[3, 8]"));
            Assert.That(
                Assert.Throws<DataTypeException>(() => scope["E"].CallSelf())!.Message,
                Is.EqualTo("TypeError: __init__() should return None, not 'int'"));
        });
    }

    // A class body's variables belong to the class, so none of them reaches the scope it ran in.
    [Test]
    public void Run_ClassBody_BindsOnlyTheClassInTheScope()
    {
        var scope = new ChowScope();

        ChowEngine.Run("class A:\n    'doc'\n    x = 1\n    def m(self):\n        return 1\n    for i in [1]:\n        pass", scope);

        Assert.That(scope.Length, Is.EqualTo(1));
    }

    // An expression statement in a class body is not the value of the run.
    [TestCase("class A:\n    5", "None")]
    [TestCase("class A:\n    'doc'", "None")]
    [TestCase("7\nclass A:\n    5", "7")]
    [TestCase("class A:\n    x = 5\nA.x", "5")]
    public void Run_ClassBodyExpression_IsNotTheResult(string source, string expected)
    {
        Assert.That(ChowEngine.Run(source).ToString(), Is.EqualTo(expected));
    }

    // One compiled program makes a new class on every run, in whichever scope runs it.
    [Test]
    public void Run_CompiledClass_MakesANewClassPerRun()
    {
        var program = ChowEngine.Compile("class A:\n    items = []\n    items.append(start)\nA");
        var first = new ChowScope();
        var second = new ChowScope();
        first["start"] = 1;
        second["start"] = 2;

        var firstClass = ChowEngine.Run(program, first);
        var secondClass = ChowEngine.Run(program, second);
        var againClass = ChowEngine.Run(program, first);

        Assert.Multiple(() =>
        {
            Assert.That(firstClass.GetAttribute("items").ToString(), Is.EqualTo("[1]"));
            Assert.That(secondClass.GetAttribute("items").ToString(), Is.EqualTo("[2]"));
            Assert.That(againClass.GetAttribute("items").ToString(), Is.EqualTo("[1]"));
            Assert.That(firstClass, Is.Not.EqualTo(againClass));
        });
    }

    // Python shows the module too: <class '__main__.A'> and <__main__.A object at 0x...>.
    [TestCase("class A:\n    pass\nstr(A)", "<class 'A'>")]
    [TestCase("class A:\n    pass\nstr(A())", "<A object>")]
    [TestCase("def f():\n    class A:\n        pass\n    return A\nstr(f())", "<class 'f.<locals>.A'>")]
    [TestCase("def f():\n    class A:\n        pass\n    return A\nstr(f()())", "<f.<locals>.A object>")]
    [TestCase("class A:\n    class B:\n        pass\nstr([A.B, A.B()])", "[<class 'A.B'>, <A.B object>]")]
    [TestCase("class A:\n    pass\nA.__name__ = 'Z'\nstr([A, A()])", "[<class 'A'>, <A object>]")]
    [TestCase("class A:\n    pass\nA.__qualname__ = 'Q.Z'\nstr([A, A()])", "[<class 'Q.Z'>, <Q.Z object>]")]
    [TestCase("class A:\n    pass\nstr(type(A()))", "<class 'A'>")]
    public void Run_ClassAndInstanceRepr_ShowsQualifiedNameWithoutModule(string source, string expected)
    {
        Assert.That(ChowEngine.Run(source).ToString(), Is.EqualTo(expected));
    }

    // Python can make a class from three arguments. Chow says that it can't.
    [Test]
    public void Run_TypeWithThreeArguments_ThrowsTypeErrorThatSaysSo()
    {
        var exception = Assert.Throws<DataTypeException>(() => ChowEngine.Run("type('A', 1, {})"));

        Assert.That(
            exception!.Message,
            Is.EqualTo("TypeError: type() with 3 arguments, which makes a class, is not supported on line 1"));
    }

    // Python builds a function, method or module from arguments, or words the error for each
    // differently. Chow has one message for every type it can't make a value of.
    [TestCase("def f():\n    pass\ntype(f)()", "function")]
    [TestCase("class A:\n    def m(self):\n        pass\ntype(A().m)(1, 2)", "method")]
    public void Run_CallTypeThatCannotBeCreated_ThrowsTypeError(string source, string typeName)
    {
        var exception = Assert.Throws<DataTypeException>(() => ChowEngine.Run(source));

        Assert.That(exception!.Message, Does.StartWith($"TypeError: cannot create '{typeName}' instances"));
    }

    // A value the host passes in has no Python type. Chow calls it object, and a plain scope scope.
    [Test]
    public void Run_TypeOfHostValues_NamesThemObjectAndScope()
    {
        var scope = new ChowScope();
        scope["host"] = ChowObject.Create(new System.Text.StringBuilder());
        scope["inner"] = new ChowScope();
        scope.AddFunction("call", () => { });

        var result = ChowEngine.Run(
            "[type(host).__name__, type(inner).__name__, type(call).__name__, host.__class__ is type(host)]",
            scope);

        Assert.That(result.ToString(), Is.EqualTo("['object', 'scope', 'object', True]"));
    }

    // The host reads the same __class__ a script does, and is refused the same assignments.
    [Test]
    public void GetAttribute_ClassFromTheHost_IsWhatAScriptSees()
    {
        var scope = new ChowScope();
        ChowEngine.Run("class A:\n    pass\na = A()", scope);
        ChowObject module = new ChowModule();
        ChowObject plainScope = new ChowScope();

        Assert.Multiple(() =>
        {
            Assert.That(scope["a"].GetAttribute("__class__").ToString(), Is.EqualTo("<class 'A'>"));
            Assert.That(scope["A"].GetAttribute("__class__").ToString(), Is.EqualTo("<class 'type'>"));
            Assert.That(module.GetAttribute("__class__").ToString(), Is.EqualTo("<class 'module'>"));
            Assert.That(plainScope.GetAttribute("__class__").ToString(), Is.EqualTo("<class 'scope'>"));

            var error = Assert.Catch<ChowException>(() => module.SetAttribute("__class__", 5));
            Assert.That(error!.Message, Is.EqualTo("TypeError: __class__ must be set to a class, not 'int' object"));
        });
    }

    [Test]
    public void Compile_ClassDocstring_IsAssignedAndNotAlsoRunAsAStatement()
    {
        var codes = CompileClassBody("class A:\n    'text'\n");
        var codesOfLaterString = CompileClassBody("class A:\n    x = 1\n    'text'\n");

        Assert.Multiple(() =>
        {
            Assert.That(codes, Does.Not.Contain(OperationCode.Pop));

            // Anywhere but first, a string is a statement like any other.
            Assert.That(codesOfLaterString, Does.Contain(OperationCode.Pop));
        });
    }

    [Test]
    public void Compile_ClassBody_AssignsItsImplicitNamesOnlyWhenOneGoesElsewhere()
    {
        var plain = CompileClassBody("class A:\n    'text'\n");
        var sentElsewhere = CompileClassBody("class A:\n    global __module__\n    'text'\n");

        Assert.Multiple(() =>
        {
            // The VM sets the names of a plain body from its definition.
            Assert.That(plain, Is.EqualTo(new[] { OperationCode.BuildClass }));

            // Reads __name__, then assigns __module__ where the body declared it.
            Assert.That(sentElsewhere, Does.Contain(OperationCode.PushClassBodyValue));
            Assert.That(sentElsewhere, Does.Contain(OperationCode.AssignGlobal));
        });
    }

    // The class's definition is the module chunk's first constant.
    static List<OperationCode> CompileClassBody(string sourceCode)
    {
        var definition = (ClassDefinition)VirtualMachine.Compile(sourceCode).ReadConstant(0).ToObject();

        return definition.BodyChunk.Instructions.Select(instr => instr.Code).ToList();
    }

    static TestCaseData Case(string name, string program, string expectedLog, string expectedError)
    {
        return new TestCaseData(program, expectedLog, expectedError).SetArgDisplayNames(name);
    }

    #region Class bodies

    static IEnumerable<TestCaseData> ClassBodyCases()
    {
        yield return Case(
            "Body_VariableUsesEarlierVariable",
            """
            class A:
                x = 1
                y = x + 1
            log = [A.x, A.y]
            """,
            "[1, 2]",
            "");

        yield return Case(
            "Body_MethodAssignedToSecondName",
            """
            class A:
                def m(self):
                    return 1
                m2 = m
            log = [A().m2(), A().m()]
            """,
            "[1, 1]",
            "");

        yield return Case(
            "Body_MethodCalledInBody",
            """
            class A:
                def m(self):
                    return 7
                r = m(None)
            log = [A.r]
            """,
            "[7]",
            "");

        yield return Case(
            "Body_If",
            """
            class A:
                if 1 < 2:
                    x = 'yes'
                else:
                    x = 'no'
                if not x:
                    y = 1
            log = [A.x]
            """,
            "['yes']",
            "");

        yield return Case(
            "Body_IfDefinesMethod",
            """
            flag = True
            class A:
                if flag:
                    def m(self):
                        return 'on'
                else:
                    def m(self):
                        return 'off'
            log = [A().m()]
            """,
            "['on']",
            "");

        yield return Case(
            "Body_For",
            """
            class A:
                total = 0
                for i in range(4):
                    if i == 1:
                        continue
                    total = total + i
                else:
                    done = True
            log = [A.total, A.i, A.done]
            """,
            "[5, 3, True]",
            "");

        yield return Case(
            "Body_ForBreak",
            """
            class A:
                for i in [5, 6, 7]:
                    if i == 6:
                        break
                else:
                    missed = True
            log = [A.i]
            A().missed
            """,
            "[6]",
            "AttributeError: 'A' object has no attribute 'missed' on line 8");

        yield return Case(
            "Body_While",
            """
            class A:
                n = 0
                while n < 3:
                    n += 1
            log = [A.n]
            """,
            "[3]",
            "");

        yield return Case(
            "Body_AugmentedAssignmentReadsGlobal",
            """
            n = 5
            class A:
                n += 1
            log = [A.n, n]
            """,
            "[6, 5]",
            "");

        yield return Case(
            "Body_AugmentedAttributeAndSubscript",
            """
            class A:
                items = [1, 2]
                items[0] += 10
                items.append(3)
            log = [A.items]
            """,
            "[[11, 2, 3]]",
            "");

        yield return Case(
            "Body_ExpressionStatements",
            """
            log = []
            class A:
                log.append('first')
                x = 1
                log.append(x)
                [1, 2]
                3
            log.append(A.x)
            """,
            "['first', 1, 1]",
            "");

        yield return Case(
            "Body_RunsOncePerStatement",
            """
            log = []
            def make():
                class A:
                    log.append('body')
                return A
            make()
            make()
            """,
            "['body', 'body']",
            "");

        yield return Case(
            "Body_Pass",
            """
            class A:
                pass
            class B:
                pass
                x = 1
                pass
            log = [B.x]
            """,
            "[1]",
            "");

        yield return Case(
            "Body_EmptyBrackets",
            """
            class A():
                x = 1
            log = [A.x, A().x]
            """,
            "[1, 1]",
            "");

        yield return Case(
            "Body_Docstring",
            """
            class A:
                'the doc'
                x = 1
            class B:
                x = 1
            log = [A.__doc__, B.__doc__, A().__doc__]
            """,
            "['the doc', None, 'the doc']",
            "");

        yield return Case(
            "Body_DocstringDoubleQuoted",
            """
            class A:
                "double quoted"
                def m(self):
                    return 1
            log = [A.__doc__, A().m()]
            """,
            "['double quoted', 1]",
            "");

        yield return Case(
            "Body_DocstringOnlyFirstStatement",
            """
            class A:
                x = 1
                'not a doc'
            log = [A.__doc__]
            """,
            "[None]",
            "");

        yield return Case(
            "Body_DocstringThenAssigned",
            """
            class A:
                'first'
                __doc__ = 'second'
            class B:
                __doc__ = 'assigned'
                'ignored'
            log = [A.__doc__, B.__doc__]
            """,
            "['second', 'assigned']",
            "");

        yield return Case(
            "Body_DocstringReadInBody",
            """
            class A:
                'cd'
                x = __doc__
            log = [A.x]
            """,
            "['cd']",
            "");

        yield return Case(
            "Body_ModuleAndQualnameReadInBody",
            """
            class A:
                x = __name__
                y = __module__
                z = __qualname__
            log = [A.x, A.y, A.z]
            """,
            "['__main__', '__main__', 'A']",
            "");

        yield return Case(
            "Body_ModuleAttribute",
            """
            class A:
                pass
            log = [A.__module__, A().__module__]
            A.__module__ = 'm'
            log.append(A.__module__)
            """,
            "['__main__', '__main__', 'm']",
            "");

        yield return Case(
            "Body_ModuleAssignedInBody",
            """
            class A:
                __module__ = 5
            log = [A.__module__]
            """,
            "[5]",
            "");

        yield return Case(
            "Body_LaterMethodReplacesVariable",
            """
            class A:
                f = 2
                def f(self):
                    return 1
            log = [A().f()]
            """,
            "[1]",
            "");

        yield return Case(
            "Body_LaterVariableReplacesMethod",
            """
            class A:
                def f(self):
                    return 1
                f = 2
            log = [A.f, A().f]
            """,
            "[2, 2]",
            "");

        yield return Case(
            "Body_LaterMethodReplacesMethod",
            """
            class A:
                def f(self):
                    return 1
                def f(self):
                    return 2
            log = [A().f()]
            """,
            "[2]",
            "");

        yield return Case(
            "Body_NestedClass",
            """
            class A:
                class B:
                    v = 1
                    def m(self):
                        return 2
                w = B.v + 1
                b = B()
            log = [A.B.v, A.w, A.b.m(), A.B().m()]
            """,
            "[1, 2, 2, 2]",
            "");

        yield return Case(
            "Body_NestedClassCannotSeeOuterVariable",
            """
            class A:
                x = 5
                class B:
                    y = x
            """,
            "",
            "NameError: name 'x' is not defined on line 4");

        yield return Case(
            "Body_MethodCannotSeeClassVariable",
            """
            class A:
                x = 5
                def m(self):
                    return x
            A().m()
            """,
            "",
            "NameError: name 'x' is not defined on line 4");

        yield return Case(
            "Body_MethodSeesGlobalNotClassVariable",
            """
            x = 1
            class A:
                x = 5
                def m(self):
                    return x
            log = [A().m(), A.x]
            """,
            "[1, 5]",
            "");

        yield return Case(
            "Body_VariableShadowsBuiltIn",
            """
            class A:
                len = 5
                y = len
            log = [A.y, len([1])]
            """,
            "[5, 1]",
            "");

        yield return Case(
            "Body_BuiltInReadBeforeShadowed",
            """
            class A:
                y = len
                len = 5
            log = [A.y is len, A.len]
            """,
            "[True, 5]",
            "");

        yield return Case(
            "Body_ReadsGlobalBeforeAssigningSameName",
            """
            x = 1
            class A:
                y = x
                x = 2
                z = x
            log = [A.y, A.x, A.z, x]
            """,
            "[1, 2, 2, 1]",
            "");

        yield return Case(
            "Body_UndefinedName",
            """
            class A:
                x = 1
                y = missing
            """,
            "",
            "NameError: name 'missing' is not defined on line 3");

        yield return Case(
            "Body_ErrorKeepsLineOfStatement",
            """
            class A:
                x = 1

                y = x + 'a'
            """,
            "",
            "TypeError: unsupported operand type(s) for +: 'int' and 'str' on line 4");

        yield return Case(
            "Body_ClassNotBoundUntilBodyEnds",
            """
            class A:
                x = 1
                y = A
            """,
            "",
            "NameError: name 'A' is not defined on line 3");

        yield return Case(
            "Body_RebindsEarlierClassOfSameName",
            """
            class A:
                v = 1
            class A:
                w = A.v + 1
            log = [A.w]
            A().v
            """,
            "[2]",
            "AttributeError: 'A' object has no attribute 'v' on line 6");

        yield return Case(
            "Body_ReturnIsSyntaxError",
            """
            class A:
                return 1
            """,
            "",
            "SyntaxError: 'return' outside function on line 2");

        yield return Case(
            "Body_ReturnInClassInFunctionIsSyntaxError",
            """
            def f():
                class A:
                    return 1
            """,
            "",
            "SyntaxError: 'return' outside function on line 3");

        yield return Case(
            "Body_BreakOutsideLoopIsSyntaxError",
            """
            for i in [1]:
                class A:
                    break
            """,
            "",
            "SyntaxError: 'break' outside loop on line 3");

        yield return Case(
            "Body_ContinueOutsideLoopIsSyntaxError",
            """
            while True:
                class A:
                    continue
            """,
            "",
            "SyntaxError: 'continue' not properly in loop on line 3");

        yield return Case(
            "Body_ClassInLoop",
            """
            classes = []
            for i in range(3):
                class A:
                    v = i * 2
                classes.append(A)
            log = [classes[0].v, classes[1].v, classes[2].v, classes[0] is classes[1]]
            """,
            "[0, 2, 4, False]",
            "");

        yield return Case(
            "Body_ClassInIf",
            """
            if True:
                class A:
                    v = 1
            log = [A.v]
            """,
            "[1]",
            "");

    }

    #endregion

    #region Names in a class body

    static IEnumerable<TestCaseData> ClassScopeCases()
    {
        yield return Case(
            "Scope_ReadsEnclosingFunctionVariable",
            """
            x = 1
            def f():
                x = 2
                class A:
                    y = x
                return A.y
            log = [f()]
            """,
            "[2]",
            "");

        yield return Case(
            "Scope_AssignedNameSkipsEnclosingFunction",
            """
            x = 1
            def f():
                x = 2
                class A:
                    y = x
                    x = 3
                return [A.y, A.x, x]
            log = f()
            """,
            "[1, 3, 2]",
            "");

        yield return Case(
            "Scope_AssignedNameWithNoGlobal",
            """
            def f():
                x = 2
                class A:
                    y = x
                    x = 3
                return A.y
            log = [f()]
            """,
            "",
            "NameError: name 'x' is not defined on line 4");

        yield return Case(
            "Scope_EnclosingVariableNotYetAssigned",
            """
            def f():
                class A:
                    y = x
                x = 2
                return A.y
            log = [f()]
            """,
            "",
            "NameError: cannot access free variable 'x' where it is not associated with a value in enclosing scope on line 3");

        yield return Case(
            "Scope_MethodSeesEnclosingFunctionNotClass",
            """
            x = 1
            def f():
                class A:
                    x = 5
                    def m(self):
                        return x
                return A().m()
            log = [f()]
            """,
            "[1]",
            "");

        yield return Case(
            "Scope_MethodSeesEnclosingFunctionVariable",
            """
            def f():
                x = 1
                class A:
                    def m(self):
                        return x
                x = 2
                return A().m()
            log = [f()]
            """,
            "[2]",
            "");

        yield return Case(
            "Scope_ParameterReadInBody",
            """
            def f(n):
                class A:
                    v = n
                    w = n + 1
                return A
            log = [f(1).v, f(2).w, f(1) is f(1)]
            """,
            "[1, 3, False]",
            "");

        yield return Case(
            "Scope_TwoFunctionsOut",
            """
            def outer():
                a = 1
                def inner():
                    class A:
                        v = a
                        def m(self):
                            return a + 1
                    return [A.v, A().m()]
                return inner()
            log = outer()
            """,
            "[1, 2]",
            "");

        yield return Case(
            "Scope_GlobalDeclaration",
            """
            x = 1
            class A:
                global x
                x = 2
                y = x
            log = [x, A.y]
            A().x
            """,
            "[2, 2]",
            "AttributeError: 'A' object has no attribute 'x' on line 7");

        yield return Case(
            "Scope_GlobalDeclarationInFunction",
            """
            x = 1
            def f():
                x = 10
                class A:
                    global x
                    y = x
                    x = 2
                return [A.y, x]
            log = [f(), x]
            """,
            "[[1, 10], 2]",
            "");

        yield return Case(
            "Scope_GlobalAfterAssignment",
            """
            x = 1
            class A:
                x = 2
                global x
            """,
            "",
            "SyntaxError: name 'x' is assigned to before global declaration on line 4");

        yield return Case(
            "Scope_GlobalAfterUse",
            """
            x = 1
            class A:
                y = x
                global x
            """,
            "",
            "SyntaxError: name 'x' is used prior to global declaration on line 4");

        yield return Case(
            "Scope_NonlocalDeclaration",
            """
            def f():
                x = 1
                class A:
                    nonlocal x
                    x = 2
                    y = x
                return [x, A.y]
            log = f()
            """,
            "[2, 2]",
            "");

        yield return Case(
            "Scope_NonlocalAtModuleLevelClass",
            """
            class A:
                nonlocal x
            """,
            "",
            "SyntaxError: no binding for nonlocal 'x' found on line 2");

        yield return Case(
            "Scope_NonlocalNeverNamesClassVariable",
            """
            def f():
                class A:
                    x = 1
                    def m(self):
                        nonlocal x
            """,
            "",
            "SyntaxError: no binding for nonlocal 'x' found on line 5");

        yield return Case(
            "Scope_NonlocalPassesOverClass",
            """
            def f():
                x = 1
                class A:
                    x = 5
                    def m(self):
                        nonlocal x
                        x = x + 1
                        return x
                r = A().m()
                return [r, x, A.x]
            log = f()
            """,
            "[2, 2, 5]",
            "");

        yield return Case(
            "Scope_FunctionInBodyClosesOverFunctionLocals",
            """
            def f():
                k = 3
                class A:
                    k2 = k * 2
                    def get(self):
                        return k
                k = 4
                return [A.k2, A().get()]
            log = f()
            """,
            "[6, 4]",
            "");

        yield return Case(
            "Scope_ClassVariableNamedLikeParameter",
            """
            def f(v):
                class A:
                    v = v
                return A.v
            v = 9
            log = [f(1)]
            """,
            "[9]",
            "");

        yield return Case(
            "Scope_ForTargetIsClassVariable",
            """
            i = 'global'
            class A:
                for i in [1, 2]:
                    pass
            log = [A.i, i]
            """,
            "[2, 'global']",
            "");

        yield return Case(
            "Scope_RecursionThroughClassBody",
            """
            def depth(n):
                class A:
                    v = n
                    if n > 0:
                        w = depth(n - 1)
                    else:
                        w = 0
                return A.v + A.w
            log = [depth(5)]
            """,
            "[15]",
            "");

        yield return Case(
            "Scope_QualifiedNames",
            """
            def f():
                class A:
                    class B:
                        def m(self):
                            class C:
                                pass
                            return C
                return A
            A = f()
            log = [A.__qualname__, A.B.__qualname__, A.B().m().__qualname__, A.__name__, A.B.__name__]
            """,
            "['f.<locals>.A', 'f.<locals>.A.B', 'f.<locals>.A.B.m.<locals>.C', 'A', 'B']",
            "");

        yield return Case(
            "Scope_QualifiedNameOfGlobalClass",
            """
            def f():
                global G
                class G:
                    class H:
                        pass
            f()
            log = [G.__qualname__, G.H.__qualname__]
            """,
            "['G', 'G.H']",
            "");

        yield return Case(
            "Scope_QualifiedNameAssignedInBody",
            """
            class A:
                __qualname__ = 'Z.Y'
            log = [A.__qualname__, A.__name__]
            """,
            "['Z.Y', 'A']",
            "");

        yield return Case(
            "Scope_QualifiedNameMustBeStr",
            """
            class A:
                x = 1
                __qualname__ = 5
            """,
            "",
            "TypeError: type __qualname__ must be a str, not int on line 1");

    }

    #endregion

    #region Private names

    static IEnumerable<TestCaseData> PrivateNameCases()
    {
        yield return Case(
            "Private_ClassVariable",
            """
            class A:
                __p = 1
                def m(self):
                    return self.__p
            log = [A().m(), A._A__p]
            """,
            "[1, 1]",
            "");

        yield return Case(
            "Private_NotReachableFromOutside",
            """
            class A:
                __p = 1
            a = A()
            a.__p
            """,
            "",
            "AttributeError: 'A' object has no attribute '__p' on line 4");

        yield return Case(
            "Private_Method",
            """
            class A:
                def __m(self):
                    return 1
                def n(self):
                    return self.__m() + A.__m(self)
            log = [A().n(), A()._A__m()]
            """,
            "[2, 1]",
            "");

        yield return Case(
            "Private_InstanceAttribute",
            """
            class A:
                def __init__(self):
                    self.__v = 3
                def get(self):
                    return self.__v
            a = A()
            log = [a.get(), a._A__v]
            a.__v
            """,
            "[3, 3]",
            "AttributeError: 'A' object has no attribute '__v' on line 8");

        yield return Case(
            "Private_Parameter",
            """
            class A:
                def m(self, __x):
                    return __x + 1
            log = [A().m(3)]
            """,
            "[4]",
            "");

        yield return Case(
            "Private_LocalAndClosure",
            """
            class A:
                def m(self):
                    __y = 4
                    def g():
                        return __y
                    return g()
            log = [A().m()]
            """,
            "[4]",
            "");

        yield return Case(
            "Private_GlobalReadIsMangled",
            """
            __g = 7
            class A:
                def m(self):
                    return __g
            A().m()
            """,
            "",
            "NameError: name '_A__g' is not defined on line 4");

        yield return Case(
            "Private_GlobalReadFindsMangledName",
            """
            _A__g = 7
            class A:
                def m(self):
                    return __g
            log = [A().m()]
            """,
            "[7]",
            "");

        yield return Case(
            "Private_GlobalDeclaration",
            """
            class A:
                def m(self):
                    global __gg
                    __gg = 3
            A().m()
            log = [_A__gg]
            """,
            "[3]",
            "");

        yield return Case(
            "Private_DunderAndUnderscoresOnly",
            """
            class A:
                def m(self):
                    self.__dunder__ = 1
                    self.__ = 2
                    self.___t = 3
                    self._s = 4
                    return [self.__dunder__, self.__, self._A___t, self._s]
            log = A().m()
            """,
            "[1, 2, 3, 4]",
            "");

        yield return Case(
            "Private_ClassNameUnderscores",
            """
            class _A:
                __p = 1
            class __B__:
                __p = 2
            class ___:
                __p = 3
            class B_:
                __p = 4
            log = [_A._A__p, __B__._B____p, ___.__p, B_._B___p]
            """,
            "[1, 2, 3, 4]",
            "");

        yield return Case(
            "Private_NestedClassName",
            """
            class A:
                class __I:
                    __q = 2
            log = [A._A__I._I__q, A._A__I.__name__, A._A__I.__qualname__]
            """,
            "[2, '__I', 'A.__I']",
            "");

        yield return Case(
            "Private_InnermostClassDecides",
            """
            class A:
                class B:
                    __v = 1
                    def m(self):
                        return self.__v
                def n(self):
                    return A.B._B__v
            log = [A.B().m(), A().n()]
            """,
            "[1, 1]",
            "");

        yield return Case(
            "Private_FString",
            """
            class A:
                __p = 6
                def m(self):
                    __loc = 2
                    return f'{self.__p}{__loc}'
            log = [A().m()]
            """,
            "['62']",
            "");

        yield return Case(
            "Private_ForTarget",
            """
            class A:
                for __i in [5]:
                    pass
                def m(self):
                    for __j in [8]:
                        pass
                    return __j
            log = [A._A__i, A().m()]
            """,
            "[5, 8]",
            "");

        yield return Case(
            "Private_AugmentedAssignment",
            """
            class A:
                __v = 1
                __v += 1
                def m(self):
                    self.__w = 1
                    self.__w += 4
                    return self.__w
            log = [A._A__v, A().m()]
            """,
            "[2, 5]",
            "");

        yield return Case(
            "Private_OtherObjectsAttribute",
            """
            class B:
                pass
            class A:
                def m(self, other):
                    other.__x = 1
                    return other._A__x
            log = [A().m(B())]
            """,
            "[1]",
            "");

        yield return Case(
            "Private_OutsideClassNotMangled",
            """
            class A:
                pass
            a = A()
            a.__x = 1
            __y = 2
            def f(__z):
                return __z
            log = [a.__x, __y, f(3)]
            """,
            "[1, 2, 3]",
            "");

        yield return Case(
            "Private_FunctionInsideMethod",
            """
            class A:
                def m(self):
                    def __helper(v):
                        return v * 2
                    return __helper(4)
            log = [A().m()]
            """,
            "[8]",
            "");

        yield return Case(
            "Private_ClassAttributeErrorNamesMangled",
            """
            class A:
                def m(self):
                    return self.__missing
            A().m()
            """,
            "",
            "AttributeError: 'A' object has no attribute '_A__missing' on line 3");

        // One declaration that lists several names: each private one is mangled, and no other.
        yield return Case(
            "Private_GlobalOfPlainThenPrivateName",
            """
            a = 1
            __b = 2
            _A__b = 3
            class A:
                global a, __b
                a = 10
                __b = 20
            log = [a, __b, _A__b]
            """,
            "[10, 2, 20]",
            "");

        yield return Case(
            "Private_GlobalOfTwoPrivateNames",
            """
            _A__a = 1
            _A__b = 2
            class A:
                global __a, __b
                __a = 10
                __b = 20
            log = [_A__a, _A__b]
            """,
            "[10, 20]",
            "");

        yield return Case(
            "Private_GlobalOfPrivateNameBetweenPlainOnes",
            """
            _A__b = 2
            c = 3
            class A:
                def m(self):
                    global c, __b, d
                    c = 30
                    __b = 20
                    d = 40
            A().m()
            log = [c, _A__b, d]
            """,
            "[30, 20, 40]",
            "");

        yield return Case(
            "Private_NonlocalOfPrivateNameBetweenPlainOnes",
            """
            def o():
                a = 1
                _A__b = 2
                c = 3
                class A:
                    def m(self):
                        nonlocal a, __b, c
                        a = 10
                        __b = 20
                        c = 30
                A().m()
                return [a, _A__b, c]
            log = o()
            """,
            "[10, 20, 30]",
            "");

        yield return Case(
            "Private_NonlocalOfTwoPrivateNames",
            """
            def o():
                _A__a = 1
                _A__b = 2
                class A:
                    def m(self):
                        nonlocal __a, __b
                        __a += 10
                        __b += 20
                A().m()
                return [_A__a, _A__b]
            log = o()
            """,
            "[11, 22]",
            "");

        yield return Case(
            "Private_GlobalOfDunderPrivateAndPlainNames",
            """
            class A:
                def m(self, x):
                    global __x__, __y, _z
                    __x__ = x
                    __y = x + 1
                    _z = x + 2
            A().m(5)
            log = [__x__, _A__y, _z]
            """,
            "[5, 6, 7]",
            "");
    }

    #endregion

    #region Construction and methods

    static IEnumerable<TestCaseData> ConstructionCases()
    {
        yield return Case(
            "Init_ReturnsInt",
            """
            class A:
                def __init__(self):
                    return 5

            x = 1
            A()
            """,
            "",
            "TypeError: __init__() should return None, not 'int' on line 6");

        yield return Case(
            "Init_ReturnsList",
            """
            class A:
                def __init__(self):
                    return [1]
            A()
            """,
            "",
            "TypeError: __init__() should return None, not 'list' on line 4");

        yield return Case(
            "Init_ReturnsInstance",
            """
            class B:
                pass
            class A:
                def __init__(self):
                    return B()
            A()
            """,
            "",
            "TypeError: __init__() should return None, not 'B' on line 6");

        yield return Case(
            "Init_ReturnsFalse",
            """
            class A:
                def __init__(self):
                    return False
            A()
            """,
            "",
            "TypeError: __init__() should return None, not 'bool' on line 4");

        // The line is the call's, also when what runs next is on another line.
        yield return Case(
            "Init_ReturnsValueInAListOverSeveralLines",
            """
            class A:
                def __init__(self):
                    return 5
            log = [
                A(),
                2,
            ]
            """,
            "",
            "TypeError: __init__() should return None, not 'int' on line 5");

        yield return Case(
            "Init_ReturnsValueInADictOverSeveralLines",
            """
            class A:
                def __init__(self):
                    return 5
            log = [1]
            log[0] = {
               'a': A()
               ,
               'b': 2}
            """,
            "[1]",
            "TypeError: __init__() should return None, not 'int' on line 6");

        yield return Case(
            "Init_ReturnsNoneExplicitly",
            """
            class A:
                def __init__(self):
                    self.v = 1
                    return None
            log = [A().v]
            """,
            "[1]",
            "");

        yield return Case(
            "Init_BareReturn",
            """
            class A:
                def __init__(self, flag):
                    self.v = 1
                    if flag:
                        return
                    self.v = 2
            log = [A(True).v, A(False).v]
            """,
            "[1, 2]",
            "");

        yield return Case(
            "Init_ReturnErrorIsOnCallLine",
            """
            class A:
                def __init__(self):
                    return 5
            def make():
                x = 1
                return A()
            make()
            """,
            "",
            "TypeError: __init__() should return None, not 'int' on line 6");

        yield return Case(
            "Init_ReturnErrorAfterSideEffects",
            """
            log = []
            class A:
                def __init__(self):
                    log.append('ran')
                    return 'x'
            A()
            """,
            "['ran']",
            "TypeError: __init__() should return None, not 'str' on line 6");

        yield return Case(
            "Init_CalledDirectlyMayReturnValue",
            """
            class A:
                def __init__(self):
                    return 5
            class C:
                pass
            log = [A.__init__(C())]
            """,
            "[5]",
            "");

        yield return Case(
            "Init_NoInitWithArguments",
            """
            class A:
                pass
            A(1)
            """,
            "",
            "TypeError: A() takes no arguments on line 3");

        yield return Case(
            "Init_NoInitWithTwoArguments",
            """
            class A:
                x = 1
            A(1, 2)
            """,
            "",
            "TypeError: A() takes no arguments on line 3");

        yield return Case(
            "Init_LaterDefinitionWins",
            """
            class A:
                def __init__(self):
                    self.v = 0
                def __init__(self, v):
                    self.v = v
            log = [A(3).v]
            """,
            "[3]",
            "");

        yield return Case(
            "Init_AssignedAfterClass",
            """
            class A:
                pass
            def init(self, v):
                self.v = v
            A.__init__ = init
            log = [A(4).v]
            """,
            "[4]",
            "");

        yield return Case(
            "Init_DefinedInIf",
            """
            class A:
                if True:
                    def __init__(self):
                        self.v = 'yes'
            log = [A().v]
            """,
            "['yes']",
            "");

        yield return Case(
            "Init_BoundMethodOfAnotherObject",
            """
            class B:
                def m(self, x):
                    self.z = x
            b = B()
            class A:
                __init__ = b.m
            a = A(4)
            log = [b.z]
            """,
            "[4]",
            "");

        yield return Case(
            "Init_CalledAgainOnInstance",
            """
            class A:
                def __init__(self, v):
                    self.v = v
            a = A(1)
            a.__init__(5)
            log = [a.v, A.__init__(a, 6), a.v]
            """,
            "[5, None, 6]",
            "");

        yield return Case(
            "Init_OnInstanceIsIgnored",
            """
            class A:
                pass
            def init():
                return 5
            a = A()
            a.__init__ = init
            log = [a.__init__(), A() is a]
            """,
            "[5, False]",
            "");

        yield return Case(
            "Method_BoundMethodAsClassVariableKeepsItsObject",
            """
            class B:
                def m(self):
                    return self
            b = B()
            class A:
                f = b.m
            log = [A().f() is b, A.f() is b]
            """,
            "[True, True]",
            "");

        yield return Case(
            "Method_FunctionAsClassVariableIsBound",
            """
            def g(self):
                return self
            class A:
                f = g
            a = A()
            log = [a.f() is a]
            """,
            "[True]",
            "");

        yield return Case(
            "Method_BuiltInAsClassVariableIsNotBound",
            """
            class A:
                size = len
            a = A()
            log = [a.size([1, 2]), A.size('abc')]
            """,
            "[2, 3]",
            "");

        // Python calls whatever a class holds as __init__. Only a function gets the instance: a
        // built-in, a class or a bound method gets the arguments alone. What it returns has to be
        // None, which an instance of a class used as __init__ never is.
        yield return Case(
            "Init_Int",
            """
            class A:
                __init__ = 5
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: 'int' object is not callable on line 4");

        yield return Case(
            "Init_NoneWithArguments",
            """
            class A:
                __init__ = None
            log = [0]
            a = A(1)
            """,
            "[0]",
            "TypeError: 'NoneType' object is not callable on line 4");

        yield return Case(
            "Init_String",
            """
            class A:
                __init__ = 'text'
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: 'str' object is not callable on line 4");

        yield return Case(
            "Init_List",
            """
            class A:
                __init__ = [1]
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: 'list' object is not callable on line 4");

        yield return Case(
            "Init_BuiltInFunctionWithTooFewArguments",
            """
            class A:
                __init__ = len
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: len() takes exactly one argument (0 given) on line 4");

        yield return Case(
            "Init_BuiltInFunctionReturningAValue",
            """
            class A:
                __init__ = len
            log = [0]
            a = A([1, 2])
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'int' on line 4");

        yield return Case(
            "Init_BuiltInFunctionWithTooManyArguments",
            """
            class A:
                __init__ = len
            log = [0]
            a = A([1, 2], 3)
            """,
            "[0]",
            "TypeError: len() takes exactly one argument (2 given) on line 4");

        yield return Case(
            "Init_BuiltInMethodReturningNone",
            """
            store = []
            class A:
                __init__ = store.append
            log = [0]
            a = A(7)
            b = A(8)
            log = [store, type(a) == A, a == b]
            """,
            "[[7, 8], True, False]",
            "");

        yield return Case(
            "Init_BuiltInMethodWithTooFewArguments",
            """
            store = []
            class A:
                __init__ = store.append
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: list.append() takes exactly one argument (0 given) on line 5");

        yield return Case(
            "Init_BuiltInMethodReturningAValue",
            """
            store = [3]
            class A:
                __init__ = store.pop
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'int' on line 5");

        yield return Case(
            "Init_BuiltInTypeList",
            """
            class A:
                __init__ = list
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'list' on line 4");

        yield return Case(
            "Init_BuiltInTypeInt",
            """
            class A:
                __init__ = int
            log = [0]
            a = A('12')
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'int' on line 4");

        yield return Case(
            "Init_BuiltInTypeThatRaises",
            """
            class A:
                __init__ = int
            log = [0]
            a = A('zz')
            """,
            "[0]",
            "ValueError: invalid literal for int() with base 10: 'zz' on line 4");

        yield return Case(
            "Init_BuiltInTypeStr",
            """
            class A:
                __init__ = str
            log = [0]
            a = A(1)
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'str' on line 4");

        yield return Case(
            "Init_BuiltInTypeBool",
            """
            class A:
                __init__ = bool
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'bool' on line 4");

        yield return Case(
            "Init_BuiltInTypeType",
            """
            class A:
                __init__ = type
            log = [0]
            a = A(1)
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'type' on line 4");

        yield return Case(
            "Init_Class",
            """
            class B:
                pass
            class A:
                __init__ = B
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'B' on line 6");

        yield return Case(
            "Init_ClassThatTakesNoArguments",
            """
            class B:
                pass
            class A:
                __init__ = B
            log = [0]
            a = A(1)
            """,
            "[0]",
            "TypeError: B() takes no arguments on line 6");

        yield return Case(
            "Init_ClassWithItsOwnInit",
            """
            class B:
                def __init__(self, x):
                    log.append(x)
            class A:
                __init__ = B
            log = [0]
            a = A(1)
            """,
            "[0, 1]",
            "TypeError: __init__() should return None, not 'B' on line 7");

        yield return Case(
            "Init_ClassWhoseInitReturnsAValue",
            """
            class B:
                def __init__(self, x):
                    return 5
            class A:
                __init__ = B
            log = [0]
            a = A(1)
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'int' on line 7");

        yield return Case(
            "Init_ClassWhoseInitRaises",
            """
            class B:
                def __init__(self, x):
                    return undefined_name
            class A:
                __init__ = B
            log = [0]
            a = A(1)
            """,
            "[0]",
            "NameError: name 'undefined_name' is not defined on line 3");

        yield return Case(
            "Init_ClassWhoseInitIsAClassWithAnInit",
            """
            class C:
                def __init__(self, x):
                    log.append(x)
            class B:
                __init__ = C
            class A:
                __init__ = B
            log = [0]
            a = A(1)
            """,
            "[0, 1]",
            "TypeError: __init__() should return None, not 'C' on line 9");

        yield return Case(
            "Init_ClassWhoseInitIsAClass",
            """
            class C:
                pass
            class B:
                __init__ = C
            class A:
                __init__ = B
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'C' on line 8");

        yield return Case(
            "Init_ClassWhoseInitIsAClassWithAnIntAsInit",
            """
            class C:
                __init__ = 5
            class B:
                __init__ = C
            class A:
                __init__ = B
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: 'int' object is not callable on line 8");

        yield return Case(
            "Init_ClassWhoseInitIsAClassWithABuiltInAsInit",
            """
            class C:
                __init__ = len
            class B:
                __init__ = C
            class A:
                __init__ = B
            log = [0]
            a = A([1])
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'int' on line 8");

        yield return Case(
            "Init_ClassWhoseInitIsAClassWithPrintAsInit",
            """
            class C:
                __init__ = print
            class B:
                __init__ = C
            class A:
                __init__ = B
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'C' on line 8");

        yield return Case(
            "Init_Print",
            """
            class A:
                __init__ = print
            log = [0]
            a = A()
            log = [type(a) == A]
            """,
            "[True]",
            "");

        yield return Case(
            "Init_IntAssignedToTheClassLater",
            """
            class A:
                def __init__(self):
                    self.v = 1
            log = [0]
            A.__init__ = 5
            a = A()
            """,
            "[0]",
            "TypeError: 'int' object is not callable on line 6");

        yield return Case(
            "Init_Dict",
            """
            class A:
                __init__ = {}
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: 'dict' object is not callable on line 4");

        yield return Case(
            "Init_Float",
            """
            class A:
                __init__ = 2.5
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: 'float' object is not callable on line 4");

        yield return Case(
            "Init_Bool",
            """
            class A:
                __init__ = True
            log = [0]
            a = A()
            """,
            "[0]",
            "TypeError: 'bool' object is not callable on line 4");

        yield return Case(
            "Init_BuiltInTypeRange",
            """
            class A:
                __init__ = range
            log = [0]
            a = A(3)
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'range' on line 4");

        yield return Case(
            "Init_BuiltInFunctionReturningAnIterator",
            """
            class A:
                __init__ = iter
            log = [0]
            a = A([1])
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'list_iterator' on line 4");

        yield return Case(
            "Init_SetMethodReturningNone",
            """
            class A:
                __init__ = {1}.add
            log = [0]
            a = A(2)
            log.append(type(a) == A)
            """,
            "[0, True]",
            "");

        yield return Case(
            "Init_DictMethodReturningNone",
            """
            class A:
                __init__ = {1: 2}.get
            log = [0]
            a = A(5)
            log.append(type(a) == A)
            """,
            "[0, True]",
            "");

        yield return Case(
            "Init_DictMethodReturningAValue",
            """
            class A:
                __init__ = {1: 2}.get
            log = [0]
            a = A(1)
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'int' on line 4");

        yield return Case(
            "Init_ClassCalledInAFunction",
            """
            class B:
                def __init__(self):
                    log.append('b')
            class A:
                __init__ = B
            log = [0]
            def f():
                return A()
            f()
            """,
            "[0, 'b']",
            "TypeError: __init__() should return None, not 'B' on line 8");

        yield return Case(
            "Init_IntCalledOnASecondLine",
            """
            class A:
                __init__ = 5
            log = [0]
            def f():
                x = 1
                return A(
                    1)
            f()
            """,
            "[0]",
            "TypeError: 'int' object is not callable on line 6");

        yield return Case(
            "Init_BuiltInFunctionAbs",
            """
            class A:
                __init__ = abs
            log = [0]
            a = A(-1)
            """,
            "[0]",
            "TypeError: __init__() should return None, not 'int' on line 4");

        yield return Case(
            "Init_BuiltInFunctionThatRaises",
            """
            class A:
                __init__ = len
            log = [0]
            a = A(5)
            """,
            "[0]",
            "TypeError: object of type 'int' has no len() on line 4");
    }

    #endregion

    #region type(), __class__ and __name__

    static IEnumerable<TestCaseData> TypeCases()
    {
        yield return Case(
            "Type_OfValues",
            """
            log = [type(1) is int, type(2 ** 70) is int, type('a') is str, type(1.0) is float, type(True) is bool, type([]) is list, type({}) is dict, type({1}) is set, type(frozenset()) is frozenset, type(range(1)) is range]
            """,
            "[True, True, True, True, True, True, True, True, True, True]",
            "");

        yield return Case(
            "Type_OfTypes",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            log = [type(int) is type, type(type) is type, type(A) is type, type(type(None)) is type, type(type(f)) is type]
            """,
            "[True, True, True, True, True]",
            "");

        yield return Case(
            "Type_OfInstanceIsItsClass",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            log = [type(a) is A, type(a) is B, type(A()) is type(a), type(a)().m()]
            """,
            "[True, False, True, 1]",
            "");

        yield return Case(
            "Type_Names",
            """
            d = {1: 2}
            log = [type(1).__name__, type(2 ** 70).__name__, type(1.5).__name__, type('').__name__, type(True).__name__, type(None).__name__, type([]).__name__, type({}).__name__, type(set()).__name__, type(frozenset()).__name__, type(range(1)).__name__, type(d.keys()).__name__, type(d.values()).__name__, type(len).__name__, type([].append).__name__, type(int).__name__, type(type).__name__]
            """,
            "['int', 'int', 'float', 'str', 'bool', 'NoneType', 'list', 'dict', 'set', 'frozenset', 'range', 'dict_keys', 'dict_values', 'builtin_function_or_method', 'builtin_function_or_method', 'type', 'type']",
            "");

        yield return Case(
            "Type_NamesOfFunctions",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            log = [type(f).__name__, type(a.m).__name__, type(A.m).__name__, type(A).__name__, type(a).__name__]
            """,
            "['function', 'method', 'function', 'type', 'A']",
            "");

        yield return Case(
            "Type_NamesOfIterators",
            """
            d = {1: 2}
            log = [type(iter([])).__name__, type(iter(range(3))).__name__, type(iter(d)).__name__, type(iter({1})).__name__, type(iter(frozenset())).__name__, type(iter('a')).__name__, type(reversed([1])).__name__, type(reversed(range(3))).__name__, type(reversed(d)).__name__, type(iter(d.keys())).__name__, type(iter(d.values())).__name__, type(reversed('ab')).__name__, type(reversed(d.keys())).__name__, type(reversed(d.values())).__name__]
            """,
            "['list_iterator', 'range_iterator', 'dict_keyiterator', 'set_iterator', 'set_iterator', 'str_ascii_iterator', 'list_reverseiterator', 'range_iterator', 'dict_reversekeyiterator', 'dict_keyiterator', 'dict_valueiterator', 'reversed', 'dict_reversekeyiterator', 'dict_reversevalueiterator']",
            "");

        yield return Case(
            "Type_Reprs",
            """
            log = [str(type(1)), str(type(None)), str(type(len)), str(type(iter([]))), str(type), str(type(type)), str(int), str(type({}.keys()))]
            """,
            "[\"<class 'int'>\", \"<class 'NoneType'>\", \"<class 'builtin_function_or_method'>\", \"<class 'list_iterator'>\", \"<class 'type'>\", \"<class 'type'>\", \"<class 'int'>\", \"<class 'dict_keys'>\"]",
            "");

        yield return Case(
            "Type_ReprsOfFunctionTypes",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            log = [str(type(f)), str(type(a.m)), str(type([].append))]
            """,
            "[\"<class 'function'>\", \"<class 'method'>\", \"<class 'builtin_function_or_method'>\"]",
            "");

        yield return Case(
            "Type_SameObjectEachTime",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            log = [type(None) is type(None), type(f) is type(A.m), type(a.m) is type(f), type(a.m) is type(A().m), type(len) is type([].append), type(iter([])) is type(iter([1])), type(iter([])) is type(iter({})), type(reversed('a')) is reversed]
            """,
            "[True, True, False, True, True, True, False, True]",
            "");

        yield return Case(
            "Type_Equality",
            """
            log = [type(1) == int, type(1) != str, type(1) == type(2), type([]) == type({}), type(None) == type(None), int == int, int != float]
            """,
            "[True, True, True, False, True, True, True]",
            "");

        yield return Case(
            "Type_CallResultOfType",
            """
            log = [type(1)(5.9), type('a')(5), type([])('ab'), type(1.5)(2), type(True)(0), type({})(), type({1})([1, 1])]
            """,
            "[5, '5', ['a', 'b'], 2.0, False, {}, {1}]",
            "");

        yield return Case(
            "Type_NoArguments",
            """
            type()
            """,
            "",
            "TypeError: type() takes 1 or 3 arguments on line 1");

        yield return Case(
            "Type_TwoArguments",
            """
            type(1, 2)
            """,
            "",
            "TypeError: type() takes 1 or 3 arguments on line 1");

        yield return Case(
            "Type_FourArguments",
            """
            type(1, 2, 3, 4)
            """,
            "",
            "TypeError: type() takes 1 or 3 arguments on line 1");

        yield return Case(
            "Type_NoneTypeCall",
            """
            log = [type(None)()]
            """,
            "[None]",
            "");

        yield return Case(
            "Type_NoneTypeCallWithArgument",
            """
            type(None)(1)
            """,
            "",
            "TypeError: NoneType takes no arguments on line 1");

        yield return Case(
            "Type_CannotCreateBuiltInFunction",
            """
            type(len)()
            """,
            "",
            "TypeError: cannot create 'builtin_function_or_method' instances on line 1");

        yield return Case(
            "Type_CannotCreateIterator",
            """
            type(iter([]))()
            """,
            "",
            "TypeError: cannot create 'list_iterator' instances on line 1");

        yield return Case(
            "Type_CannotCreateDictKeys",
            """
            type({}.keys())(1)
            """,
            "",
            "TypeError: cannot create 'dict_keys' instances on line 1");

        yield return Case(
            "Type_CannotCreateDictValues",
            """
            type({}.values())()
            """,
            "",
            "TypeError: cannot create 'dict_values' instances on line 1");

        yield return Case(
            "Type_NameCanBeAssigned",
            """
            type = 5
            log = [type]
            """,
            "[5]",
            "");

        yield return Case(
            "Type_NameAsParameter",
            """
            def g(type):
                return type
            log = [g(3), type(g(3)) is int]
            """,
            "[3, True]",
            "");

        yield return Case(
            "Type_NameAsClassVariable",
            """
            class A:
                type = 'local'
                v = type
            log = [A.v, type(A.v) is str]
            """,
            "['local', True]",
            "");

        yield return Case(
            "Class_Attribute",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            log = [a.__class__ is A, A.__class__ is type, (1).__class__ is int, 'x'.__class__ is str, None.__class__ is type(None), [].__class__ is list, {}.__class__ is dict, f.__class__ is type(f), len.__class__ is type(len), int.__class__ is type, type.__class__ is type, a.m.__class__ is type(a.m), (1.5).__class__ is float, True.__class__ is bool]
            """,
            "[True, True, True, True, True, True, True, True, True, True, True, True, True, True]",
            "");

        yield return Case(
            "Class_AttributeOfContainersAndIterators",
            """
            d = {1: 2}
            log = [{1}.__class__ is set, frozenset().__class__ is frozenset, range(2).__class__ is range, d.keys().__class__ is type(d.keys()), d.values().__class__ is type(d.values()), iter([]).__class__ is type(iter([])), [].append.__class__ is type(len)]
            """,
            "[True, True, True, True, True, True, True]",
            "");

        yield return Case(
            "Class_AttributeChain",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            a.x = 1
            log = [a.__class__.__name__, type(a).__name__, a.__class__.__class__.__name__, a.__class__.__class__.__class__ is type]
            """,
            "['A', 'A', 'type', True]",
            "");

        yield return Case(
            "Class_AssignMakesInstanceOfOtherClass",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            a.__class__ = B
            log = [type(a) is B, a.__class__ is B]
            a.m()
            """,
            "[True, True]",
            "AttributeError: 'B' object has no attribute 'm' on line 11");

        yield return Case(
            "Class_AssignKeepsFields",
            """
            class A:
                def who(self):
                    return 'A' + str(self.v)
            class B:
                def who(self):
                    return 'B' + str(self.v)
            a = A()
            a.v = 1
            log = [a.who()]
            a.__class__ = B
            log.append(a.who())
            """,
            "['A1', 'B1']",
            "");

        yield return Case(
            "Class_AssignNotAClass",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            a.__class__ = 5
            """,
            "",
            "TypeError: __class__ must be set to a class, not 'int' object on line 9");

        yield return Case(
            "Class_AssignNone",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            a.__class__ = None
            """,
            "",
            "TypeError: __class__ must be set to a class, not 'NoneType' object on line 9");

        yield return Case(
            "Class_AssignBuiltInType",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            a.__class__ = int
            """,
            "",
            "TypeError: __class__ assignment only supported for mutable types or ModuleType subclasses on line 9");

        yield return Case(
            "Class_AssignOnClass",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            A.__class__ = B
            """,
            "",
            "TypeError: __class__ assignment only supported for mutable types or ModuleType subclasses on line 9");

        yield return Case(
            "Class_AssignOnList",
            """
            x = [1]
            x.__class__ = list
            """,
            "",
            "TypeError: __class__ assignment only supported for mutable types or ModuleType subclasses on line 2");

        yield return Case(
            "Class_AssignOnInt",
            """
            x = 1
            x.__class__ = int
            """,
            "",
            "TypeError: __class__ assignment only supported for mutable types or ModuleType subclasses on line 2");

        yield return Case(
            "Class_AssignOnIntNotAClass",
            """
            x = 1
            x.__class__ = 5
            """,
            "",
            "TypeError: __class__ must be set to a class, not 'int' object on line 2");

        yield return Case(
            "Class_OwnAttributeCalledClass",
            """
            class C:
                __class__ = 5
                __name__ = 'nn'
            c = C()
            log = [c.__class__, type(c) is C, C.__name__, c.__name__, C.__class__ is type]
            """,
            "[5, True, 'C', 'nn', True]",
            "");

        yield return Case(
            "Class_OwnAttributeCalledClassIsAssignable",
            """
            class C:
                __class__ = 5
            c = C()
            c.__class__ = 7
            log = [c.__class__, type(c) is C, C().__class__]
            """,
            "[7, True, 5]",
            "");

        yield return Case(
            "Name_OfClass",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            log = [A.__name__, A.__qualname__, B.__name__]
            """,
            "['A', 'A', 'B']",
            "");

        yield return Case(
            "Name_NotOnInstance",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            a.__name__
            """,
            "",
            "AttributeError: 'A' object has no attribute '__name__' on line 9");

        yield return Case(
            "Name_QualnameNotOnInstance",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            a.__qualname__
            """,
            "",
            "AttributeError: 'A' object has no attribute '__qualname__' on line 9");

        yield return Case(
            "Name_Assign",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            A.__name__ = 'Z'
            log = [A.__name__, A.__qualname__, type(a).__name__]
            a.missing
            """,
            "['Z', 'A', 'Z']",
            "AttributeError: 'Z' object has no attribute 'missing' on line 11");

        yield return Case(
            "Name_AssignQualname",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            A.__qualname__ = 'Q.Z'
            log = [A.__name__, A.__qualname__]
            """,
            "['A', 'Q.Z']",
            "");

        yield return Case(
            "Name_AssignNotStr",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            A.__name__ = 5
            """,
            "",
            "TypeError: can only assign string to A.__name__, not 'int' on line 9");

        yield return Case(
            "Name_AssignQualnameNotStr",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            A.__qualname__ = [1]
            """,
            "",
            "TypeError: can only assign string to A.__qualname__, not 'list' on line 9");

        yield return Case(
            "Name_AssignNotStrUsesCurrentName",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            A.__name__ = 'Z'
            A.__name__ = None
            """,
            "",
            "TypeError: can only assign string to Z.__name__, not 'NoneType' on line 10");

        yield return Case(
            "Name_AssignNullCharacter",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            A.__name__ = 'a\0b'
            """,
            "",
            "ValueError: type name must not contain null characters on line 9");

        yield return Case(
            "Name_AssignThroughInstanceClass",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            a.__class__.__name__ = 'R'
            log = [A.__name__]
            """,
            "['R']",
            "");

        yield return Case(
            "Name_SameNameDifferentClasses",
            """
            class A:
                def m(self):
                    return 1
            class B:
                pass
            a = A()
            def f():
                pass
            B.__name__ = 'A'
            log = [A is B, A == B, A != B, type(a) is B]
            """,
            "[False, False, True, False]",
            "");

        yield return Case(
            "Name_OfBuiltInTypes",
            """
            log = [int.__name__, int.__qualname__, int.__module__, type(None).__name__, type(None).__module__, type.__name__, type.__qualname__, list.__name__, type(iter([])).__qualname__]
            """,
            "['int', 'int', 'builtins', 'NoneType', 'builtins', 'type', 'type', 'list', 'list_iterator']",
            "");

        yield return Case(
            "Name_BuiltInTypeIsImmutable",
            """
            int.__name__ = 'x'
            """,
            "",
            "TypeError: cannot set '__name__' attribute of immutable type 'int' on line 1");

        yield return Case(
            "Name_BuiltInTypeAttributeIsImmutable",
            """
            list.x = 1
            """,
            "",
            "TypeError: cannot set 'x' attribute of immutable type 'list' on line 1");

        yield return Case(
            "Name_UnnamedTypeIsImmutable",
            """
            type(None).x = 1
            """,
            "",
            "TypeError: cannot set 'x' attribute of immutable type 'NoneType' on line 1");

    }

    #endregion

    #region __module__, __qualname__ and __doc__ declared global or nonlocal, or read from an enclosing function

    static IEnumerable<TestCaseData> ImplicitNameCases()
    {
        yield return Case(
            "Implicit_GlobalQualname",
            """
            class A:
                global __qualname__
                x = 1
            log = [__qualname__, A.__qualname__]
            """,
            "['A', 'A']",
            "");

        yield return Case(
            "Implicit_GlobalQualnameInFunction",
            """
            def f():
                class A:
                    global __qualname__
                return A.__qualname__
            log = [f(), __qualname__]
            """,
            "['A', 'f.<locals>.A']",
            "");

        yield return Case(
            "Implicit_GlobalQualnameAssigned",
            """
            class A:
                global __qualname__
                __qualname__ = 'G'
            log = [__qualname__, A.__qualname__]
            """,
            "['G', 'A']",
            "");

        yield return Case(
            "Implicit_GlobalModule",
            """
            class A:
                global __module__
                x = 1
            log = [__module__, A.__module__]
            """,
            "['__main__', '__main__']",
            "");

        yield return Case(
            "Implicit_GlobalDoc",
            """
            class A:
                'doc'
                global __doc__
            log = [A.__doc__, __doc__]
            """,
            "[None, 'doc']",
            "");

        yield return Case(
            "Implicit_GlobalName",
            """
            class A:
                global __name__
                y = __name__
            log = [A.y, A.__module__]
            """,
            "['__main__', '__main__']",
            "");

        yield return Case(
            "Implicit_NonlocalQualname",
            """
            def f():
                __qualname__ = 'outer'
                class A:
                    nonlocal __qualname__
                return [__qualname__, A.__qualname__]
            log = f()
            """,
            "['f.<locals>.A', 'A']",
            "");

        yield return Case(
            "Implicit_NonlocalModule",
            """
            def f():
                __module__ = 'outer'
                class A:
                    nonlocal __module__
                return [__module__, A.__module__]
            log = f()
            """,
            "['__main__', '__main__']",
            "");

        yield return Case(
            "Implicit_NonlocalDoc",
            """
            def f():
                __doc__ = 'outer'
                class A:
                    'inner'
                    nonlocal __doc__
                return [__doc__, A.__doc__]
            log = f()
            """,
            "['inner', None]",
            "");

        yield return Case(
            "Implicit_NonlocalName",
            """
            def f():
                __name__ = 'weird'
                class A:
                    nonlocal __name__
                return [A.__module__]
            log = f()
            """,
            "['weird']",
            "");

        yield return Case(
            "Implicit_FreeQualname",
            """
            def f():
                __qualname__ = 'outer'
                class A:
                    seen = __qualname__
                return [__qualname__, A.__qualname__, A.seen]
            log = f()
            """,
            "['f.<locals>.A', 'A', 'f.<locals>.A']",
            "");

        yield return Case(
            "Implicit_FreeModule",
            """
            def f():
                __module__ = 'outer'
                class A:
                    seen = __module__
                return [__module__, A.__module__, A.seen]
            log = f()
            """,
            "['__main__', '__main__', '__main__']",
            "");

        yield return Case(
            "Implicit_FreeName",
            """
            def f():
                __name__ = 'weird'
                class A:
                    seen = __name__
                return [A.__module__, A.seen]
            log = f()
            """,
            "['weird', 'weird']",
            "");

        yield return Case(
            "Implicit_FreeDoc",
            """
            def f():
                __doc__ = 'outer'
                class A:
                    'inner'
                    seen = __doc__
                return [__doc__, A.__doc__, A.seen]
            log = f()
            """,
            "['inner', None, 'inner']",
            "");

        yield return Case(
            "Implicit_EnclosingNotRead",
            """
            def f():
                __qualname__ = 'outer'
                __module__ = 'om'
                __name__ = 'on'
                class A:
                    x = 1
                return [__qualname__, A.__qualname__, __module__, A.__module__]
            log = f()
            """,
            "['outer', 'f.<locals>.A', 'om', '__main__']",
            "");

        yield return Case(
            "Implicit_EnclosingBoundInBody",
            """
            def f():
                __qualname__ = 'outer'
                class A:
                    seen = __qualname__
                    __qualname__ = 'mine'
                return [__qualname__, A.__qualname__, A.seen]
            log = f()
            """,
            "['outer', 'mine', 'f.<locals>.A']",
            "");

        yield return Case(
            "Implicit_NestedClassFree",
            """
            def f():
                __qualname__ = 'outer'
                class A:
                    class B:
                        seen = __qualname__
                return [__qualname__, A.__qualname__, A.B.__qualname__, A.B.seen]
            log = f()
            """,
            "['f.<locals>.A.B', 'A', 'B', 'f.<locals>.A.B']",
            "");

        yield return Case(
            "Implicit_MethodReadsDunder",
            """
            def f():
                __qualname__ = 'outer'
                class A:
                    def m(self):
                        return __qualname__
                return [__qualname__, A.__qualname__, A().m()]
            log = f()
            """,
            "['f.<locals>.A', 'A', 'f.<locals>.A']",
            "");

        yield return Case(
            "Implicit_NestedFunctionInMethod",
            """
            def f():
                __module__ = 'outer'
                class A:
                    def m(self):
                        def g():
                            return __module__
                        return g()
                return [__module__, A.__module__, A().m()]
            log = f()
            """,
            "['__main__', '__main__', '__main__']",
            "");

        yield return Case(
            "Implicit_NestedNonlocalInMethod",
            """
            def f():
                __qualname__ = 'outer'
                class A:
                    def m(self):
                        nonlocal __qualname__
                        __qualname__ = 'set by m'
                r = [__qualname__, A.__qualname__]
                A().m()
                return r + [__qualname__]
            log = f()
            """,
            "['f.<locals>.A', 'A', 'set by m']",
            "");

        yield return Case(
            "Implicit_MethodBindsOwn",
            """
            def f():
                __qualname__ = 'outer'
                class A:
                    def m(self):
                        __qualname__ = 'local'
                        return __qualname__
                return [__qualname__, A.__qualname__, A().m()]
            log = f()
            """,
            "['outer', 'f.<locals>.A', 'local']",
            "");

        yield return Case(
            "Implicit_MethodParameter",
            """
            def f():
                __qualname__ = 'outer'
                class A:
                    def m(self, __qualname__):
                        return __qualname__
                return [__qualname__, A.__qualname__, A().m(1)]
            log = f()
            """,
            "['outer', 'f.<locals>.A', 1]",
            "");

        yield return Case(
            "Implicit_MethodDeclaresGlobal",
            """
            def f():
                __qualname__ = 'outer'
                class A:
                    def m(self):
                        global __qualname__
                        __qualname__ = 'g'
                return [__qualname__, A.__qualname__]
            log = f()
            """,
            "['outer', 'f.<locals>.A']",
            "");

        yield return Case(
            "Implicit_NestedClassBindsMethodReads",
            """
            def f():
                __qualname__ = 'outer'
                class A:
                    class B:
                        __qualname__ = 'bq'
                        def m(self):
                            return __qualname__
                return [__qualname__, A.__qualname__, A.B.__qualname__, A.B().m()]
            log = f()
            """,
            "['f.<locals>.A', 'A', 'bq', 'f.<locals>.A']",
            "");

        yield return Case(
            "Implicit_ClassGlobalMethodReads",
            """
            __qualname__ = 'g'
            def f():
                __qualname__ = 'outer'
                class A:
                    global __qualname__
                    def m(self):
                        return __qualname__
                return [__qualname__, A.__qualname__, A().m()]
            log = [f(), __qualname__]
            """,
            "[['outer', 'A', 'outer'], 'f.<locals>.A']",
            "");

        yield return Case(
            "Implicit_DocFreeInMethod",
            """
            def f():
                __doc__ = 'outer'
                class A:
                    'inner'
                    def m(self):
                        return __doc__
                return [__doc__, A.__doc__, A().m()]
            log = f()
            """,
            "['inner', None, 'inner']",
            "");

        yield return Case(
            "Implicit_NameFreeInMethod",
            """
            def f():
                __name__ = 'weird'
                class A:
                    def m(self):
                        return __name__
                return [A.__module__, A().m()]
            log = f()
            """,
            "['weird', 'weird']",
            "");

        yield return Case(
            "Implicit_TwoFunctionsOut",
            """
            def f():
                __qualname__ = 'outer'
                def g():
                    class A:
                        def m(self):
                            return __qualname__
                    return [A.__qualname__, A().m()]
                return [g(), __qualname__]
            log = f()
            """,
            "[['A', 'f.<locals>.g.<locals>.A'], 'f.<locals>.g.<locals>.A']",
            "");

        yield return Case(
            "Implicit_EnclosingParameter",
            """
            def f(__module__):
                class A:
                    seen = __module__
                return [__module__, A.__module__, A.seen]
            log = f('p')
            """,
            "['__main__', '__main__', '__main__']",
            "");

    }

    #endregion

    #region __module__, __qualname__ and __doc__ of a body that sends none of them elsewhere

    // The VM gives such a body its names without running instructions for them, and looks for a
    // __qualname__ or a __doc__ of the body's own only where its code names one.
    static IEnumerable<TestCaseData> PlainBodyNameCases()
    {
        yield return Case(
            "PlainBody_BodyReadsQualnameAndModule",
            """
            class A:
                x = __qualname__
                y = __module__
            log = [A.x, A.y, A.__qualname__, A.__module__, A.__doc__]
            """,
            "['A', '__main__', 'A', '__main__', None]",
            "");

        yield return Case(
            "PlainBody_QualnameAssigned",
            """
            class A:
                __qualname__ = 'Zed'
            log = [A.__name__, A.__qualname__]
            """,
            "['A', 'Zed']",
            "");

        yield return Case(
            "PlainBody_QualnameAugmented",
            """
            class A:
                __qualname__ += '.more'
            log = [A.__name__, A.__qualname__]
            """,
            "['A', 'A.more']",
            "");

        yield return Case(
            "PlainBody_QualnameNotAStringAfterOtherStatements",
            """
            log = []
            class A:
                x = 1
                log.append(x)
                __qualname__ = None
            """,
            "[1]",
            "TypeError: type __qualname__ must be a str, not NoneType on line 2");

        yield return Case(
            "PlainBody_DocAssignedWithoutADocstring",
            """
            class A:
                __doc__ = 'later'
            log = [A.__doc__]
            """,
            "['later']",
            "");

        yield return Case(
            "PlainBody_DocAssignedAfterADocstring",
            """
            class A:
                'first'
                __doc__ = 'later'
            log = [A.__doc__]
            """,
            "['later']",
            "");

        yield return Case(
            "PlainBody_DocstringReadThenSetToNone",
            """
            class A:
                'first'
                x = __doc__
                __doc__ = None
            log = [A.x, A.__doc__]
            """,
            "['first', None]",
            "");

        yield return Case(
            "PlainBody_DocAssignmentThatNeverRuns",
            """
            class A:
                if 0:
                    __doc__ = 'never'
            log = [A.__doc__]
            """,
            "[None]",
            "");

        yield return Case(
            "PlainBody_OnlyAttributesNamedLikeImplicitNames",
            """
            class Other:
                pass
            class A:
                z = Other.__qualname__
                w = Other.__doc__
            log = [A.z, A.w, A.__doc__, A.__qualname__]
            """,
            "['Other', None, None, 'A']",
            "");

        yield return Case(
            "PlainBody_ModuleAssigned",
            """
            class A:
                x = __module__
                __module__ = 7
            log = [A.x, A.__module__]
            """,
            "['__main__', 7]",
            "");

        yield return Case(
            "PlainBody_NameAssignedInBody",
            """
            class A:
                x = __name__
                __name__ = 'inner'
                y = __name__
            log = [A.x, A.y, A.__name__, A.__module__]
            """,
            "['__main__', 'inner', 'A', '__main__']",
            "");

        yield return Case(
            "PlainBody_ModuleNameReassignedBeforeTheClass",
            """
            __name__ = 'renamed'
            class A:
                pass
            log = [A.__module__, __name__]
            """,
            "['renamed', 'renamed']",
            "");

        yield return Case(
            "PlainBody_ClassInALoopSetsItsQualnameOnce",
            """
            log = []
            for i in range(3):
                class A:
                    n = i
                    if i == 1:
                        __qualname__ = 'One'
                log.append([A.n, A.__qualname__, A.__doc__])
            """,
            "[[0, 'A', None], [1, 'One', None], [2, 'A', None]]",
            "");

        yield return Case(
            "PlainBody_ClassInNestedLoopsWithContinueAndBreak",
            """
            log = []
            for i in [1, 2]:
                for j in [3, 4, 5]:
                    class A:
                        v = i * j
                    log.append(A.v)
                    if j == 3:
                        continue
                    break
            """,
            "[3, 4, 6, 8]",
            "");

        yield return Case(
            "PlainBody_NestedClassesReadTheirQualnames",
            """
            def f():
                class B:
                    'bdoc'
                    class C:
                        x = __qualname__
                    y = __qualname__
                return B
            B = f()
            log = [B.__qualname__, B.C.__qualname__, B.C.x, B.y, B.__doc__, B.C.__doc__, B.C.__module__]
            """,
            "['f.<locals>.B', 'f.<locals>.B.C', 'f.<locals>.B.C', 'f.<locals>.B', 'bdoc', None, '__main__']",
            "");

        yield return Case(
            "PlainBody_RecursiveFunctionMakesAClassPerCall",
            """
            def f(n):
                class A:
                    depth = n
                    if n > 0:
                        inner = f(n - 1)
                return A
            A = f(3)
            log = [A.depth, A.inner.inner.depth, A.inner.__qualname__]
            """,
            "[3, 1, 'f.<locals>.A']",
            "");

        yield return Case(
            "PlainBody_ClassBodyFailsInsideALoop",
            """
            log = []
            for i in range(3):
                class A:
                    log.append(i)
                    if i == 1:
                        x = missing
            """,
            "[0, 1]",
            "NameError: name 'missing' is not defined on line 6");
    }

    #endregion
}
