using System.Text.RegularExpressions;
using Chow;
using Chow.Interpreter.Exceptions;

namespace Chow.Tests;

/// <summary>
/// Import statements, and what scripts can do with modules. Each case is written in the format of the
/// differential fuzzer's module programs (see runners.py), and its expected values are what CPython
/// 3.11 gives for the same text. The host's side of modules is in ChowModuleTests.
/// </summary>
[TestFixture]
public partial class ModuleTests
{
    [GeneratedRegex(@" on line \d+( in [\w.]+)?$")]
    private static partial Regex LocationSuffix();

    [TestCaseSource(nameof(BindingCases))]
    [TestCaseSource(nameof(RunningCases))]
    [TestCaseSource(nameof(PackageCases))]
    [TestCaseSource(nameof(MetadataCases))]
    [TestCaseSource(nameof(CircularCases))]
    [TestCaseSource(nameof(FailureCases))]
    [TestCaseSource(nameof(ErrorCases))]
    [TestCaseSource(nameof(EqualityCases))]
    [TestCaseSource(nameof(ClassCases))]
    [TestCaseSource(nameof(SetLiteralCases))]
    public void Run_ScriptsAndModules_MatchesPython(string program, string expectedLog, string expectedErrors)
    {
        var scope = new ChowScope();
        var errors = new List<string>();

        foreach (var script in AddModules(program, scope))
        {
            try
            {
                ChowEngine.Run(script, scope);
                errors.Add("");
            }
            catch (ChowException ex)
            {
                errors.Add(LocationSuffix().Replace(ex.Message, ""));
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(string.Join("; ", errors), Is.EqualTo(expectedErrors));
            Assert.That(scope.TryGetValue("log", out var log) ? log.ToString() : "", Is.EqualTo(expectedLog));
        });
    }

    [TestCase("import", "invalid syntax")]
    [TestCase("import 5", "invalid syntax")]
    [TestCase("import a.", "invalid syntax")]
    [TestCase("import a,", "invalid syntax")]
    [TestCase("import a as", "invalid syntax")]
    [TestCase("import a as b.c", "invalid syntax")]
    [TestCase("import a = 5", "invalid syntax")]
    [TestCase("import a b", "invalid syntax")]
    [TestCase("import (a)", "invalid syntax")]
    [TestCase("import = 5", "invalid syntax")]
    [TestCase("from = 5", "invalid syntax")]
    [TestCase("from a", "invalid syntax")]
    [TestCase("from a import", "invalid syntax")]
    [TestCase("from a import b c", "invalid syntax")]
    [TestCase("from a import b.c", "invalid syntax")]
    [TestCase("from a import ()", "invalid syntax")]
    [TestCase("from a import b,", "trailing comma not allowed without surrounding parentheses")]
    public void Compile_InvalidImport_ThrowsSyntaxErrorWithPythonMessage(string source, string expectedMessage)
    {
        var exception = Assert.Throws<SyntaxException>(() => ChowEngine.Compile(source));

        Assert.That(exception!.Message, Is.EqualTo($"SyntaxError: {expectedMessage} on line 1"));
    }

    // Python has these. Chow says so instead of calling them invalid.
    [TestCase("from a import *", "'import *' is not supported")]
    [TestCase("from . import a", "relative imports are not supported")]
    [TestCase("from .a import b", "relative imports are not supported")]
    [TestCase("from ... import a", "relative imports are not supported")]
    public void Compile_UnsupportedImport_ThrowsSyntaxErrorThatSaysSo(string source, string expectedMessage)
    {
        var exception = Assert.Throws<SyntaxException>(() => ChowEngine.Compile(source));

        Assert.That(exception!.Message, Is.EqualTo($"SyntaxError: {expectedMessage} on line 1"));
    }

    [TestCase("return")]
    [TestCase("return 5")]
    [TestCase("if True:\n    return 5")]
    [TestCase("for i in [1]:\n    return i")]
    public void Compile_ReturnOutsideFunction_ThrowsSyntaxError(string source)
    {
        var exception = Assert.Throws<SyntaxException>(() => ChowEngine.Compile(source));

        Assert.That(exception!.Message, Does.StartWith("SyntaxError: 'return' outside function on line "));
    }

    [TestCase("def f():\n    import m\n    m\n    global m", "name 'm' is used prior to global declaration")]
    [TestCase("def f():\n    import m\n    m = 1\n    global m", "name 'm' is assigned to before global declaration")]
    [TestCase("def f():\n    nonlocal m\n    import m", "no binding for nonlocal 'm' found")]
    public void Compile_DeclarationThatAnImportDoesNotExcuse_ThrowsSyntaxError(string source, string expectedMessage)
    {
        var exception = Assert.Throws<SemanticException>(() => ChowEngine.Compile(source));

        Assert.That(exception!.Message, Does.StartWith($"SyntaxError: {expectedMessage} on line "));
    }

    #region Helper Methods

    static TestCaseData Case(string name, string program, string expectedLog, string expectedErrors)
    {
        return new TestCaseData(program, expectedLog, expectedErrors).SetArgDisplayNames(name);
    }

    // Adds the program's modules to the scope and returns its scripts.
    static List<string> AddModules(string program, ChowScope scope)
    {
        var scripts = new List<string>();
        var packages = new Dictionary<string, ChowScope> { [""] = scope };

        foreach (var part in program.ReplaceLineEndings("\n").Split("#### ", StringSplitOptions.RemoveEmptyEntries))
        {
            var headerEnd = part.IndexOf('\n');
            var header = (headerEnd < 0 ? part : part[..headerEnd]).Split(' ');
            var source = headerEnd < 0 ? "" : part[(headerEnd + 1)..];

            if (header[0] == "script")
            {
                scripts.Add(source);
                continue;
            }

            var fullName = header[1];
            var parentLength = Math.Max(fullName.LastIndexOf('.'), 0);
            var name = fullName[parentLength..].TrimStart('.');
            var code = ChowEngine.Compile(source);
            var module = header[0] == "package" ? new ChowPackage(name, code) : new ChowModule(code);

            packages[fullName[..parentLength]][name] = module;
            packages[fullName] = module;
        }

        return scripts;
    }

