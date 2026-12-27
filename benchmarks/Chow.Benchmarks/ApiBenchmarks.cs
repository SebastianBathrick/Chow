using System.IO;
using BenchmarkDotNet.Attributes;
using Chow.Benchmarks.Workloads;

namespace Chow.Benchmarks
{
    /// <summary>What a host pays around a run: compiling, a scope's first run, and where print goes.</summary>
    [MemoryDiagnoser]
    public class ApiBenchmarks
    {
        const string PrintSource = "for i in range(1000):\n    print(i, 'x')";

        string _programSource;
        ChowProgram _tiny;
        ChowProgram _print;
        ChowRunSettings _nullConsole;
        ChowRunSettings _writerConsole;
        ChowRunSettings _hostConsole;

        [GlobalSetup]
        public void Setup()
        {
            _programSource = WorkloadCatalog.Get("startup_program").GetSource(ScriptLanguage.Python);
            _tiny = ChowEngine.Compile("1");
            _print = ChowEngine.Compile(PrintSource);
            _nullConsole = new ChowRunSettings().WithConsole(ChowConsole.Null);
            _writerConsole = new ChowRunSettings().WithConsole(ChowConsole.Create(TextWriter.Null));
            _hostConsole = new ChowRunSettings().WithConsole(new CountingConsole());
        }

        // Source text to a ChowProgram, with nothing run.
        [Benchmark]
        public ChowProgram Compile()
        {
            return ChowEngine.Compile(_programSource);
        }

        // A new scope's first run installs the built-ins.
        [Benchmark]
        public ChowObject ScopeFirstRun()
        {
            return ChowEngine.Run(_tiny, new ChowScope());
        }

        // 1000 two-argument prints to each kind of console.
        [Benchmark]
        public void PrintToNullConsole()
        {
            ChowEngine.Run(_print, new ChowScope(), _nullConsole);
        }

        [Benchmark]
        public void PrintToWriterConsole()
        {
            ChowEngine.Run(_print, new ChowScope(), _writerConsole);
        }

        [Benchmark]
        public void PrintToHostConsole()
        {
            ChowEngine.Run(_print, new ChowScope(), _hostConsole);
        }

        // A console of the host's own, as a game or a web page would write.
        sealed class CountingConsole : ChowConsole
        {
            long _characters;

            public override void Write(string text)
            {
                _characters += text.Length;
            }
        }
    }
}
