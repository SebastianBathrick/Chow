using Chow;
using Chow.Interpreter.Exceptions;

namespace Chow.Tests.UnitTests;

/// <summary>
/// The host's side of modules and packages. What import statements do in scripts is in ModuleTests.
/// </summary>
[TestFixture]
public class ChowModuleTests
{
    #region Variables

    [Test]
    public void Indexer_VariableSetByTheHost_IsAnAttributeInScripts()
    {
        var scope = new ChowScope { ["player"] = new ChowModule { ["health"] = 100L } };

        var result = ChowEngine.Run("import player\nplayer.health = player.health - 30\nplayer.health", scope);

        Assert.Multiple(() =>
        {
            Assert.That(result == 70L, Is.True);
            Assert.That(((ChowModule)scope["player"])["health"] == 70L, Is.True);
        });
    }

    [Test]
    public void Indexer_VariableOfTheModulesCode_IsThereOnceItRan()
    {
        var module = new ChowModule(ChowEngine.Compile("x = 5"));
        var scope = new ChowScope { ["m"] = module };

        Assert.That(module.TryGetValue("x", out _), Is.False);

        ChowEngine.Run("import m", scope);

        Assert.That(module["x"] == 5L, Is.True);
    }

    [Test]
    public void Import_VariablesSetByTheHost_AreThereForTheModulesCode()
    {
        var scope = new ChowScope
        {
            ["m"] = new ChowModule(ChowEngine.Compile("y = x * 2")) { ["x"] = 5L }
        };

        Assert.That(ChowEngine.Run("import m\nm.y", scope) == 10L, Is.True);
    }

    [Test]
    public void AddFunction_OnAModule_IsCallableAsAnAttribute()
    {
        var logged = new List<string>();
        var unity = new ChowModule();
        unity.AddFunction("log", text => logged.Add(text.ToString()));

        ChowEngine.Run("import unity\nunity.log('hi')", new ChowScope { ["unity"] = unity });

        Assert.That(logged, Is.EqualTo(new[] { "hi" }));
    }

    [Test]
    public void CallSelf_FunctionOfAModule_UsesTheModulesVariables()
    {
        var module = new ChowModule(ChowEngine.Compile("n = 0\ndef bump():\n    global n\n    n = n + 1\n    return n"));
        ChowEngine.Run("import m\nm.bump()", new ChowScope { ["m"] = module });

        Assert.Multiple(() =>
        {
            Assert.That(module["bump"].CallSelf() == 2L, Is.True);
            Assert.That(module["n"] == 2L, Is.True);
        });
    }

    // The import runs in a call from the host, with no script underneath.
    [Test]
    public void CallSelf_FunctionThatImports_LoadsTheModule()
    {
        var scope = new ChowScope { ["m"] = new ChowModule(ChowEngine.Compile("x = 5\nx")) };
        ChowEngine.Run("def f(n):\n    import m\n    from m import x\n    return m.x + x + n", scope);

        Assert.Multiple(() =>
        {
            Assert.That(scope["f"].CallSelf(1L) == 11L, Is.True);
            Assert.That(scope["f"].CallSelf(2L) == 12L, Is.True);
        });
    }

    #endregion

    #region Names and Visibility

    [Test]
    public void Indexer_AddedModule_IsHiddenFromScriptsUntilImported()
    {
        var scope = new ChowScope { ["m"] = new ChowModule() };

        Assert.Multiple(() =>
        {
            Assert.That(scope.Length, Is.EqualTo(0));
            Assert.That(scope.TryGetValue("m", out _), Is.True);
            Assert.Throws<UndefinedNameException>(() => ChowEngine.Run("m", scope));
        });
        Assert.That(ChowEngine.Run("import m\nstr(m)", scope).ToString(), Is.EqualTo("<module 'm'>"));
    }