    #endregion

    #region Test Cases

    static IEnumerable<TestCaseData> BindingCases()
    {
        yield return Case(
            "Binding_Import",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            log = [m.x, m.y]
            """,
            "[1, 2]",
            "");

        yield return Case(
            "Binding_ImportAs",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m as other
            log = [other.x]
            """,
            "[1]",
            "");

        yield return Case(
            "Binding_ImportAs_LeavesTheNameItselfUnset",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m as other
            log = [other.x]
            m
            """,
            "[1]",
            "NameError: name 'm' is not defined");

        yield return Case(
            "Binding_ImportSeveral",
            """
            #### module m
            x = 1
            y = 2
            #### module n
            z = 3
            #### script
            import m as a, n, m
            log = [a.x, n.z, m is a]
            """,
            "[1, 3, True]",
            "");

        yield return Case(
            "Binding_ImportDotted_BindsTheFirstName",
            """
            #### package p
            #### module p.s
            x = 5
            #### script
            import p.s
            log = [str(p), p.s.x]
            """,
            "[\"<module 'p'>\", 5]",
            "");

        yield return Case(
            "Binding_ImportDottedAs_BindsTheModule",
            """
            #### package p
            #### module p.s
            x = 5
            #### script
            import p.s as s
            log = [str(s), s.x]
            p
            """,
            "[\"<module 'p.s'>\", 5]",
            "NameError: name 'p' is not defined");

        yield return Case(
            "Binding_From",
            """
            #### module m
            x = 1
            y = 2
            #### script
            from m import x, y as other
            log = [x, other]
            """,
            "[1, 2]",
            "");

        yield return Case(
            "Binding_From_LeavesTheModuleUnset",
            """
            #### module m
            x = 1
            y = 2
            #### script
            from m import x
            log = [x]
            m
            """,
            "[1]",
            "NameError: name 'm' is not defined");

        yield return Case(
            "Binding_From_InBracketsOverSeveralLines",
            """
            #### module m
            x = 1
            y = 2
            #### script
            from m import (
                x,
                y as other,
            )
            log = [x, other]
            """,
            "[1, 2]",
            "");

        yield return Case(
            "Binding_From_CopiesTheValue",
            """
            #### module m
            x = 1
            y = 2
            #### script
            from m import x
            import m
            m.x = 50
            log = [x, m.x]
            """,
            "[1, 50]",
            "");

        yield return Case(
            "Binding_From_FailingName_KeepsTheOnesBefore",
            """
            #### module m
            x = 1
            y = 2
            #### script
            log = []
            from m import x, nope
            #### script
            log.append(x)
            """,
            "[1]",
            "ImportError: cannot import name 'nope' from 'm' (unknown location); ");

        yield return Case(
            "Binding_InAFunction_IsLocal",
            """
            #### module m
            x = 1
            y = 2
            #### script
            def f():
                import m
                return m.x
            log = [f()]
            m
            """,
            "[1]",
            "NameError: name 'm' is not defined");

        yield return Case(
            "Binding_InAFunction_Global",
            """
            #### module m
            x = 1
            y = 2
            #### script
            def f():
                global m
                import m
            f()
            log = [m.x]
            """,
            "[1]",
            "");

        yield return Case(
            "Binding_InAFunction_FromGlobal",
            """
            #### module m
            x = 1
            y = 2
            #### script
            x = 0
            def f():
                global x
                from m import x
            f()
            log = [x]
            """,
            "[1]",
            "");

        yield return Case(
            "Binding_InAFunction_Nonlocal",
            """
            #### module m
            x = 1
            y = 2
            #### script
            def outer():
                x = 0
                def inner():
                    nonlocal x
                    from m import x
                inner()
                return x
            log = [outer()]
            """,
            "[1]",
            "");

        yield return Case(
            "Binding_InAFunction_ReadByAClosure",
            """
            #### module m
            x = 1
            y = 2
            #### script
            def outer():
                import m
                def inner():
                    return m.x
                return inner
            log = [outer()()]
            """,
            "[1]",
            "");

        yield return Case(
            "Binding_InAFunction_GlobalDeclaredAfterTheImport",
            """
            #### module m
            x = 1
            y = 2
            #### script
            def f():
                import m
                global m
            f()
            log = [m.x]
            """,
            "[1]",
            "");

        yield return Case(
            "Binding_InAFunction_NonlocalDeclaredAfterTheImport",
            """
            #### module m
            x = 1
            y = 2
            #### script
            def outer():
                x = 0
                def inner():
                    from m import x
                    nonlocal x
                inner()
                return x
            log = [outer()]
            """,
            "[1]",
            "");

        yield return Case(
            "Binding_InALoopAndAnIf",
            """
            #### module trace
            log = []
            #### module m
            from trace import log
            log.append('run')
            #### script
            from trace import log
            for i in [1, 2, 3]:
                if i > 1:
                    import m
                log.append(i)
            """,
            "[1, 'run', 2, 3]",
            "");

        yield return Case(
            "Binding_ReplacesAVariable",
            """
            #### module m
            x = 1
            y = 2
            #### script
            m = 5
            import m
            log = [m.x]
            """,
            "[1]",
            "");

        yield return Case(
            "Binding_IsReplacedByAnAssignment",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            m = 5
            log = [m]
            import m
            log.append(m.x)
            """,
            "[5, 1]",
            "");

        yield return Case(
            "Binding_NameWithTheWordImportInIt",
            """
            #### module important
            from_here = 4
            #### script
            from important import from_here as imported
            log = [imported]
            """,
            "[4]",
            "");
    }

