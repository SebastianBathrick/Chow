using Chow;
using Chow.Interpreter.Exceptions;

namespace Chow.Tests;

/// <summary>
/// Invalid <c>global</c> and <c>nonlocal</c> declarations in modules, functions and class bodies:
/// the message, its line, which error is reported when a program has several, and how a private
/// name is spelled. Each expected message is what CPython 3.11 gives when it compiles the same text.
/// An empty one means CPython compiles the program.
/// </summary>
[TestFixture]
public class DeclarationErrorTests
{
    [TestCaseSource(nameof(SingleErrorCases))]
    [TestCaseSource(nameof(SeveralErrorCases))]
    [TestCaseSource(nameof(PrecedenceCases))]
    public void Compile_Declarations_MatchesPython(string program, string expectedError)
    {
        var error = "";

        try
        {
            ChowEngine.Compile(program);
        }
        catch (ChowException ex)
        {
            Assert.That(ex, Is.InstanceOf<CompileException>());
            error = ex.Message;
        }

        Assert.That(error, Is.EqualTo(expectedError));
    }

    static TestCaseData Case(string name, string program, string expectedError)
    {
        return new TestCaseData(program, expectedError).SetArgDisplayNames(name);
    }

    #region One invalid declaration

    static IEnumerable<TestCaseData> SingleErrorCases()
    {
        yield return Case(
            "Function_ParameterAndGlobal",
            """
            def f(x):
                global x
            """,
            "SyntaxError: name 'x' is parameter and global on line 2");

        yield return Case(
            "Function_NonlocalAndGlobal",
            """
            def o():
                x = 1
                def f():
                    nonlocal x
                    global x
            """,
            "SyntaxError: name 'x' is nonlocal and global on line 4");

        yield return Case(
            "Function_GlobalAndNonlocal",
            """
            def o():
                x = 1
                def f():
                    global x
                    nonlocal x
            """,
            "SyntaxError: name 'x' is nonlocal and global on line 4");

        yield return Case(
            "Module_Nonlocal",
            """
            x = 1
            nonlocal x
            """,
            "SyntaxError: name 'x' is assigned to before nonlocal declaration on line 2");

        yield return Case(
            "Function_ParameterAndNonlocal",
            """
            def o():
                x = 1
                def f(x):
                    nonlocal x
            """,
            "SyntaxError: name 'x' is parameter and nonlocal on line 4");

        yield return Case(
            "Function_AssignedBeforeNonlocal",
            """
            def o():
                x = 1
                def f():
                    x = 2
                    nonlocal x
            """,
            "SyntaxError: name 'x' is assigned to before nonlocal declaration on line 5");

        yield return Case(
            "Function_UsedBeforeNonlocal",
            """
            def o():
                x = 1
                def f():
                    y = x
                    nonlocal x
            """,
            "SyntaxError: name 'x' is used prior to nonlocal declaration on line 5");

        yield return Case(
            "Function_AssignedBeforeGlobal",
            """
            def f():
                x = 2
                global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 3");

        yield return Case(
            "Function_UsedBeforeGlobal",
            """
            def f():
                y = x
                global x
            """,
            "SyntaxError: name 'x' is used prior to global declaration on line 3");

        yield return Case(
            "Function_NonlocalWithNoBinding",
            """
            def f():
                nonlocal x
            """,
            "SyntaxError: no binding for nonlocal 'x' found on line 2");

        yield return Case(
            "Class_AssignedBeforeGlobal",
            """
            class A:
                x = 1
                global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 3");

        yield return Case(
            "Class_UsedBeforeGlobal",
            """
            class A:
                y = x
                global x
            """,
            "SyntaxError: name 'x' is used prior to global declaration on line 3");

        yield return Case(
            "Class_AugmentedBeforeGlobal",
            """
            class A:
                x += 1
                global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 3");

        yield return Case(
            "Class_NonlocalAtModuleLevel",
            """
            class A:
                nonlocal x
            """,
            "SyntaxError: no binding for nonlocal 'x' found on line 2");

        yield return Case(
            "Class_AssignedBeforeNonlocal",
            """
            def o():
                x = 1
                class A:
                    x = 2
                    nonlocal x
            """,
            "SyntaxError: name 'x' is assigned to before nonlocal declaration on line 5");

        yield return Case(
            "Class_UsedBeforeNonlocal",
            """
            def o():
                x = 1
                class A:
                    y = x
                    nonlocal x
            """,
            "SyntaxError: name 'x' is used prior to nonlocal declaration on line 5");

        yield return Case(
            "Class_GlobalAndNonlocal",
            """
            def o():
                x = 1
                class A:
                    global x
                    nonlocal x
            """,
            "SyntaxError: name 'x' is nonlocal and global on line 4");

        yield return Case(
            "Class_NonlocalAndGlobal",
            """
            def o():
                x = 1
                class A:
                    nonlocal x
                    global x
            """,
            "SyntaxError: name 'x' is nonlocal and global on line 4");

        yield return Case(
            "Class_MethodNonlocalOfClassVariable",
            """
            class A:
                x = 1
                def f(self):
                    nonlocal x
            """,
            "SyntaxError: no binding for nonlocal 'x' found on line 4");

        yield return Case(
            "Class_MethodNonlocalOfClassVariableInFunction",
            """
            def o():
                class A:
                    x = 1
                    def f(self):
                        nonlocal x
            """,
            "SyntaxError: no binding for nonlocal 'x' found on line 5");

        yield return Case(
            "Class_NestedClassNonlocalOfClassVariable",
            """
            class A:
                x = 1
                class B:
                    nonlocal x
            """,
            "SyntaxError: no binding for nonlocal 'x' found on line 4");

        yield return Case(
            "Class_MethodDefinedBeforeGlobal",
            """
            class A:
                def m(self):
                    pass
                global m
            """,
            "SyntaxError: name 'm' is assigned to before global declaration on line 4");

        yield return Case(
            "Class_NestedClassBeforeGlobal",
            """
            class A:
                class B:
                    pass
                global B
            """,
            "SyntaxError: name 'B' is assigned to before global declaration on line 4");

        yield return Case(
            "Class_ImportBeforeGlobalIsAllowed",
            """
            class A:
                import m
                global m
            """,
            "");

        yield return Case(
            "Class_ForTargetBeforeGlobal",
            """
            class A:
                for i in []:
                    pass
                global i
            """,
            "SyntaxError: name 'i' is assigned to before global declaration on line 4");

        yield return Case(
            "Class_PrivateNonlocalWithNoBinding",
            """
            def o():
                x = 1
                class A:
                    nonlocal __x
            """,
            "SyntaxError: no binding for nonlocal '_A__x' found on line 4");

        yield return Case(
            "Class_PrivateUsedBeforeGlobal",
            """
            class A:
                y = __x
                global __x
            """,
            "SyntaxError: name '__x' is used prior to global declaration on line 3");

        yield return Case(
            "Class_MethodParameterAndGlobal",
            """
            class A:
                def m(self, __p):
                    global __p
            """,
            "SyntaxError: name '__p' is parameter and global on line 3");

        yield return Case(
            "Class_NameReadBeforeGlobalDeclared",
            """
            class A:
                n = __name__
                global __name__
            """,
            "SyntaxError: name '__name__' is used prior to global declaration on line 3");

        yield return Case(
            "Class_ModuleDeclaredGlobalAfterUse",
            """
            class A:
                n = __module__
                global __module__
            """,
            "SyntaxError: name '__module__' is used prior to global declaration on line 3");
    }

    #endregion

    #region Repeated declarations and several errors in one program

    static IEnumerable<TestCaseData> SeveralErrorCases()
    {
        yield return Case(
            "Repeat_GlobalAssignGlobal",
            """
            def f():
                global x
                x = 1
                global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 4");

        yield return Case(
            "Repeat_GlobalUseGlobal",
            """
            def f():
                global x
                y = x
                global x
            """,
            "SyntaxError: name 'x' is used prior to global declaration on line 4");

        yield return Case(
            "Repeat_NonlocalAssignNonlocal",
            """
            def o():
                x = 0
                def f():
                    nonlocal x
                    x = 1
                    nonlocal x
            """,
            "SyntaxError: name 'x' is assigned to before nonlocal declaration on line 6");

        yield return Case(
            "Repeat_GlobalGlobal",
            """
            def f():
                global x
                global x
                x = 1
            """,
            "");

        yield return Case(
            "Repeat_ClassGlobalAssignGlobal",
            """
            class A:
                global x
                x = 1
                global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 4");

        yield return Case(
            "Repeat_ModuleGlobalAssignGlobal",
            """
            global x
            x = 1
            global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 3");

        yield return Case(
            "Module_AssignThenGlobal",
            """
            x = 1
            global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 2");

        yield return Case(
            "Module_UseThenGlobal",
            """
            y = x
            global x
            """,
            "SyntaxError: name 'x' is used prior to global declaration on line 2");

        yield return Case(
            "Module_NonlocalOnly",
            """
            nonlocal x
            """,
            "SyntaxError: nonlocal declaration not allowed at module level on line 1");

        yield return Case(
            "Module_UseThenNonlocal",
            """
            y = x
            nonlocal x
            """,
            "SyntaxError: name 'x' is used prior to nonlocal declaration on line 2");

        yield return Case(
            "Module_NonlocalAndGlobal",
            """
            nonlocal x
            global x
            """,
            "SyntaxError: name 'x' is nonlocal and global on line 1");

        yield return Case(
            "Module_GlobalAndNonlocal",
            """
            global x
            nonlocal x
            """,
            "SyntaxError: name 'x' is nonlocal and global on line 1");

        yield return Case(
            "Two_SameScopeNonlocalFirst",
            """
            def o():
                y = 0
                def f():
                    y = 1
                    x = 1
                    nonlocal y
                    global x
            """,
            "SyntaxError: name 'y' is assigned to before nonlocal declaration on line 6");

        yield return Case(
            "Two_SameScopeGlobalFirst",
            """
            def o():
                y = 0
                def f():
                    y = 1
                    x = 1
                    global x
                    nonlocal y
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 6");

        yield return Case(
            "Two_InnerFirstThenOuterPass1",
            """
            def o():
                def f():
                    x = 1
                    global x
                y = 1
                global y
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 4");

        yield return Case(
            "Two_OuterPass2ThenInnerPass1",
            """
            def o():
                nonlocal zz
                def f():
                    x = 1
                    global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 5");

        yield return Case(
            "Two_InnerPass1ThenOuterPass2",
            """
            def o():
                def f():
                    x = 1
                    global x
                nonlocal zz
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 4");

        yield return Case(
            "Two_OuterPass1LaterThanInnerPass2",
            """
            def o():
                def f():
                    nonlocal zz
                y = 1
                global y
            """,
            "SyntaxError: name 'y' is assigned to before global declaration on line 5");

        yield return Case(
            "Two_Pass2SameScope",
            """
            def o():
                def f():
                    nonlocal b
                    nonlocal a
                    global a
            """,
            "SyntaxError: no binding for nonlocal 'b' found on line 3");

        yield return Case(
            "Two_Pass2SameScopeOther",
            """
            def o():
                def f():
                    nonlocal a
                    global a
                    nonlocal b
            """,
            "SyntaxError: name 'a' is nonlocal and global on line 3");

        yield return Case(
            "Two_Pass2SameStatement",
            """
            def o():
                def f():
                    nonlocal a, b
            """,
            "SyntaxError: no binding for nonlocal 'a' found on line 3");

        yield return Case(
            "Two_Pass2OuterAndInner",
            """
            def o():
                def f():
                    nonlocal a
                nonlocal b
            """,
            "SyntaxError: no binding for nonlocal 'b' found on line 4");

        yield return Case(
            "Two_Pass2ModuleAndInner",
            """
            def o():
                nonlocal a
            nonlocal b
            """,
            "SyntaxError: nonlocal declaration not allowed at module level on line 3");

        yield return Case(
            "Two_Pass2InnerAndModule",
            """
            nonlocal b
            def o():
                nonlocal a
            """,
            "SyntaxError: nonlocal declaration not allowed at module level on line 1");

        yield return Case(
            "Two_ClassAndMethod",
            """
            class A:
                def m(self):
                    x = 1
                    global x
                y = 1
                global y
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 4");

        yield return Case(
            "Two_GlobalNamesOneStatement",
            """
            def f():
                a = 1
                b = 2
                global b, a
            """,
            "SyntaxError: name 'b' is assigned to before global declaration on line 4");

        yield return Case(
            "Param_GlobalThenNonlocal",
            """
            def o():
                def f(x):
                    global x
                    nonlocal x
            """,
            "SyntaxError: name 'x' is parameter and global on line 3");

        yield return Case(
            "Param_NonlocalThenGlobal",
            """
            def o():
                x = 0
                def f(x):
                    nonlocal x
                    global x
            """,
            "SyntaxError: name 'x' is parameter and nonlocal on line 4");

        yield return Case(
            "NonlocalAssignGlobal",
            """
            def o():
                x = 0
                def f():
                    nonlocal x
                    x = 1
                    global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 6");

        yield return Case(
            "GlobalAssignNonlocal",
            """
            def o():
                x = 0
                def f():
                    global x
                    x = 1
                    nonlocal x
            """,
            "SyntaxError: name 'x' is assigned to before nonlocal declaration on line 6");

        yield return Case(
            "GlobalUseNonlocal",
            """
            def o():
                x = 0
                def f():
                    global x
                    y = x
                    nonlocal x
            """,
            "SyntaxError: name 'x' is used prior to nonlocal declaration on line 6");

        yield return Case(
            "Import_ThenGlobalThenAssign",
            """
            def f():
                import m
                global m
                m = 1
                global m
            """,
            "SyntaxError: name 'm' is assigned to before global declaration on line 5");

        yield return Case(
            "Aug_GlobalAugGlobal",
            """
            def f():
                global x
                x += 1
                global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 4");

        yield return Case(
            "For_GlobalForGlobal",
            """
            def f():
                global i
                for i in []:
                    pass
                global i
            """,
            "SyntaxError: name 'i' is assigned to before global declaration on line 5");

        yield return Case(
            "Def_GlobalDefGlobal",
            """
            def f():
                global g
                def g():
                    pass
                global g
            """,
            "SyntaxError: name 'g' is assigned to before global declaration on line 5");

        yield return Case(
            "Class_GlobalClassGlobal",
            """
            def f():
                global C
                class C:
                    pass
                global C
            """,
            "SyntaxError: name 'C' is assigned to before global declaration on line 5");

        yield return Case(
            "Use_AttrBeforeGlobal",
            """
            def f():
                x.a = 1
                global x
            """,
            "SyntaxError: name 'x' is used prior to global declaration on line 3");

        yield return Case(
            "Use_SubscriptBeforeGlobal",
            """
            def f():
                x[0] = 1
                global x
            """,
            "SyntaxError: name 'x' is used prior to global declaration on line 3");

        yield return Case(
            "Use_CallBeforeGlobal",
            """
            def f():
                x()
                global x
            """,
            "SyntaxError: name 'x' is used prior to global declaration on line 3");

        yield return Case(
            "Use_DefaultlessNestedBeforeGlobal",
            """
            def f():
                def g():
                    return x
                global x
            """,
            "");

        yield return Case(
            "Use_SameLineLater",
            """
            def f():
                global x
                y = x
            """,
            "");

        yield return Case(
            "Private_AssignedBeforeGlobal",
            """
            class A:
                __x = 1
                global __x
            """,
            "SyntaxError: name '__x' is assigned to before global declaration on line 3");

        yield return Case(
            "Private_AssignedBeforeNonlocal",
            """
            def o():
                class A:
                    __x = 1
                    nonlocal __x
            """,
            "SyntaxError: name '__x' is assigned to before nonlocal declaration on line 4");

        yield return Case(
            "Private_NonlocalAndGlobal",
            """
            def o():
                class A:
                    nonlocal __x
                    global __x
            """,
            "SyntaxError: name '_A__x' is nonlocal and global on line 3");

        yield return Case(
            "Private_ParameterAndNonlocal",
            """
            class A:
                def m(self, __p):
                    nonlocal __p
            """,
            "SyntaxError: name '__p' is parameter and nonlocal on line 3");

        yield return Case(
            "Private_UsedPriorNonlocal",
            """
            def o():
                __x = 1
                class A:
                    y = __x
                    nonlocal __x
            """,
            "SyntaxError: name '__x' is used prior to nonlocal declaration on line 5");

        yield return Case(
            "Private_ModuleLevelStyle",
            """
            class A:
                nonlocal __x
            """,
            "SyntaxError: no binding for nonlocal '_A__x' found on line 2");

        yield return Case(
            "Private_DunderNotMangled",
            """
            class A:
                y = __x__
                global __x__
            """,
            "SyntaxError: name '__x__' is used prior to global declaration on line 3");
    }

    #endregion

    #region Which message, and which name first

    static IEnumerable<TestCaseData> PrecedenceCases()
    {
        yield return Case(
            "Both_AssignedAndUsedBeforeGlobal",
            """
            def f():
                x = 1
                y = x
                global x
            """,
            "SyntaxError: name 'x' is used prior to global declaration on line 4");

        yield return Case(
            "Both_UsedAndAssignedBeforeGlobal",
            """
            def f():
                y = x
                x = 1
                global x
            """,
            "SyntaxError: name 'x' is used prior to global declaration on line 4");

        yield return Case(
            "Both_AssignedAndUsedBeforeNonlocal",
            """
            def o():
                x = 0
                def f():
                    x = 1
                    y = x
                    nonlocal x
            """,
            "SyntaxError: name 'x' is used prior to nonlocal declaration on line 6");

        yield return Case(
            "Both_ParameterUsedBeforeGlobal",
            """
            def f(x):
                y = x
                global x
            """,
            "SyntaxError: name 'x' is parameter and global on line 3");

        yield return Case(
            "Both_ParameterAssignedBeforeNonlocal",
            """
            def o():
                x = 0
                def f(x):
                    x = 1
                    nonlocal x
            """,
            "SyntaxError: name 'x' is parameter and nonlocal on line 5");

        yield return Case(
            "Both_AugmentedThenUsedBeforeGlobal",
            """
            def f():
                x += 1
                y = x
                global x
            """,
            "SyntaxError: name 'x' is used prior to global declaration on line 4");

        yield return Case(
            "Class_NonlocalClassCell",
            """
            class A:
                nonlocal __class__
            """,
            "SyntaxError: no binding for nonlocal '__class__' found on line 2");

        yield return Case(
            "Function_NonlocalClassCell",
            """
            def f():
                nonlocal __class__
            """,
            "SyntaxError: no binding for nonlocal '__class__' found on line 2");

        yield return Case(
            "Import_BeforeItsNonlocalAmongTwo",
            """
            def o():
                def f():
                    import m
                    nonlocal a
                    nonlocal m
            """,
            "SyntaxError: no binding for nonlocal 'm' found on line 5");

        yield return Case(
            "Import_AfterOtherNonlocal",
            """
            def o():
                def f():
                    nonlocal a
                    import m
                    nonlocal m
            """,
            "SyntaxError: no binding for nonlocal 'a' found on line 3");

        yield return Case(
            "Import_FromBeforeItsNonlocalAmongTwo",
            """
            def o():
                def f():
                    from p import m as k
                    nonlocal a
                    nonlocal k
            """,
            "SyntaxError: no binding for nonlocal 'k' found on line 5");

        yield return Case(
            "Import_ThenNonlocalAndGlobalAmongTwo",
            """
            def o():
                def f():
                    import m
                    nonlocal a
                    nonlocal m
                    global m
            """,
            "SyntaxError: name 'm' is nonlocal and global on line 5");

        yield return Case(
            "Two_Pass2ClassThenMethod",
            """
            def o():
                class A:
                    def m(self):
                        nonlocal a
                    nonlocal b
            """,
            "SyntaxError: no binding for nonlocal 'b' found on line 5");

        yield return Case(
            "Two_Pass2SiblingFunctions",
            """
            def o():
                def f():
                    def g():
                        nonlocal a
                def h():
                    nonlocal b
            """,
            "SyntaxError: no binding for nonlocal 'a' found on line 4");

        yield return Case(
            "Two_Pass1InSecondSibling",
            """
            def o():
                def f():
                    nonlocal a
                def h():
                    b = 1
                    global b
            """,
            "SyntaxError: name 'b' is assigned to before global declaration on line 6");

        yield return Case(
            "Three_DeepPass1First",
            """
            def o():
                def f():
                    def g():
                        c = 1
                        global c
                    b = 1
                    global b
                a = 1
                global a
            """,
            "SyntaxError: name 'c' is assigned to before global declaration on line 5");

        yield return Case(
            "Module_GlobalAfterUseInFunctionOnly",
            """
            def f():
                return x
            global x
            x = 1
            """,
            "");

        yield return Case(
            "Module_DefThenGlobal",
            """
            def f():
                pass
            global f
            """,
            "SyntaxError: name 'f' is assigned to before global declaration on line 3");

        yield return Case(
            "Module_ClassThenGlobal",
            """
            class A:
                pass
            global A
            """,
            "SyntaxError: name 'A' is assigned to before global declaration on line 3");

        yield return Case(
            "Module_ImportThenGlobal",
            """
            import m
            global m
            """,
            "");

        yield return Case(
            "Module_ForThenNonlocal",
            """
            for i in []:
                pass
            nonlocal i
            """,
            "SyntaxError: name 'i' is assigned to before nonlocal declaration on line 3");

        yield return Case(
            "Nested_GlobalInIfAfterAssign",
            """
            def f():
                x = 1
                if x:
                    global x
            """,
            "SyntaxError: name 'x' is used prior to global declaration on line 4");

        yield return Case(
            "Nested_GlobalInWhileBeforeAssign",
            """
            def f():
                while 0:
                    global x
                x = 1
            """,
            "");

        yield return Case(
            "Nested_GlobalInForBody",
            """
            def f():
                for x in []:
                    global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 3");

        yield return Case(
            "Nested_GlobalInElse",
            """
            def f():
                if 1:
                    x = 1
                else:
                    global x
            """,
            "SyntaxError: name 'x' is assigned to before global declaration on line 5");

        yield return Case(
            "Repeat_SameStatement",
            """
            def f():
                global x, x
                x = 1
            """,
            "");

        yield return Case(
            "Repeat_NonlocalNoBindingTwice",
            """
            def f():
                nonlocal x
                nonlocal x
            """,
            "SyntaxError: no binding for nonlocal 'x' found on line 2");

        yield return Case(
            "Repeat_GlobalThenNonlocalThenGlobal",
            """
            def o():
                x = 0
                def f():
                    global x
                    nonlocal x
                    global x
            """,
            "SyntaxError: name 'x' is nonlocal and global on line 4");

        yield return Case(
            "Private_RepeatAssignBetween",
            """
            class A:
                global __x
                __x = 1
                global __x
            """,
            "SyntaxError: name '__x' is assigned to before global declaration on line 4");

        yield return Case(
            "Private_ClassOfUnderscoresNotMangled",
            """
            class __:
                __x = 1
                global __x
            """,
            "SyntaxError: name '__x' is assigned to before global declaration on line 3");

        yield return Case(
            "Private_NestedClassUsesInnerName",
            """
            class A:
                class B:
                    __x = 1
                    global __x
            """,
            "SyntaxError: name '__x' is assigned to before global declaration on line 4");

        yield return Case(
            "Private_MethodUsesClassName",
            """
            class A:
                def m(self):
                    __x = 1
                    global __x
            """,
            "SyntaxError: name '__x' is assigned to before global declaration on line 4");

        yield return Case(
            "Private_NoBindingInMethod",
            """
            class A:
                def m(self):
                    nonlocal __x
            """,
            "SyntaxError: no binding for nonlocal '_A__x' found on line 3");

        yield return Case(
            "Private_NonlocalAndGlobalInMethod",
            """
            class A:
                def m(self):
                    global __x
                    nonlocal __x
            """,
            "SyntaxError: name '_A__x' is nonlocal and global on line 3");
    }

    #endregion
}
