using System.Text;
using Chow.Interpreter.Exceptions;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Covers <see cref="ChowConsole"/> and <see cref="ChowRunSettings.WithConsole"/>: what a host's
/// console receives from <c>print</c>, <c>input</c> and <c>clear</c>, which console a call reaches,
/// and the consoles the library provides.
/// </summary>
[TestFixture]
public class ChowConsoleTests
{
    #region Helpers

    // A host's own console overriding every member, which records each call it receives.
    sealed class RecordingConsole : ChowConsole
    {
        readonly Queue<string?> _lines = new();

        public List<string> Calls { get; } = [];

        public RecordingConsole(params string?[] lines)
        {
            foreach (var line in lines)
            {
                _lines.Enqueue(line);
            }
        }

        public override void Write(string text)
        {
            Calls.Add("write:" + text);
        }

        public override string? ReadLine(string prompt)
        {
            Calls.Add("read:" + prompt);
            return _lines.Count > 0 ? _lines.Dequeue() : null;
        }

        public override void Clear()
        {
            Calls.Add("clear");
        }
    }

    // A host's own console overriding only what it must.
    sealed class WriteOnlyConsole : ChowConsole
    {
        public StringBuilder Text { get; } = new();

        public override void Write(string text)
        {
            Text.Append(text);
        }
    }

    sealed class CallbackConsole(Action onWrite) : ChowConsole
    {
        public override void Write(string text)
        {
            onWrite();
        }
    }

    static ChowRunSettings With(ChowConsole console)
    {
        return new ChowRunSettings().WithConsole(console);
    }

    // A writer of a host's own, which records each call made on it.
    sealed class RecordingWriter : TextWriter
    {
        public List<string> Calls { get; } = [];

        public override Encoding Encoding => Encoding.Unicode;

        public override void Write(string? value)
        {
            Calls.Add($"Write(\"{value}\")");
        }

        public override void Write(char value)
        {
            Calls.Add($"Write('{value}')");
        }

        public override void WriteLine()
        {
            Calls.Add("WriteLine()");
        }
    }

    // A writer of a host's own, which runs an action at the end of each printed line.
    sealed class CallbackWriter(Action onWriteLine) : TextWriter
    {
        public override Encoding Encoding => Encoding.Unicode;

        public override void Write(string? value)
        {
        }

        public override void Write(char value)
        {
        }

        public override void WriteLine()
        {
            onWriteLine();
        }
    }

    static StringWriter WriterEndingLinesWith(string newLine)
    {
        return new StringWriter { NewLine = newLine };
    }

    // Runs an action with System.Console redirected, and returns what was written to it.
    // Console.SetOut and SetIn are process-wide, which is safe here because the tests don't run
    // in parallel.
    static string CaptureSystemConsole(Action action, string input = "", TextWriter? output = null)
    {
        var originalOut = Console.Out;
        var originalIn = Console.In;
        output ??= WriterEndingLinesWith("\n");

        try
        {
            Console.SetOut(output);
            Console.SetIn(new StringReader(input));
            action();
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetIn(originalIn);
        }

        return output.ToString() ?? string.Empty;
    }

    #endregion

    #region Settings

    [Test]
    public void Console_DefaultSettings_IsDefaultConsole()
    {
        Assert.Multiple(() =>
        {
            Assert.That(default(ChowRunSettings).Console, Is.SameAs(ChowConsole.Default));
            Assert.That(new ChowRunSettings().Console, Is.SameAs(ChowConsole.Default));
        });
    }