    static IEnumerable<TestCaseData> RunningCases()
    {
        yield return Case(
            "Running_RunsOnce",
            """
            #### module trace
            log = []
            #### module m
            from trace import log
            log.append('run')
            #### script
            from trace import log
            import m
            import m as other
            from m import log as same
            log.append(m is other)
            """,
            "['run', True]",
            "");

        yield return Case(
            "Running_RunsOnceForSeveralScripts",
            """
            #### module trace
            log = []
            #### module m
            from trace import log
            log.append('run')
            #### script
            from trace import log
            import m
            #### script
            import m
            log.append('end')
            """,
            "['run', 'end']",
            "; ");

        yield return Case(
            "Running_ImportersShareItsVariables",
            """
            #### module counter
            n = 0
            #### module a
            import counter
            counter.n = counter.n + 1
            #### module b
            import counter
            counter.n = counter.n + 1
            #### script
            import a, b, counter
            log = [counter.n]
            """,
            "[2]",
            "");

        yield return Case(
            "Running_FunctionsUseTheirModulesVariables",
            """
            #### module m
            x = 1
            def get():
                return x
            def put(value):
                global x
                x = value
            #### script
            import m
            x = 100
            m.put(7)
            log = [x, m.x, m.get()]
            m.x = 8
            log.append(m.get())
            """,
            "[100, 7, 7, 8]",
            "");

        yield return Case(
            "Running_ClassFromAModule",
            """
            #### module shapes
            side = 3
            class Square:
                def area(self):
                    return side * side
            #### script
            from shapes import Square
            import shapes
            log = [Square().area(), shapes.Square().area()]
            """,
            "[9, 9]",
            "");

        yield return Case(
            "Running_SetAttribute_AddsAVariable",
            """
            #### module m
            def get():
                return added
            #### script
            import m
            m.added = 3
            log = [m.get(), m.added]
            """,
            "[3, 3]",
            "");

        yield return Case(
            "Running_BuiltInHiddenInOneModule",
            """
            #### module m
            def len(x):
                return 'mine'
            def size(x):
                return len(x)
            #### script
            import m
            log = [m.size([1]), len([1])]
            from m import len
            log.append(len([1]))
            """,
            "['mine', 1, 'mine']",
            "");

        yield return Case(
            "Running_BuiltInIsNoAttribute",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            m.len
            """,
            "",
            "AttributeError: module 'm' has no attribute 'len'");

        yield return Case(
            "Running_ImportInsideAnExpressionsFunction",
            """
            #### module m
            x = 1
            y = 2
            #### script
            def f():
                from m import y
                return y
            log = [10 + f() * 2, [f(), f()]]
            """,
            "[14, [2, 2]]",
            "");

        yield return Case(
            "Running_ManyModulesInARow",
            """
            #### module m1
            from m2 import x
            x = x + 1
            #### module m2
            from m3 import x
            x = x + 1
            #### module m3
            from m4 import x
            x = x + 1
            #### module m4
            from m5 import x
            x = x + 1
            #### module m5
            from m6 import x
            x = x + 1
            #### module m6
            from m7 import x
            x = x + 1
            #### module m7
            from m8 import x
            x = x + 1
            #### module m8
            from m9 import x
            x = x + 1
            #### module m9
            from m10 import x
            x = x + 1
            #### module m10
            from m11 import x
            x = x + 1
            #### module m11
            from m12 import x
            x = x + 1
            #### module m12
            x = 0
            #### script
            from m1 import x
            log = [x]
            """,
            "[11]",
            "");
    }

    static IEnumerable<TestCaseData> PackageCases()
    {
        yield return Case(
            "Package_CodeRunsBeforeItsModules",
            """
            #### module trace
            log = []
            #### package p
            from trace import log
            log.append('p')
            #### module p.s
            from trace import log
            log.append('p.s')
            x = 5
            #### module p.t
            from trace import log
            log.append('p.t')
            x = 6
            #### script
            from trace import log
            import p.s
            log.append(p.s.x)
            """,
            "['p', 'p.s', 5]",
            "");

        yield return Case(
            "Package_ModuleNotImported_IsNoAttribute",
            """
            #### module trace
            log = []
            #### package p
            from trace import log
            log.append('p')
            #### module p.s
            from trace import log
            log.append('p.s')
            x = 5
            #### module p.t
            from trace import log
            log.append('p.t')
            x = 6
            #### script
            from trace import log
            import p
            p.s
            """,
            "['p']",
            "AttributeError: module 'p' has no attribute 's'");

        yield return Case(
            "Package_From_ImportsAModule",
            """
            #### module trace
            log = []
            #### package p
            from trace import log
            log.append('p')
            #### module p.s
            from trace import log
            log.append('p.s')
            x = 5
            #### module p.t
            from trace import log
            log.append('p.t')
            x = 6
            #### script
            from trace import log
            from p import s
            log.append(s.x)
            import p
            log.append(p.s is s)
            """,
            "['p', 'p.s', 5, True]",
            "");

        yield return Case(
            "Package_From_LoadsEveryModuleBeforeBinding",
            """
            #### module trace
            log = []
            #### package p
            from trace import log
            log.append('p')
            #### module p.s
            from trace import log
            log.append('p.s')
            x = 5
            #### module p.t
            from trace import log
            log.append('p.t')
            x = 6
            #### script
            from trace import log
            s = 0
            from p import s, nope, t
            """,
            "['p', 'p.s', 'p.t']",
            "ImportError: cannot import name 'nope' from 'p' (unknown location)");

        yield return Case(
            "Package_From_SeveralModulesInOrder",
            """
            #### module trace
            log = []
            #### package p
            from trace import log
            log.append('p')
            #### module p.s
            from trace import log
            log.append('p.s')
            x = 5
            #### module p.t
            from trace import log
            log.append('p.t')
            x = 6
            #### script
            from trace import log
            from p import t, s
            log.append([s.x, t.x])
            """,
            "['p', 'p.t', 'p.s', [5, 6]]",
            "");

        yield return Case(
            "Package_Nested",
            """
            #### package a
            #### package a.b
            #### module a.b.c
            x = 9
            #### script
            import a.b.c
            log = [a.b.c.x, str(a.b), str(a.b.c)]
            import a.b.c as d
            from a.b import c
            from a.b.c import x
            log.append([d is c, x])
            """,
            "[9, \"<module 'a.b'>\", \"<module 'a.b.c'>\", [True, 9]]",
            "");

        yield return Case(
            "Package_CodeImportsItsOwnModules",
            """
            #### package p
            from p.s import x
            import p.t as t
            #### module p.s
            x = 5
            #### module p.t
            y = 6
            #### script
            import p
            log = [p.x, p.t.y, p.s.x]
            """,
            "[5, 6, 5]",
            "");

        yield return Case(
            "Package_ModulesImportEachOther",
            """
            #### package p
            #### module p.s
            from p import t
            def f():
                return t.x
            #### module p.t
            from p import s
            x = 6
            #### script
            from p import s
            log = [s.f(), s.t.s is s]
            """,
            "[6, True]",
            "");

        yield return Case(
            "Package_ModuleReachesATopLevelOne",
            """
            #### module m
            x = 1
            y = 2
            #### package p
            #### module p.s
            import m
            z = m.x
            #### script
            from p.s import z
            log = [z]
            """,
            "[1]",
            "");

        yield return Case(
            "Package_ModuleIsNotATopLevelOne",
            """
            #### module trace
            log = []
            #### package p
            from trace import log
            log.append('p')
            #### module p.s
            from trace import log
            log.append('p.s')
            x = 5
            #### module p.t
            from trace import log
            log.append('p.t')
            x = 6
            #### script
            from trace import log
            import p.s
            import s
            """,
            "['p', 'p.s']",
            "ModuleNotFoundError: No module named 's'");

        yield return Case(
            "Package_AttributeWinsOverAModule",
            """
            #### package p
            s = 'mine'
            #### module p.s
            #### script
            from p import s
            log = [s]
            import p.s
            log.append(str(p.s))
            """,
            "['mine', \"<module 'p.s'>\"]",
            "");

        yield return Case(
            "Package_AttributeAssignedAfterTheImport_Stays",
            """
            #### module trace
            log = []
            #### package p
            from trace import log
            log.append('p')
            #### module p.s
            from trace import log
            log.append('p.s')
            x = 5
            #### module p.t
            from trace import log
            log.append('p.t')
            x = 6
            #### script
            from trace import log
            import p.s
            p.s = 5
            import p.s
            import p.s as s
            log.append([p.s, s])
            """,
            "['p', 'p.s', [5, 5]]",
            "");

        yield return Case(
            "Package_AsThroughSomethingThatIsNoModule",
            """
            #### package p
            #### package p.s
            #### module p.s.u
            #### script
            log = []
            import p.s.u
            p.s = 5
            import p.s.u as u
            """,
            "[]",
            "ImportError: cannot import name 'u' from '<unknown module name>' (unknown location)");
    }

    static IEnumerable<TestCaseData> MetadataCases()
    {
        yield return Case(
            "Metadata_Names",
            """
            #### module trace
            log = []
            #### package p
            from trace import log
            log.append([__name__, __package__])
            #### module p.s
            from trace import log
            log.append([__name__, __package__])
            #### module m
            from trace import log
            log.append([__name__, __package__])
            #### script
            from trace import log
            import p.s, m
            log.append([p.__name__, p.s.__name__, m.__name__, m.__package__, p.__path__])
            """,
            "[['p', 'p'], ['p.s', 'p'], ['m', ''], ['p', 'p.s', 'm', '', []]]",
            "");

        yield return Case(
            "Metadata_NameOfTheScript",
            """
            #### script
            log = [__name__, __name__ == '__main__']
            """,
            "['__main__', True]",
            "");

        yield return Case(
            "Metadata_NameInAScriptsFunction",
            """
            #### script
            def f():
                return __name__
            log = [f()]
            __name__ = 'other'
            log.append(f())
            """,
            "['__main__', 'other']",
            "");

        yield return Case(
            "Metadata_Docstring",
            """
            #### module m
            'about m'
            x = 1
            #### script
            import m
            log = [m.__doc__]
            """,
            "['about m']",
            "");

        yield return Case(
            "Metadata_NoDocstring",
            """
            #### module m
            x = 1
            'about m'
            #### module n
            f'about n'
            #### script
            import m, n
            log = [m.__doc__, n.__doc__]
            """,
            "[None, None]",
            "");

        yield return Case(
            "Metadata_Repr",
            """
            #### module m
            x = 1
            y = 2
            #### package p
            #### module p.s
            #### script
            import m, p.s
            log = [m, str(p), f'{p.s}']
            """,
            "[<module 'm'>, \"<module 'p'>\", \"<module 'p.s'>\"]",
            "");

        yield return Case(
            "Metadata_FileInAMessage",
            """
            #### module m
            __file__ = 'mods/m.py'
            #### script
            import m
            from m import nope
            """,
            "",
            "ImportError: cannot import name 'nope' from 'm' (mods/m.py)");

        yield return Case(
            "Metadata_ReprKeepsTheNameItWasImportedBy",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            m.__name__ = 'other'
            log = [m]
            m.nope
            """,
            "[<module 'm'>]",
            "AttributeError: module 'other' has no attribute 'nope'");

        yield return Case(
            "Metadata_NameThatIsNoString_Attribute",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            m.__name__ = 5
            m.nope
            """,
            "",
            "AttributeError: module has no attribute 'nope'");

        yield return Case(
            "Metadata_NameThatIsNoString_From",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            m.__name__ = 5
            from m import nope
            """,
            "",
            "ImportError: cannot import name 'nope' from '<unknown module name>' (unknown location)");
    }