    [Test]
    public void Indexer_ModuleInAPackage_IsNamedAfterBoth()
    {
        var game = new ChowPackage("game") { ["player"] = new ChowModule(), ["ui"] = new ChowPackage("other") };
        ((ChowPackage)game["ui"])["menu"] = new ChowModule();

        Assert.Multiple(() =>
        {
            Assert.That(((ChowModule)game["player"])["__name__"].ToString(), Is.EqualTo("game.player"));
            Assert.That(((ChowModule)game["player"])["__package__"].ToString(), Is.EqualTo("game"));
            Assert.That(((ChowModule)game["ui"])["__name__"].ToString(), Is.EqualTo("game.ui"));
            Assert.That(((ChowModule)((ChowModule)game["ui"])["menu"]).ToString(), Is.EqualTo("<module 'game.ui.menu'>"));
        });
    }

    // The package's modules were named before it was.
    [Test]
    public void Import_PackageAddedUnderAnotherName_RenamesWhatIsInIt()
    {
        var scope = new ChowScope { ["game"] = new ChowPackage("draft") { ["player"] = new ChowModule() } };

        var result = ChowEngine.Run("import game.player\ngame.player.__name__ + ' ' + game.player.__package__", scope);

        Assert.That(result.ToString(), Is.EqualTo("game.player game"));
    }

    [Test]
    public void Indexer_AnotherValueUnderAModulesName_TakesItAway()
    {
        var scope = new ChowScope { ["m"] = new ChowModule() };
        scope["m"] = 5L;

        Assert.Multiple(() =>
        {
            Assert.That(ChowEngine.Run("m", scope) == 5L, Is.True);
            Assert.Throws<ModuleNotFoundException>(() => ChowEngine.Run("import m", scope));
        });
    }

    [Test]
    public void Indexer_ModuleUnderAVariablesName_TakesItsPlace()
    {
        var scope = new ChowScope { ["m"] = 5L };
        scope["m"] = new ChowModule { ["x"] = 1L };

        Assert.Multiple(() =>
        {
            Assert.Throws<UndefinedNameException>(() => ChowEngine.Run("m", scope));
            Assert.That(ChowEngine.Run("import m\nm.x", scope) == 1L, Is.True);
        });
    }

    [Test]
    public void Indexer_AnotherModuleUnderTheSameName_IsTheOneImported()
    {
        var scope = new ChowScope { ["m"] = new ChowModule { ["x"] = 1L } };
        ChowEngine.Run("import m", scope);

        scope["m"] = new ChowModule { ["x"] = 2L };

        Assert.That(ChowEngine.Run("import m\nm.x", scope) == 2L, Is.True);
    }