    [Test]
    public void WithConsole_Null_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new ChowRunSettings().WithConsole(null!));
    }

    [Test]
    public void WithMethods_KeepConsoleAndOtherSettings()
    {
        var console = new RecordingConsole();
        var settings = new ChowRunSettings().WithMaxRecursionDepth(5).WithExcludeBuiltIns().WithConsole(console);

        Assert.Multiple(() =>
        {
            Assert.That(settings.Console, Is.SameAs(console));
            Assert.That(settings.MaxRecursionDepth, Is.EqualTo(5));
            Assert.That(settings.ExcludeBuiltIns, Is.True);
            Assert.That(settings.WithMaxRecursionDepth(7).Console, Is.SameAs(console));
            Assert.That(settings.WithExcludeBuiltIns(false).Console, Is.SameAs(console));
        });
    }

    #endregion

    #region Print

    // print hands a host's console its whole line in one call, ending with "\n". The text of each
    // line is what Python 3.11 writes for the same call.
    [TestCase("print()", "\n")]
    [TestCase("print(1)", "1\n")]
    [TestCase("print('a', 1)", "a 1\n")]
    [TestCase("print('a', 2, [3, 'b'], None)", "a 2 [3, 'b'] None\n")]
    [TestCase("print('two\\nlines')", "two\nlines\n")]
    [TestCase("print('')", "\n")]
    public void Print_HostConsole_WritesWholeLineInOneCall(string sourceCode, string expectedText)
    {
        var console = new RecordingConsole();

        ChowEngine.Run(sourceCode, settings: With(console));

        Assert.That(console.Calls, Is.EqualTo(new[] { "write:" + expectedText }));
    }

    [Test]
    public void Print_HostConsole_WritesNothingToSystemConsole()
    {
        var console = new RecordingConsole();

        var systemOutput = CaptureSystemConsole(() => ChowEngine.Run("print('hidden')", settings: With(console)));

        Assert.That(systemOutput, Is.Empty);
    }

    [Test]
    public void Print_ReturnsNone()
    {
        var result = ChowEngine.Run("print(1)", settings: With(new RecordingConsole()));

        Assert.That(result.IsNone, Is.True);
    }

    #endregion

    #region Input

    [Test]
    public void Input_HostConsole_GetsPromptAndReturnsItsLine()
    {
        var console = new RecordingConsole("Ada");

        var result = ChowEngine.Run("input('name? ')", settings: With(console));

        Assert.Multiple(() =>
        {
            Assert.That(result.ToString(), Is.EqualTo("Ada"));

            // The prompt goes to ReadLine only: the console decides how to show it.
            Assert.That(console.Calls, Is.EqualTo(new[] { "read:name? " }));
        });
    }

    [Test]
    public void Input_NoPrompt_PassesEmptyString()
    {
        var console = new RecordingConsole("Ada");

        ChowEngine.Run("input()", settings: With(console));

        Assert.That(console.Calls, Is.EqualTo(new[] { "read:" }));
    }

    // Python 3.11 writes str(prompt) for a prompt that isn't a string.
    [Test]
    public void Input_PromptIsNotAString_PassesItsStr()
    {
        var console = new RecordingConsole("Ada");

        ChowEngine.Run("input([1, 'a'])", settings: With(console));

        Assert.That(console.Calls, Is.EqualTo(new[] { "read:[1, 'a']" }));
    }

    // CPython raises EOFError here. Chow returns an empty string, as docs/CPYTHON_DIFFERENCES.md lists.
    [Test]
    public void Input_ConsoleAtEndOfInput_ReturnsEmptyString()
    {
        var console = new RecordingConsole();

        var result = ChowEngine.Run("input('more? ')", settings: With(console));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsString, Is.True);
            Assert.That(result.ToString(), Is.Empty);
        });
    }

    [Test]
    public void Input_ConsoleWithoutReadLine_WritesPromptAndReturnsEmptyString()
    {
        var console = new WriteOnlyConsole();

        var result = ChowEngine.Run("print('a')\ninput('name? ')", settings: With(console));

        Assert.Multiple(() =>
        {
            Assert.That(result.ToString(), Is.Empty);
            Assert.That(console.Text.ToString(), Is.EqualTo("a\nname? "));
        });
    }

    [Test]
    public void Input_ConsoleWithoutReadLineAndNoPrompt_WritesNothing()
    {
        var console = new WriteOnlyConsole();

        ChowEngine.Run("input()", settings: With(console));

        Assert.That(console.Text.ToString(), Is.Empty);
    }

    #endregion

    #region Clear

    [Test]
    public void Clear_HostConsole_CallsClear()
    {
        var console = new RecordingConsole();

        var result = ChowEngine.Run("print(1)\nclear()", settings: With(console));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsNone, Is.True);
            Assert.That(console.Calls, Is.EqualTo(new[] { "write:1\n", "clear" }));
        });
    }

    [Test]
    public void Clear_ConsoleWithoutClear_DoesNothing()
    {
        var console = new WriteOnlyConsole();

        ChowEngine.Run("print(1)\nclear()\nprint(2)", settings: With(console));

        Assert.That(console.Text.ToString(), Is.EqualTo("1\n2\n"));
    }

    #endregion

    #region Argument Counts

    // The argument count is checked before the console is reached. Messages from Python 3.11,
    // except clear's, which is Chow's own function.
    [TestCase("input(1, 2)", "TypeError: input expected at most 1 argument, got 2 on line 1")]
    [TestCase("clear(1)", "TypeError: clear() takes no arguments (1 given) on line 1")]
    public void ConsoleBuiltIn_WrongArgumentCount_ThrowsBeforeReachingConsole(string sourceCode, string expectedMessage)
    {
        var console = new RecordingConsole();

        var exception = Assert.Throws<DataTypeException>(() => ChowEngine.Run(sourceCode, settings: With(console)));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.Message, Is.EqualTo(expectedMessage));
            Assert.That(console.Calls, Is.Empty);
        });
    }

    #endregion

    #region Which Console

    [Test]
    public void Run_SameScopeWithAnotherConsole_UsesThatRunsConsole()
    {
        var first = new RecordingConsole();
        var second = new RecordingConsole();
        var scope = new ChowScope();

        ChowEngine.Run("def shout():\n    print('from shout')\nprint('one')", scope, With(first));
        ChowEngine.Run("shout()\nprint('two')", scope, With(second));

        Assert.Multiple(() =>
        {
            Assert.That(first.Calls, Is.EqualTo(new[] { "write:one\n" }));
            Assert.That(second.Calls, Is.EqualTo(new[] { "write:from shout\n", "write:two\n" }));
        });
    }

    [Test]
    public void Run_NoSettingsAfterARunWithAConsole_UsesDefaultConsole()
    {
        var console = new RecordingConsole();
        var scope = new ChowScope();
        ChowEngine.Run("print('one')", scope, With(console));

        var systemOutput = CaptureSystemConsole(() => ChowEngine.Run("print('two')", scope));

        Assert.Multiple(() =>
        {
            Assert.That(systemOutput, Is.EqualTo("two\n"));
            Assert.That(console.Calls, Is.EqualTo(new[] { "write:one\n" }));
        });
    }

    // What a run prints goes to that run's console, whichever scope the printing function was
    // defined under: a function shared between scopes can't write to another run's console.
    [Test]
    public void Run_FunctionDefinedUnderAnotherScope_PrintsToTheRunningConsole()
    {
        var libraryConsole = new RecordingConsole();
        var scriptConsole = new RecordingConsole();
        var library = new ChowScope();
        var script = new ChowScope();
        ChowEngine.Run("def greet():\n    print('hello')", library, With(libraryConsole));
        script["greet"] = library["greet"];

        ChowEngine.Run("greet()", script, With(scriptConsole));

        Assert.Multiple(() =>
        {
            Assert.That(scriptConsole.Calls, Is.EqualTo(new[] { "write:hello\n" }));
            Assert.That(libraryConsole.Calls, Is.Empty);
        });
    }

    // The way to give a script print and nothing else: leave the built-ins out, then copy print in
    // from a scope that has them.
    [Test]
    public void Run_PrintCopiedIntoScopeWithoutBuiltIns_PrintsToTheRunningConsole()
    {
        var console = new RecordingConsole();
        var donor = new ChowScope();
        var script = new ChowScope();
        ChowEngine.Run(string.Empty, donor);
        script["print"] = donor["print"];

        ChowEngine.Run("print('allowed')", script, With(console).WithExcludeBuiltIns());

        Assert.That(console.Calls, Is.EqualTo(new[] { "write:allowed\n" }));
    }

    [Test]
    public void Run_BuiltInStoredInAVariable_PrintsToTheRunningConsole()
    {
        var console = new RecordingConsole("Ada");

        ChowEngine.Run("say = print\nask = input\nsay(ask('who? '))", settings: With(console));

        Assert.That(console.Calls, Is.EqualTo(new[] { "read:who? ", "write:Ada\n" }));
    }

    [Test]
    public void HostCallIntoFunction_UsesConsoleOfScopesLatestRun()
    {
        var first = new RecordingConsole();
        var second = new RecordingConsole();
        var scope = new ChowScope();
        ChowEngine.Run("def shout(word):\n    print(word)", scope, With(first));

        scope["shout"].CallSelf("a");
        ChowEngine.Run(string.Empty, scope, With(second));
        scope["shout"].CallSelf("b");

        Assert.Multiple(() =>
        {
            Assert.That(first.Calls, Is.EqualTo(new[] { "write:a\n" }));
            Assert.That(second.Calls, Is.EqualTo(new[] { "write:b\n" }));
        });
    }

    // A run started from a host delegate has its own console, and the run that was waiting on the
    // delegate keeps its own when it resumes, even when both are on the same scope.
    [Test]
    public void Run_NestedRunOnSameScopeWithAnotherConsole_EachRunKeepsItsOwn()
    {
        var outer = new RecordingConsole();
        var inner = new RecordingConsole();
        var scope = new ChowScope();
        scope["run_inner"] = ChowObject.Create(
            (Action)(() => ChowEngine.Run("print('inner')", scope, With(inner))));

        ChowEngine.Run("print('before')\nrun_inner()\nprint('after')", scope, With(outer));

        Assert.Multiple(() =>
        {
            Assert.That(outer.Calls, Is.EqualTo(new[] { "write:before\n", "write:after\n" }));
            Assert.That(inner.Calls, Is.EqualTo(new[] { "write:inner\n" }));
        });
    }

    // The host calling print itself is part of no run, so there is no run's console to use.
    [Test]
    public void HostCallOfPrintItself_UsesDefaultConsole()
    {
        var console = new RecordingConsole();
        var scope = new ChowScope();
        ChowEngine.Run(string.Empty, scope, With(console));

        var systemOutput = CaptureSystemConsole(() => scope["print"].CallSelf("direct", 1L));

        Assert.Multiple(() =>
        {
            Assert.That(systemOutput, Is.EqualTo("direct 1\n"));
            Assert.That(console.Calls, Is.Empty);
        });
    }

    #endregion

    #region Host Code In A Console

    [Test]
    public void Print_ConsoleThrows_ExceptionReachesHostUnchanged()
    {
        var thrown = new InvalidOperationException("console is closed");
        var console = new CallbackConsole(() => throw thrown);

        var caught = Assert.Throws<InvalidOperationException>(
            () => ChowEngine.Run("print(1)", settings: With(console)));

        Assert.That(caught, Is.SameAs(thrown));
    }

    // A console may call back into Chow. Those calls run on new call stacks, which must keep
    // counting the frames of the ones waiting on the console, so the recursion limit still holds.
    [Test]
    public void Print_ConsoleCallsBackIntoChowForever_ThrowsRecursionErrorAtTheLimit()
    {
        var scope = new ChowScope();
        var console = new CallbackConsole(() => scope["shout"].CallSelf());
        var settings = With(console).WithMaxRecursionDepth(50);

        var exception = Assert.Throws<RecursionException>(
            () => ChowEngine.Run("def shout():\n    print('again')\nshout()", scope, settings));

        Assert.That(exception!.Message, Does.StartWith("RecursionError: maximum recursion depth of 50 exceeded"));
    }

    // Only a console the host wrote is counted as host code. The library's own reach nothing but
    // a TextWriter and a TextReader, so the VM calls print on them as it did before a console
    // could be replaced, without the bookkeeping it does around host code.
    [Test]
    public void IsHostCode_OnlyAConsoleTheHostWrote()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ChowConsole.Default.IsHostCode, Is.False);
            Assert.That(ChowConsole.Null.IsHostCode, Is.False);
            Assert.That(ChowConsole.Create(new StringWriter()).IsHostCode, Is.False);
            Assert.That(new WriteOnlyConsole().IsHostCode, Is.True);
            Assert.That(new RecordingConsole().IsHostCode, Is.True);
        });
    }

    // A writer handed to Create may call back into Chow too, as one set with Console.SetOut could.
    [Test]
    public void Print_WriterCallsBackIntoChow_RunsTheCall()
    {
        var scope = new ChowScope();
        var writer = new CallbackWriter(() => scope["bump"].CallSelf());

        var result = ChowEngine.Run(
            "n = 0\ndef bump():\n    global n\n    n = n + 1\nprint('a')\nprint('b')\nn",
            scope,
            With(ChowConsole.Create(writer)));

        Assert.That(result, Is.EqualTo((ChowObject)2L));
    }

    #endregion

    #region ChowConsole.Create

    [Test]
    public void Create_NullOutput_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ChowConsole.Create(null!));
    }

    // A console over a TextWriter ends each printed line as that writer does, like WriteLine.
    [TestCase("\n")]
    [TestCase("\r\n")]
    public void Create_Print_EndsLineWithTheWritersNewLine(string newLine)
    {
        var output = WriterEndingLinesWith(newLine);

        ChowEngine.Run("print('a', 1)\nprint()\nprint('x\\ny')", settings: With(ChowConsole.Create(output)));

        Assert.That(output.ToString(), Is.EqualTo($"a 1{newLine}{newLine}x\ny{newLine}"));
    }

    // print writes its pieces straight to the writer and joins nothing.
    [Test]
    public void Create_Print_WritesEachArgumentToTheWriter()
    {
        var output = new RecordingWriter();

        ChowEngine.Run("print('a', 1)\nprint()", settings: With(ChowConsole.Create(output)));

        Assert.That(
            output.Calls,
            Is.EqualTo(new[] { "Write(\"a\")", "Write(' ')", "Write(\"1\")", "WriteLine()", "WriteLine()" }));
    }

    [Test]
    public void Create_OutputOnly_InputWritesPromptAndReturnsEmptyString()
    {
        var output = WriterEndingLinesWith("\n");

        var result = ChowEngine.Run("input('name? ')", settings: With(ChowConsole.Create(output)));

        Assert.Multiple(() =>
        {
            Assert.That(result.ToString(), Is.Empty);
            Assert.That(output.ToString(), Is.EqualTo("name? "));
        });
    }

    [Test]
    public void Create_OutputAndInput_InputReadsEachLineThenEmptyStrings()
    {
        var output = WriterEndingLinesWith("\n");
        var console = ChowConsole.Create(output, new StringReader("Ada\nGrace"));

        var result = ChowEngine.Run(
            "[input('first? '), input('second? '), input('third? ')]", settings: With(console));

        Assert.Multiple(() =>
        {
            Assert.That(result.ToString(), Is.EqualTo("['Ada', 'Grace', '']"));
            Assert.That(output.ToString(), Is.EqualTo("first? second? third? "));
        });
    }

    [Test]
    public void Create_Clear_LeavesOutputAsItIs()
    {
        var output = WriterEndingLinesWith("\n");

        ChowEngine.Run("print(1)\nclear()\nprint(2)", settings: With(ChowConsole.Create(output)));

        Assert.That(output.ToString(), Is.EqualTo("1\n2\n"));
    }

    // Write itself passes text through untouched. Only a line print ends uses the writer's NewLine.
    [Test]
    public void Create_Write_WritesTextUnchanged()
    {
        var output = WriterEndingLinesWith("\r\n");

        ChowConsole.Create(output).Write("a\nb");

        Assert.That(output.ToString(), Is.EqualTo("a\nb"));
    }

    #endregion

    #region ChowConsole.Null

    [Test]
    public void Null_DiscardsOutputAndHasNoInput()
    {
        ChowObject? result = null;

        var systemOutput = CaptureSystemConsole(
            () => result = ChowEngine.Run("print('a')\nclear()\ninput('name? ')", settings: With(ChowConsole.Null)),
            input: "unread");

        Assert.Multiple(() =>
        {
            Assert.That(systemOutput, Is.Empty);
            Assert.That(result!.ToString(), Is.Empty);
        });
    }

    #endregion

    #region ChowConsole.Default

    // The default console looks up Console.Out and Console.In when a script uses them, so a host
    // that redirects them, as hosts did before ChowConsole existed, still captures the output.
    [Test]
    public void Default_Print_WritesToRedirectedSystemConsole()
    {
        var systemOutput = CaptureSystemConsole(() => ChowEngine.Run("print('a', 1)\nprint()"));

        Assert.That(systemOutput, Is.EqualTo("a 1\n\n"));
    }

    // A host that redirects Console.Out to a writer of its own gets the calls print made on it
    // before ChowConsole existed: Write for each argument and separator, then WriteLine().
    [Test]
    public void Default_Print_MakesTheSameCallsOnConsoleOutAsBeforeChowConsole()
    {
        var output = new RecordingWriter();

        CaptureSystemConsole(() => ChowEngine.Run("print('a', 1)\nprint()"), output: output);

        Assert.That(
            output.Calls,
            Is.EqualTo(new[] { "Write(\"a\")", "Write(' ')", "Write(\"1\")", "WriteLine()", "WriteLine()" }));
    }

    [Test]
    public void Default_Input_WritesPromptAndReadsFromRedirectedSystemConsole()
    {
        ChowObject? result = null;

        var systemOutput = CaptureSystemConsole(() => result = ChowEngine.Run("input('name? ')"), input: "Ada\n");

        Assert.Multiple(() =>
        {
            Assert.That(result!.ToString(), Is.EqualTo("Ada"));
            Assert.That(systemOutput, Is.EqualTo("name? "));
        });
    }

    [Test]
    public void Default_InputAtEndOfInput_ReturnsEmptyString()
    {
        ChowObject? result = null;

        CaptureSystemConsole(() => result = ChowEngine.Run("input()"));

        Assert.That(result!.ToString(), Is.Empty);
    }

    // A test run has no console window. Console.Clear throws there, and clear() must not.
    [Test]
    public void Default_ClearWithoutAConsoleWindow_DoesNothing()
    {
        Assert.DoesNotThrow(() => ChowEngine.Run("clear()"));
    }

    #endregion
}