    static IEnumerable<TestCaseData> CircularCases()
    {
        yield return Case(
            "Circular_Import",
            """
            #### module a
            import b
            x = 1
            #### module b
            import a
            def f():
                return a.x
            #### script
            import a
            log = [a.b.f()]
            """,
            "[1]",
            "");

        yield return Case(
            "Circular_ImportOfItself",
            """
            #### module a
            import a
            x = 1
            #### script
            import a
            log = [a.a.a.x]
            """,
            "[1]",
            "");

        yield return Case(
            "Circular_AttributeNotSetYet",
            """
            #### module a
            import b
            x = 1
            #### module b
            import a
            a.x
            #### script
            import a
            """,
            "",
            "AttributeError: partially initialized module 'a' has no attribute 'x' (most likely due to a circular import)");

        yield return Case(
            "Circular_FromNotSetYet",
            """
            #### module a
            import b
            x = 1
            #### module b
            from a import x
            #### script
            import a
            """,
            "",
            "ImportError: cannot import name 'x' from 'a' (unknown location)");

        yield return Case(
            "Circular_FromNotSetYet_WithAFile",
            """
            #### module a
            __file__ = 'mods/a.py'
            import b
            x = 1
            #### module b
            from a import x
            #### script
            import a
            """,
            "",
            "ImportError: cannot import name 'x' from partially initialized module 'a' (most likely due to a circular import) (mods/a.py)");

        yield return Case(
            "Circular_ModuleOfAPackageNotReadyYet",
            """
            #### package p
            import p.s
            #### module p.s
            import p
            p.s
            #### script
            import p
            """,
            "",
            "AttributeError: partially initialized module 'p' has no attribute 's' (most likely due to a circular import)");
    }