    [TestCase("")]
    [TestCase("a.b")]
    public void ModuleNames_ThatNoImportCouldSay_Throw(string name)
    {
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentException>(() => _ = new ChowPackage(name));
            Assert.Throws<ArgumentException>(() => new ChowScope()[name] = new ChowModule());
        });
    }

    [Test]
    public void Indexer_PackageInsideItself_Throws()
    {
        var outer = new ChowPackage("outer");
        var inner = new ChowPackage("inner");
        outer["inner"] = inner;

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentException>(() => outer["again"] = outer);
            Assert.Throws<ArgumentException>(() => inner["outer"] = outer);
        });
    }

    [Test]
    public void Constructors_NullProgram_Throw()
    {
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => _ = new ChowModule((ChowProgram)null!));
            Assert.Throws<ArgumentNullException>(() => _ = new ChowPackage("p", null!));
            Assert.Throws<ArgumentException>(() => _ = new ChowPackage(null!));
        });
    }

    [Test]
    public void ToString_ModuleWithAFile_ShowsIt()
    {
        var scope = new ChowScope { ["m"] = new ChowModule { ["__file__"] = "mods/m.py" } };

        // Python: str() of a types.ModuleType('m') with this __file__.
        Assert.That(scope["m"].ToString(), Is.EqualTo("<module 'm' from 'mods/m.py'>"));
    }

    #endregion

    #region Conversions

    [Test]
    public void Conversion_FromAPackagesObject_GivesAPackage()
    {
        var scope = new ChowScope { ["game"] = new ChowPackage("game"), ["m"] = new ChowModule() };

        ChowModule game = scope["game"];
        ChowModule module = scope["m"];

        Assert.Multiple(() =>
        {
            Assert.That(game, Is.InstanceOf<ChowPackage>());
            Assert.That(module, Is.Not.InstanceOf<ChowPackage>());
            Assert.That(scope["m"].IsScope, Is.True);
        });
    }

    [Test]
    public void Conversion_FromSomethingElse_Throws()
    {
        ChowObject number = 5L;
        ChowObject plainScope = new ChowScope();
        ChowObject module = new ChowModule();

        Assert.Multiple(() =>
        {
            Assert.Throws<InvalidCastException>(() => _ = (ChowModule)number);
            Assert.Throws<InvalidCastException>(() => _ = (ChowModule)plainScope);
            Assert.Throws<InvalidCastException>(() => _ = (ChowPackage)module);
            Assert.That((ChowModule)(ChowObject)null!, Is.Null);
            Assert.That((ChowPackage)(ChowObject)null!, Is.Null);
        });
    }

    #endregion

    #region Where Imports Search

    [Test]
    public void Import_FromAModuleInAPackage_SearchesTheOutermostScope()
    {
        var game = new ChowPackage("game")
        {
            ["combat"] = new ChowModule(ChowEngine.Compile("import unity\nx = unity.x"))
        };
        var scope = new ChowScope { ["game"] = game, ["unity"] = new ChowModule { ["x"] = 3L } };

        Assert.That(ChowEngine.Run("from game.combat import x\nx", scope) == 3L, Is.True);
    }

    // The order the host puts things together in makes no difference.
    [Test]
    public void Import_PackageAddedToTheScopeFirst_FindsTheSame()
    {
        var game = new ChowPackage("game");
        var scope = new ChowScope { ["game"] = game };
        game["combat"] = new ChowModule(ChowEngine.Compile("import unity\nx = unity.x"));
        scope["unity"] = new ChowModule { ["x"] = 3L };

        Assert.That(ChowEngine.Run("from game.combat import x\nx", scope) == 3L, Is.True);
    }

    [Test]
    public void Import_ModuleSharedByTwoScopes_RunsOnceAndIsBoundInBoth()
    {
        var runs = 0;
        var shared = new ChowModule(ChowEngine.Compile("tick()\nx = 0"));
        shared.AddFunction("tick", () => { runs++; });
        var first = new ChowScope { ["shared"] = shared };
        var second = new ChowScope { ["shared"] = shared };

        ChowEngine.Run("import shared\nshared.x = 5", first);
        var result = ChowEngine.Run("import shared\nshared.x", second);

        Assert.Multiple(() =>
        {
            Assert.That(runs, Is.EqualTo(1));
            Assert.That(result == 5L, Is.True);
        });
    }

    [Test]
    public void Import_ModuleSharedByTwoPackages_BecomesAnAttributeOfBoth()
    {
        var shared = new ChowModule { ["x"] = 5L };
        var scope = new ChowScope
        {
            ["p"] = new ChowPackage("p") { ["shared"] = shared },
            ["q"] = new ChowPackage("q") { ["other"] = shared }
        };

        var result = ChowEngine.Run("import p.shared, q.other\n[p.shared.x, q.other.x, p.shared is q.other]", scope);

        Assert.That(result.ToString(), Is.EqualTo("[5, 5, True]"));
    }

    [Test]
    public void Import_ModulesFromOneProgram_AreSeparate()
    {
        var program = ChowEngine.Compile("x = 0");
        var scope = new ChowScope { ["a"] = new ChowModule(program), ["b"] = new ChowModule(program) };

        var result = ChowEngine.Run("import a, b\na.x = 5\n[a.x, b.x]", scope);

        Assert.That(result.ToString(), Is.EqualTo("[5, 0]"));
    }

    #endregion

    #region Running a Module

    [Test]
    public void Run_Module_ReturnsItsLastExpression()
    {
        var module = new ChowModule(ChowEngine.Compile("x = 5\nx * 2"));

        Assert.Multiple(() =>
        {
            Assert.That(ChowEngine.Run(module) == 10L, Is.True);
            Assert.That(module["x"] == 5L, Is.True);
        });
    }

    [Test]
    public void Run_ModuleWithNoCode_ReturnsNone()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ChowEngine.Run(new ChowModule()).IsNone, Is.True);
            Assert.That(ChowEngine.Run(new ChowPackage("game")).IsNone, Is.True);
        });
    }

    [Test]
    public void Run_NullModule_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ChowEngine.Run((ChowModule)null!));
    }

    [Test]
    public void Run_Package_RunsItsCodeAndThenItsMainModule()
    {
        var log = new ChowList();
        var game = new ChowPackage("game", ChowEngine.Compile("log.append([__name__, __package__])\nx = 1"))
        {
            ["log"] = log,
            ["__main__"] = new ChowModule(ChowEngine.Compile(
                "import game\ngame.log.append([__name__, __package__, game.x])\n'result'"))
        };

        var result = ChowEngine.Run(game);

        Assert.Multiple(() =>
        {
            Assert.That(result.ToString(), Is.EqualTo("result"));
            // Python: python -m game
            Assert.That(log.ToString(), Is.EqualTo("[['game', 'game'], ['__main__', 'game', 1]]"));
            Assert.That(ChowEngine.Run("import game\n[game.x]", new ChowScope { ["game"] = game }).ToString(), Is.EqualTo("[1]"));
        });
    }

    // Unlike an import, which runs the code only the first time.
    [Test]
    public void Run_PackageTwice_RunsItsCodeTwiceAndWhatItImportsOnce()
    {
        var runs = new List<string>();
        var game = new ChowPackage("game", ChowEngine.Compile("run('game')\nimport game.player"))
        {
            ["player"] = new ChowModule(ChowEngine.Compile("run('player')")),
            ["__main__"] = new ChowModule(ChowEngine.Compile("run('main')"))
        };
        Action<ChowObject> run = name => runs.Add(name.ToString());
        game.AddFunction("run", run);
        ((ChowModule)game["player"]).AddFunction("run", run);
        ((ChowModule)game["__main__"]).AddFunction("run", run);

        ChowEngine.Run(game);
        ChowEngine.Run(game);

        Assert.That(runs, Is.EqualTo(new[] { "game", "player", "main", "game", "main" }));
    }

    [Test]
    public void Run_Package_ModulesSearchTheScopeItWasAddedTo()
    {
        var game = new ChowPackage("game")
        {
            ["__main__"] = new ChowModule(ChowEngine.Compile("import unity\nunity.x"))
        };
        _ = new ChowScope { ["game"] = game, ["unity"] = new ChowModule { ["x"] = 3L } };

        Assert.That(ChowEngine.Run(game) == 3L, Is.True);
    }

    [Test]
    public void Run_ModuleThatFails_CanBeImportedLater()
    {
        var module = new ChowModule(ChowEngine.Compile("x = 1 / divisor")) { ["divisor"] = 0L };
        var scope = new ChowScope { ["m"] = module };

        Assert.Throws<ZeroDivisionException>(() => ChowEngine.Run(module));
        module["divisor"] = 4L;

        Assert.That(ChowEngine.Run("import m\nm.x", scope) == 0.25, Is.True);
    }

    [Test]
    public void Run_ModuleThatRan_CountsAsImported()
    {
        var module = new ChowModule(ChowEngine.Compile("n = n + 1")) { ["n"] = 0L };

        ChowEngine.Run(module);

        Assert.That(ChowEngine.Run("import m\nm.n", new ChowScope { ["m"] = module }) == 1L, Is.True);
    }

    [Test]
    public void Run_ScriptThatImports_KeepsItsOwnResult()
    {
        var scope = new ChowScope { ["m"] = new ChowModule(ChowEngine.Compile("'from the module'")) };

        Assert.That(ChowEngine.Run("40 + 2\nimport m", scope) == 42L, Is.True);
    }

    #endregion

    #region Failed Imports

    [Test]
    public void Import_ModuleThatFails_KeepsWhatTheHostSet()
    {
        var module = new ChowModule(ChowEngine.Compile("extra = 1\nx = 5\n1 / divisor")) { ["x"] = 1L, ["divisor"] = 0L };
        var scope = new ChowScope { ["m"] = module };

        Assert.Throws<ZeroDivisionException>(() => ChowEngine.Run("import m", scope));

        Assert.Multiple(() =>
        {
            Assert.That(module["x"] == 1L, Is.True);
            Assert.That(module.TryGetValue("extra", out _), Is.False);
        });
        module["divisor"] = 1L;
        Assert.That(ChowEngine.Run("import m\nm.x", scope) == 5L, Is.True);
    }

    // An exception from the host's own code ends the import like a script's error does.
    [Test]
    public void Import_HostFunctionThatThrows_LetsTheNextImportStartAgain()
    {
        var fail = true;
        var module = new ChowModule(ChowEngine.Compile("load()\nx = 5"));
        module.AddFunction("load", () =>
        {
            if (fail)
            {
                throw new InvalidOperationException("not yet");
            }
        });
        var scope = new ChowScope { ["m"] = module };

        Assert.Throws<InvalidOperationException>(() => ChowEngine.Run("import m", scope));
        fail = false;

        Assert.That(ChowEngine.Run("import m\nm.x", scope) == 5L, Is.True);
    }

    // The host gets hold of the module and runs it while its import is waiting for the host.
    [Test]
    public void Run_ModuleThatIsBeingImported_LeavesTheImportUnfinished()
    {
        var module = new ChowModule(ChowEngine.Compile("n = n + 1\nif n == 1:\n    again()\nx = n"));
        var scope = new ChowScope { ["m"] = module };
        module["n"] = 0L;
        module.AddFunction("again", () => { ChowEngine.Run(module); });

        var result = ChowEngine.Run("import m\n[m.n, m.x]", scope);

        Assert.That(result.ToString(), Is.EqualTo("[2, 2]"));
    }

    #endregion

    #region Settings

    [Test]
    public void Import_RunThatExcludesBuiltIns_ExcludesThemFromItsModules()
    {
        var scope = new ChowScope { ["m"] = new ChowModule(ChowEngine.Compile("x = len([1])")) };
        var settings = new ChowRunSettings().WithExcludeBuiltIns();

        var exception = Assert.Throws<UndefinedNameException>(() => ChowEngine.Run("import m", scope, settings));

        Assert.That(exception!.Message, Is.EqualTo("NameError: name 'len' is not defined on line 1 in m"));
    }

    [Test]
    public void Import_ModuleOfARestrictedScope_StaysRestrictedElsewhere()
    {
        var module = new ChowModule(ChowEngine.Compile("def f():\n    return len([1])"));
        ChowEngine.Run("import m", new ChowScope { ["m"] = module }, new ChowRunSettings().WithExcludeBuiltIns());

        Assert.Throws<UndefinedNameException>(() => ChowEngine.Run("import m\nm.f()", new ChowScope { ["m"] = module }));
    }

    [Test]
    public void Run_PackageWithoutBuiltIns_AppliesToItsMainModule()
    {
        var game = new ChowPackage("game") { ["__main__"] = new ChowModule(ChowEngine.Compile("len([1])")) };

        Assert.Throws<UndefinedNameException>(() => ChowEngine.Run(game, new ChowRunSettings().WithExcludeBuiltIns()));
        Assert.Throws<ArgumentException>(() => ChowEngine.Run(game));
    }

    [Test]
    public void Import_ModulesCode_PrintsToTheRunsConsole()
    {
        var output = new StringWriter();
        var scope = new ChowScope { ["m"] = new ChowModule(ChowEngine.Compile("print('hi')")) };

        ChowEngine.Run("import m", scope, new ChowRunSettings().WithConsole(ChowConsole.Create(output)));

        Assert.That(output.ToString().TrimEnd(), Is.EqualTo("hi"));
    }

    // The module's settings are the scope's, not a copy of what they were when it was imported.
    [Test]
    public void CallSelf_FunctionOfAModule_UsesTheSettingsOfItsImportersLatestRun()
    {
        var module = new ChowModule(ChowEngine.Compile("def f(n):\n    if n == 0:\n        return 0\n    return f(n - 1)"));
        var scope = new ChowScope { ["m"] = module };
        ChowEngine.Run("import m", scope, new ChowRunSettings().WithMaxRecursionDepth(10));
        Assert.Throws<RecursionException>(() => module["f"].CallSelf(50L));

        ChowEngine.Run("1", scope, new ChowRunSettings().WithMaxRecursionDepth(100));

        Assert.That(module["f"].CallSelf(50L) == 0L, Is.True);
    }

    #endregion

    #region Error Locations

    [Test]
    public void Error_InAModulesCode_NamesTheModuleAndItsLine()
    {
        var game = new ChowPackage("game") { ["combat"] = new ChowModule(ChowEngine.Compile("x = 1\n\nx = nope")) };

        var exception = Assert.Throws<UndefinedNameException>(
            () => ChowEngine.Run("import game.combat", new ChowScope { ["game"] = game }));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.LineNumber, Is.EqualTo(3));
            Assert.That(exception.ModuleName, Is.EqualTo("game.combat"));
            Assert.That(exception.Message, Is.EqualTo("NameError: name 'nope' is not defined on line 3 in game.combat"));
        });
    }

    [Test]
    public void Error_InAModulesFunction_NamesTheModuleAndNotTheCaller()
    {
        var scope = new ChowScope { ["m"] = new ChowModule(ChowEngine.Compile("def f():\n    return [][3]")) };

        var exception = Assert.Throws<IndexException>(() => ChowEngine.Run("import m\n\n\n\nm.f()", scope));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.LineNumber, Is.EqualTo(2));
            Assert.That(exception.ModuleName, Is.EqualTo("m"));
        });
    }

    [Test]
    public void Error_InTheScript_NamesNoModule()
    {
        var scope = new ChowScope { ["m"] = new ChowModule() };

        var exception = Assert.Throws<AttributeException>(() => ChowEngine.Run("import m\nm.nope", scope));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.ModuleName, Is.Null);
            Assert.That(exception.Message, Is.EqualTo("AttributeError: module 'm' has no attribute 'nope' on line 2"));
        });
    }

    // The error passes through two runs, and keeps the place it came from.
    [Test]
    public void Error_ThroughAHostFunction_KeepsItsOwnLocation()
    {
        var inner = new ChowScope { ["inner"] = new ChowModule(ChowEngine.Compile("\n\nnope")) };
        var outer = new ChowModule(ChowEngine.Compile("run()"));
        outer.AddFunction("run", () => { ChowEngine.Run("import inner", inner); });
        var plain = new ChowModule(ChowEngine.Compile("run()"));
        plain.AddFunction("run", () => { ChowEngine.Run("\nnope", new ChowScope()); });
        var scope = new ChowScope { ["outer"] = outer, ["plain"] = plain };

        Assert.Multiple(() =>
        {
            Assert.That(
                Assert.Throws<UndefinedNameException>(() => ChowEngine.Run("import outer", scope))!.Message,
                Is.EqualTo("NameError: name 'nope' is not defined on line 3 in inner"));
            Assert.That(
                Assert.Throws<UndefinedNameException>(() => ChowEngine.Run("import plain", scope))!.Message,
                Is.EqualTo("NameError: name 'nope' is not defined on line 2"));
        });
    }

    #endregion

    // Imports run as frames of one loop, so a long chain of them needs none of the host's stack.
    [Test]
    public void Import_LongChainOfModules_DoesNotUseTheHostsStack()
    {
        const long count = 5000;
        var scope = new ChowScope { [$"m{count}"] = new ChowModule { ["x"] = 0L } };

        for (var i = 0L; i < count; i++)
        {
            scope[$"m{i}"] = new ChowModule(ChowEngine.Compile($"from m{i + 1} import x\nx = x + 1"));
        }

        Assert.That(ChowEngine.Run("from m0 import x\nx", scope) == count, Is.True);
    }
}