    static IEnumerable<TestCaseData> FailureCases()
    {
        yield return Case(
            "Failure_RunsAgain",
            """
            #### module trace
            log = []
            failures = {}
            #### module bad
            from trace import log, failures
            log.append('bad')
            x = 1
            if len(failures) == 0:
                failures['bad'] = 1
                1 / 0
            #### script
            from trace import log
            import bad
            #### script
            import bad
            log.append(bad.x)
            """,
            "['bad', 'bad', 1]",
            "ZeroDivisionError: division by zero; ");

        yield return Case(
            "Failure_StartsWithoutWhatTheFirstRunSet",
            """
            #### module trace
            log = []
            failures = {}
            #### module bad
            from trace import log, failures
            if len(failures) == 0:
                x = 1
                failures['bad'] = 1
                1 / 0
            #### script
            from trace import log
            import bad
            #### script
            import bad
            bad.x
            """,
            "[]",
            "ZeroDivisionError: division by zero; AttributeError: module 'bad' has no attribute 'x'");

        yield return Case(
            "Failure_LeavesTheNameUnset",
            """
            #### module trace
            log = []
            failures = {}
            #### module bad
            from trace import log, failures
            log.append('bad')
            x = 1
            if len(failures) == 0:
                failures['bad'] = 1
                1 / 0
            #### script
            from trace import log
            import bad
            #### script
            bad
            """,
            "['bad']",
            "ZeroDivisionError: division by zero; NameError: name 'bad' is not defined");

        yield return Case(
            "Failure_ImportersFailToo_FinishedModulesStay",
            """
            #### module trace
            log = []
            failures = {}
            #### module bad
            from trace import log, failures
            log.append('bad')
            x = 1
            if len(failures) == 0:
                failures['bad'] = 1
                1 / 0
            #### module good
            from trace import log
            log.append('good')
            #### module user
            from trace import log
            log.append('user')
            import good
            import bad
            #### script
            from trace import log
            import user
            #### script
            import good, user
            log.append('end')
            """,
            "['user', 'good', 'bad', 'user', 'bad', 'end']",
            "ZeroDivisionError: division by zero; ");

        yield return Case(
            "Failure_OfAPackage_ItsFinishedModulesStay",
            """
            #### module trace
            log = []
            failures = {}
            #### package p
            from trace import log, failures
            log.append('p')
            import p.s
            if len(failures) == 0:
                failures['p'] = 1
                1 / 0
            #### module p.s
            from trace import log
            log.append('p.s')
            #### script
            from trace import log
            import p
            #### script
            import p.s as s
            log.append(str(s))
            #### script
            from p import s
            log.append(str(s))
            #### script
            p
            #### script
            import p
            p.s
            """,
            "['p', 'p.s', 'p', \"<module 'p.s'>\", \"<module 'p.s'>\"]",
            "ZeroDivisionError: division by zero; ; ; NameError: name 'p' is not defined; AttributeError: module 'p' has no attribute 's'");

        yield return Case(
            "Failure_OfAModule_ItsPackageStays",
            """
            #### module trace
            log = []
            failures = {}
            #### package p
            from trace import log
            log.append('p')
            #### module p.s
            from trace import log, failures
            log.append('p.s')
            if len(failures) == 0:
                failures['s'] = 1
                1 / 0
            #### script
            from trace import log
            import p.s
            #### script
            from p import s
            log.append(str(s))
            """,
            "['p', 'p.s', 'p.s', \"<module 'p.s'>\"]",
            "ZeroDivisionError: division by zero; ");

        yield return Case(
            "Failure_OfAPackage_FromItsLoadedPackageImportsItAgain",
            """
            #### module trace
            log = []
            failures = {}
            #### package p
            from trace import log, failures
            log.append('p')
            from p import u
            if len(failures) == 0:
                failures['p'] = 1
                1 / 0
            #### package p.u
            from trace import log
            log.append('p.u')
            #### module p.u.t
            from trace import log
            log.append('p.u.t')
            #### script
            from trace import log
            import p
            #### script
            from p.u import t
            """,
            "['p', 'p.u', 'p.u.t', 'p']",
            "ZeroDivisionError: division by zero; ");

        yield return Case(
            "Failure_InsideAFunction_LeavesTheRestWorking",
            """
            #### module trace
            log = []
            failures = {}
            #### module bad
            from trace import log, failures
            log.append('bad')
            x = 1
            if len(failures) == 0:
                failures['bad'] = 1
                1 / 0
            #### script
            from trace import log
            def f():
                import bad
                return bad.x
            f()
            #### script
            log.append(f())
            """,
            "['bad', 'bad', 1]",
            "ZeroDivisionError: division by zero; ");
    }

    static IEnumerable<TestCaseData> ErrorCases()
    {
        yield return Case(
            "Error_NoSuchModule",
            """
            #### script
            import nope
            """,
            "",
            "ModuleNotFoundError: No module named 'nope'");

        yield return Case(
            "Error_NoSuchModule_Dotted",
            """
            #### script
            import nope.s
            """,
            "",
            "ModuleNotFoundError: No module named 'nope'");

        yield return Case(
            "Error_NoSuchModule_From",
            """
            #### script
            from nope import x
            """,
            "",
            "ModuleNotFoundError: No module named 'nope'");

        yield return Case(
            "Error_NoSuchModuleInAPackage",
            """
            #### package p
            #### script
            import p.nope
            """,
            "",
            "ModuleNotFoundError: No module named 'p.nope'");

        yield return Case(
            "Error_NoSuchModuleInAPackage_From",
            """
            #### package p
            #### script
            from p.nope import x
            """,
            "",
            "ModuleNotFoundError: No module named 'p.nope'");

        yield return Case(
            "Error_NoSuchModuleInTheMiddle",
            """
            #### package p
            #### script
            import p.nope.s
            """,
            "",
            "ModuleNotFoundError: No module named 'p.nope'");

        yield return Case(
            "Error_NotAPackage",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m.s
            """,
            "",
            "ModuleNotFoundError: No module named 'm.s'; 'm' is not a package");

        yield return Case(
            "Error_NotAPackage_Attribute",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m.x
            """,
            "",
            "ModuleNotFoundError: No module named 'm.x'; 'm' is not a package");

        yield return Case(
            "Error_NoSuchName",
            """
            #### module m
            x = 1
            y = 2
            #### script
            from m import nope
            """,
            "",
            "ImportError: cannot import name 'nope' from 'm' (unknown location)");

        yield return Case(
            "Error_NoSuchName_InAPackage",
            """
            #### package p
            #### script
            from p import nope
            """,
            "",
            "ImportError: cannot import name 'nope' from 'p' (unknown location)");

        yield return Case(
            "Error_NoSuchAttribute",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            m.nope
            """,
            "",
            "AttributeError: module 'm' has no attribute 'nope'");

        yield return Case(
            "Error_AttributeOfAnAttribute",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            m.x.nope
            """,
            "",
            "AttributeError: 'int' object has no attribute 'nope'");

        yield return Case(
            "Error_ErrorInAModulesFunction",
            """
            #### module m
            def f():
                return [][3]
            #### script
            import m
            m.f()
            """,
            "",
            "IndexError: list index out of range");

        yield return Case(
            "Error_Call",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            m()
            """,
            "",
            "TypeError: 'module' object is not callable");

        yield return Case(
            "Error_Add",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            m + 1
            """,
            "",
            "TypeError: unsupported operand type(s) for +: 'module' and 'int'");

        yield return Case(
            "Error_Iterate",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            for x in m:
                x
            """,
            "",
            "TypeError: 'module' object is not iterable");

        yield return Case(
            "Error_Subscript",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            m[0]
            """,
            "",
            "TypeError: 'module' object is not subscriptable");

        yield return Case(
            "Error_SubscriptAssign",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            m[0] = 1
            """,
            "",
            "TypeError: 'module' object does not support item assignment");

        yield return Case(
            "Error_Len",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            len(m)
            """,
            "",
            "TypeError: object of type 'module' has no len()");

        yield return Case(
            "Error_Negate",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            -m
            """,
            "",
            "TypeError: bad operand type for unary -: 'module'");

        yield return Case(
            "Error_In",
            """
            #### module m
            x = 1
            y = 2
            #### script
            import m
            1 in m
            """,
            "",
            "TypeError: argument of type 'module' is not iterable");
    }

    static IEnumerable<TestCaseData> EqualityCases()
    {
        yield return Case(
            "Equality_IsByIdentity",
            """
            #### module m
            x = 1
            y = 2
            #### module n
            x = 1
            y = 2
            #### script
            import m, n
            other = m
            log = [m == other, m != other, m == n, m != n, m == 1, m is other, m is n]
            """,
            "[True, False, False, True, False, True, False]",
            "");

        yield return Case(
            "Equality_InAList",
            """
            #### module m
            x = 1
            y = 2
            #### module n
            #### script
            import m, n
            log = [m in [1, m], n in [1, m]]
            """,
            "[True, False]",
            "");

        yield return Case(
            "Equality_Truth",
            """
            #### module m
            x = 1
            y = 2
            #### module empty
            #### script
            import m, empty
            log = [bool(m), bool(empty), not m]
            if empty:
                log.append('yes')
            """,
            "[True, True, False, 'yes']",
            "");
    }

    // Imports in a class body, private names in imports, and classes that a module defines.
    static IEnumerable<TestCaseData> ClassCases()
    {
        yield return Case(
            "Class_Import",
            """
            #### module m
            x = 1
            def f():
                return 2
            #### script
            class A:
                import m
                from m import x as y
                from m import f
                z = m.x + y
            log = [A.m.x, A.y, A.z, A.f(), A().y, A().m.x]
            """,
            "[1, 1, 2, 2, 1, 1]",
            "");

        yield return Case(
            "Class_ImportBindsNoGlobal",
            """
            #### module m
            x = 1
            #### script
            class A:
                import m
            log = [A.m.x]
            m
            """,
            "[1]",
            "NameError: name 'm' is not defined");

        yield return Case(
            "Class_ImportAs",
            """
            #### package p
            #### module p.sub
            v = 7
            #### script
            class A:
                import p.sub
                import p.sub as s
                w = p.sub.v + s.v
            log = [A.w, A.p.sub.v, A.s.v]
            """,
            "[14, 7, 7]",
            "");

        yield return Case(
            "Class_ImportRunsModuleOnce",
            """
            #### module m
            log.append('ran m')
            #### script
            log = []
            import m
            m.log = log
            #### script
            class A:
                import m
            class B:
                import m
            log.append(A.m is B.m)
            """,
            "[]",
            "NameError: name 'log' is not defined; NameError: name 'log' is not defined");

        yield return Case(
            "Class_ImportMissingModule",
            """
            #### module m
            x = 1
            #### script
            log = []
            class A:
                log.append('before')
                import missing
                log.append('after')
            #### script
            log.append('next')
            """,
            "['before', 'next']",
            "ModuleNotFoundError: No module named 'missing'; ");

        yield return Case(
            "Class_ImportInMethod",
            """
            #### module m
            x = 1
            #### script
            class A:
                def get(self):
                    import m
                    return m.x
            log = [A().get()]
            """,
            "[1]",
            "");

        yield return Case(
            "Class_ImportInIf",
            """
            #### module m
            x = 1
            #### module n
            x = 2
            #### script
            flag = False
            class A:
                if flag:
                    import m as chosen
                else:
                    import n as chosen
            log = [A.chosen.x]
            """,
            "[2]",
            "");

        yield return Case(
            "Class_ImportGlobalDeclared",
            """
            #### module m
            x = 1
            #### script
            class A:
                global m
                import m
            log = [m.x]
            A().m
            """,
            "[1]",
            "AttributeError: 'A' object has no attribute 'm'");

        yield return Case(
            "Class_PrivateImport",
            """
            #### module _A__mod
            v = 'mangled'
            #### module __mod
            v = 'plain'
            #### script
            class A:
                import __mod
                w = __mod.v
            log = [A.w, A._A__mod.v]
            """,
            "['mangled', 'mangled']",
            "");

        yield return Case(
            "Class_PrivateImportOfPackage",
            """
            #### package __pk
            #### module __pk.sub
            v = 1
            #### script
            class A:
                import __pk.sub
                w = __pk.sub.v
            log = [A.w, A._A__pk.sub.v]
            """,
            "[1, 1]",
            "");

        yield return Case(
            "Class_PrivateImportAlias",
            """
            #### package p
            #### module p.sub
            v = 3
            #### script
            class A:
                import p.sub as __al
                w = __al.v
            log = [A.w, A._A__al.v]
            """,
            "[3, 3]",
            "");

        yield return Case(
            "Class_PrivateFromImport",
            """
            #### module _A__m2
            _A__x = 'mangled attr'
            __x = 'plain attr'
            #### module __m2
            __x = 'plain module'
            #### script
            class A:
                from __m2 import __x as __y
                from __m2 import __x
            log = [A._A__y, A._A__x]
            """,
            "['mangled attr', 'mangled attr']",
            "");

        yield return Case(
            "Class_PrivateFromImportInMethod",
            """
            #### module _A__m2
            _A__x = 'mangled attr'
            #### script
            class A:
                def get(self):
                    from __m2 import __x
                    return __x
            log = [A().get()]
            """,
            "['mangled attr']",
            "");

        yield return Case(
            "Class_ModuleNameOfClassInModule",
            """
            #### module m
            class C:
                n = __name__
                def who(self):
                    return __name__
            #### script
            import m
            log = [m.C.__module__, m.C.n, m.C().who(), m.C.__qualname__, m.C.__name__]
            """,
            "['m', 'm', 'm', 'C', 'C']",
            "");

        yield return Case(
            "Class_ClassInModuleReadsModuleGlobals",
            """
            #### module m
            base = 10
            class C:
                v = base + 1
                def get(self):
                    return base + 2
            #### script
            base = 100
            from m import C
            log = [C.v, C().get()]
            """,
            "[11, 12]",
            "");

        yield return Case(
            "Class_TypeOfModule",
            """
            #### module m
            x = 1
            #### package p
            #### script
            import m
            import p
            log = [type(m).__name__, type(m) is type(p), m.__class__ is type(m), str(type(m))]
            """,
            "['module', True, True, \"<class 'module'>\"]",
            "");

        yield return Case(
            "Class_ModuleClassCannotBeAssigned",
            """
            #### module m
            x = 1
            #### script
            import m
            m.__class__ = 5
            """,
            "",
            "TypeError: __class__ must be set to a class, not 'int' object");

        yield return Case(
            "Class_ModuleTypeCannotBeCalled",
            """
            #### module m
            x = 1
            #### script
            import m
            log = [type(m).__name__]
            """,
            "['module']",
            "");

        yield return Case(
            "Class_FromImportOfModuleClass",
            """
            #### module m
            x = 1
            #### package p
            #### script
            from m import __class__ as t
            import m
            from p import __class__ as u
            log = [t is type(m), t.__name__, u is t]
            """,
            "[True, 'module', True]",
            "");

        yield return Case(
            "Class_ModuleClassBeforeItsVariable",
            """
            #### module m
            __class__ = 5
            #### script
            import m
            from m import __class__ as t
            log = [m.__class__ is type(m), t is type(m), t.__name__]
            """,
            "[True, True, 'module']",
            "");

        yield return Case(
            "Class_ModuleClassAssignedAClass",
            """
            #### module m
            x = 1
            #### script
            import m
            class A:
                pass
            log = []
            m.__class__ = A
            """,
            "[]",
            "TypeError: __class__ assignment only supported for mutable types or ModuleType subclasses");

        yield return Case(
            "Class_ModuleOtherAttributeAssigned",
            """
            #### module m
            x = 1
            #### script
            import m
            m.__klass__ = 5
            m._class__x = 6
            log = [m.__klass__, m._class__x, m.x]
            """,
            "[5, 6, 1]",
            "");

    }

    // A set literal holding the text of a name that a from statement imports, or of a private name
    // an import statement uses. See SetLiteralInterningTests.
    static IEnumerable<TestCaseData> SetLiteralCases()
    {
        yield return Case(
            "SetLiteral_FromImportThenALiteralOfTheName",
            """
            #### module mod
            alpha = 1
            beta = 2
            #### script
            from mod import alpha
            log = [list({3, 'alpha', 11})]
            """,
            "[[3, 'alpha', 11]]",
            "");

        yield return Case(
            "SetLiteral_LiteralThenTheFromImport",
            """
            #### module mod
            alpha = 1
            beta = 2
            #### script
            x = list({3, 'alpha', 11})
            from mod import alpha
            log = [x]
            """,
            "[[11, 'alpha', 3]]",
            "");

        yield return Case(
            "SetLiteral_FromImportWithAsLiteralOfTheImportedName",
            """
            #### module mod
            alpha = 1
            beta = 2
            #### script
            from mod import alpha as gamma
            log = [list({3, 'alpha', 11})]
            """,
            "[[3, 'alpha', 11]]",
            "");

        yield return Case(
            "SetLiteral_FromImportWithAsLiteralOfTheAlias",
            """
            #### module mod
            alpha = 1
            beta = 2
            #### script
            from mod import alpha as gamma
            log = [list({1, 'gamma', 7})]
            """,
            "[[1, 7, 'gamma']]",
            "");

        yield return Case(
            "SetLiteral_ImportOfAModuleLiteralOfItsName",
            """
            #### module mod
            alpha = 1
            beta = 2
            #### script
            import mod
            log = [list({3, 'mod', 11})]
            """,
            "[[11, 'mod', 3]]",
            "");

        yield return Case(
            "SetLiteral_FromImportInAFunctionLiteralAfterIt",
            """
            #### module mod
            alpha = 1
            beta = 2
            #### script
            def f():
                from mod import beta
                return list({3, 'beta', 11})
            log = [f()]
            """,
            "[[3, 11, 'beta']]",
            "");

        yield return Case(
            "SetLiteral_PrivateFromImportInAClassBodyLiteralAfter",
            """
            #### module mq
            _A__pv = 1
            #### module _A__pv
            u = 1
            #### script
            class A:
                from mq import __pv
                x = list({2, '_A__pv', 7})
            log = [A.x]
            """,
            "[[2, 7, '_A__pv']]",
            "");

        yield return Case(
            "SetLiteral_PrivateFromImportInAMethodLiteralAfter",
            """
            #### module mq
            _A__pv = 1
            #### module _A__pv
            u = 1
            #### script
            class A:
                def m(self):
                    from mq import __pv
                    return list({2, '_A__pv', 7})
            log = [A().m()]
            """,
            "[[2, 7, '_A__pv']]",
            "");

        yield return Case(
            "SetLiteral_PrivateImportInAMethodLiteralAfter",
            """
            #### module mq
            _A__pv = 1
            #### module _A__pv
            u = 1
            #### script
            class A:
                def m(self):
                    import __pv
                    return list({2, '_A__pv', 7})
            log = [A().m()]
            """,
            "[[2, 7, '_A__pv']]",
            "");

        yield return Case(
            "SetLiteral_PrivateFromImportInAClassLiteralOfTheWrittenName",
            """
            #### module mq
            _A__pv = 1
            #### module _A__pv
            u = 1
            #### script
            class A:
                from mq import __pv
                x = list({3, '__pv', 11})
            log = [A.x]
            """,
            "[[3, 11, '__pv']]",
            "");

        yield return Case(
            "SetLiteral_PrivateAliasOfAnImportInAMethod",
            """
            #### module mq
            _A__pv = 1
            #### module _A__pv
            u = 1
            #### script
            class A:
                def m(self):
                    import mq as __pv
                    return list({2, '_A__pv', 7})
            log = [A().m()]
            """,
            "[[2, '_A__pv', 7]]",
            "");

        yield return Case(
            "SetLiteral_FromAPrivatelyNamedModuleInAMethodLiteralAfter",
            """
            #### module mq
            _A__pv = 1
            #### module _A__pv
            u = 1
            #### script
            class A:
                def m(self):
                    from __pv import u
                    return list({2, '_A__pv', 7})
            log = [A().m()]
            """,
            "[[2, 7, '_A__pv']]",
            "");

        yield return Case(
            "SetLiteral_FromAPrivatelyNamedModuleInAClassBodyLiteralInALaterFunction",
            """
            #### module mq
            _A__pv = 1
            #### module _A__pv
            u = 1
            #### script
            class A:
                from __pv import u
            def late():
                return list({2, '_A__pv', 7})
            log = [late()]
            """,
            "[[2, 7, '_A__pv']]",
            "");
    }

    #endregion
}
