using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Chow.Benchmarks.Engines;
using Chow.Benchmarks.Workloads;

namespace Chow.Benchmarks.Portable
{
    // Times Chow with a Stopwatch and no packages, so the same source runs on CoreCLR, .NET Framework,
    // Unity's Mono, Native AOT and WebAssembly. Uses only Chow's public API.
    //
    // usage: Bench [n] [reps]
    //   n     iterations of each small loop (default 200000)
    //   reps  how many times each measurement is repeated; the fastest is reported (default 25)
    //   BENCH_ONLY=name,name in the environment runs just those rows.
    //
    // Output: a header line starting with '#', then one line per row:
    //   name;min_ms;ns_per_iteration;bytes_per_iteration
    //   name;retained_bytes_per_object;bytes
    static class Program
    {
        static bool s_allocSupported = true;
        static string[] s_only;

        // Every scope measured for retained memory stays reachable from here, so a round's "before"
        // figure always holds the earlier rounds whole. Otherwise whether the previous scope is still
        // referenced from a stack slot (unoptimized code, conservative stack scanning) decides the
        // result.
        static readonly List<ChowScope> s_kept = new List<ChowScope>();

        static int Main(string[] args)
        {
            var n = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 200000;
            var reps = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 25;

            TryPin();

            var only = Environment.GetEnvironmentVariable("BENCH_ONLY");
            s_only = string.IsNullOrEmpty(only) ? null : only.Split(',');

            // chow= differs between two builds of Chow.dll, so a comparison can tell that each run
            // loaded the build it was meant to.
            Console.WriteLine("# runtime=" + RuntimeInformation.FrameworkDescription
                + " ptr=" + IntPtr.Size + " n=" + n + " reps=" + reps + " chow=" + ChowBuildId());

            RunLoops(n, reps);
            RunPrints(n, reps);
            RunScopeFirstRun(reps);
            RunWorkloads(reps);
            RunRetained();

            return 0;
        }

        #region Small Loops

        // One operation per iteration, so a row's figure is close to the cost of that operation
        // plus the loop_only row.
        static void RunLoops(int n, int reps)
        {
            var loops = new[]
            {
                new[] { "loop_only", "t = 0\nfor i in range(N):\n    t = t + i\nt" },
                new[] { "closure_call", "def f(x):\n    return x\nt = 0\nfor i in range(N):\n    t = t + f(i)\nt" },
                new[] { "len", "x = [1, 2, 3]\nt = 0\nfor i in range(N):\n    t = t + len(x)\nt" },
                new[] { "len_in_func", "def run(n):\n    x = [1, 2, 3]\n    t = 0\n    for i in range(n):\n        t = t + len(x)\n    return t\nrun(N)" },
                new[] { "abs", "t = 0\nfor i in range(N):\n    t = t + abs(i)\nt" },
                new[] { "min2", "t = 0\nfor i in range(N):\n    t = t + min(i, 5)\nt" },
                new[] { "str", "s = ''\nfor i in range(N):\n    s = str(i)\ns" },
                new[] { "int", "t = 0\nfor i in range(N):\n    t = t + int(1.5)\nt" },
                new[] { "list_append", "a = []\nfor i in range(N):\n    a.append(i)\nlen(a)" },
                new[] { "list_append_in_func", "def run(n):\n    a = []\n    for i in range(n):\n        a.append(i)\n    return len(a)\nrun(N)" },
                new[] { "set_add", "s = set()\nfor i in range(N):\n    s.add(i)\nlen(s)" },
                new[] { "dict_get", "d = {1: 2}\nt = 0\nfor i in range(N):\n    t = t + d.get(1)\nt" },
            };

            foreach (var loop in loops)
            {
                RunLoop(loop[0], Sized(loop[1], "N", n), n, reps, default(ChowRunSettings));
            }
        }

        // print to each kind of console. The default console is measured with Console.Out
        // redirected, the way hosts captured output before ChowConsole existed.
        static void RunPrints(int n, int reps)
        {
            var one = Sized("for i in range(N):\n    print('x')", "N", n);
            var two = Sized("for i in range(N):\n    print(i, 'x')", "N", n);
            var original = Console.Out;
            string[] lines;

            Console.SetOut(TextWriter.Null);

            try
            {
                lines = new[]
                {
                    MeasureLoop("print_str", one, n, reps, default(ChowRunSettings)),
                    MeasureLoop("print_two", two, n, reps, default(ChowRunSettings)),
                };
            }
            finally
            {
                Console.SetOut(original);
            }

            foreach (var line in lines)
            {
                if (line != null)
                {
                    Console.WriteLine(line);
                }
            }

            var writer = new ChowRunSettings().WithConsole(ChowConsole.Create(TextWriter.Null));
            var host = new ChowRunSettings().WithConsole(new CountingConsole());

            RunLoop("print_str_textconsole", one, n, reps, writer);
            RunLoop("print_str_hostconsole", one, n, reps, host);
            RunLoop("print_two_hostconsole", two, n, reps, host);
        }

        sealed class CountingConsole : ChowConsole
        {
            long _characters;

            public override void Write(string text)
            {
                _characters += text.Length;
            }
        }

        static void RunLoop(string name, string source, int n, int reps, ChowRunSettings settings)
        {
            var line = MeasureLoop(name, source, n, reps, settings);

            if (line != null)
            {
                Console.WriteLine(line);
            }
        }

        static string MeasureLoop(string name, string source, int n, int reps, ChowRunSettings settings)
        {
            if (!Wanted(name))
            {
                return null;
            }

            var program = ChowEngine.Compile(source);

            for (var i = 0; i < 3; i++)
            {
                ChowEngine.Run(program, new ChowScope(), settings);
            }

            var bestTicks = long.MaxValue;
            var bestBytes = long.MaxValue;

            for (var i = 0; i < reps; i++)
            {
                var scope = new ChowScope();
                var bytesBefore = Allocated();
                var stopwatch = Stopwatch.StartNew();
                ChowEngine.Run(program, scope, settings);
                stopwatch.Stop();
                var bytes = Allocated() - bytesBefore;

                bestTicks = Math.Min(bestTicks, stopwatch.ElapsedTicks);
                bestBytes = Math.Min(bestBytes, bytes);
            }

            return Format(name, bestTicks, n, bestBytes);
        }

        #endregion

        #region Scope First Run

        // A new scope's first run installs the built-ins.
        static void RunScopeFirstRun(int reps)
        {
            if (!Wanted("scope_first_run"))
            {
                return;
            }

            const int Count = 20000;
            var program = ChowEngine.Compile("1");

            for (var i = 0; i < 2000; i++)
            {
                ChowEngine.Run(program, new ChowScope());
            }

            var bestTicks = long.MaxValue;
            var bestBytes = long.MaxValue;

            for (var r = 0; r < reps; r++)
            {
                var bytesBefore = Allocated();
                var stopwatch = Stopwatch.StartNew();

                for (var i = 0; i < Count; i++)
                {
                    ChowEngine.Run(program, new ChowScope());
                }

                stopwatch.Stop();
                var bytes = Allocated() - bytesBefore;

                bestTicks = Math.Min(bestTicks, stopwatch.ElapsedTicks);
                bestBytes = Math.Min(bestBytes, bytes);
            }

            Console.WriteLine(Format("scope_first_run", bestTicks, Count, bestBytes));
        }

        #endregion

        #region Catalog Workloads

        // The shared workloads, the ones the comparison project also runs on the other libraries.
        // One iteration is one whole run, so the ns and bytes columns are per run.
        static void RunWorkloads(int reps)
        {
            var adapter = new ChowAdapter();
            var workloadReps = Math.Min(reps, 10);

            foreach (var workload in WorkloadCatalog.All)
            {
                var name = "wl_" + workload.Name;

                if (!Wanted(name))
                {
                    continue;
                }

                var prepared = PreparedWorkload.Prepare(adapter, workload);
                prepared.Run();

                var bestTicks = long.MaxValue;
                var bestBytes = long.MaxValue;

                for (var i = 0; i < workloadReps; i++)
                {
                    var bytesBefore = Allocated();
                    var stopwatch = Stopwatch.StartNew();
                    prepared.Run();
                    stopwatch.Stop();
                    var bytes = Allocated() - bytesBefore;

                    bestTicks = Math.Min(bestTicks, stopwatch.ElapsedTicks);
                    bestBytes = Math.Min(bestBytes, bytes);
                }

                Console.WriteLine(Format(name, bestTicks, 1, bestBytes));
            }
        }

        #endregion

        #region Retained Memory

        // What one small list, set or dict still costs once the script that made it has finished.
        static void RunRetained()
        {
            const int Count = 50000;

            RunRetained("retained_list_literal", "outer = []\nfor i in range(K):\n    a = [i]\n    outer.append(a)\nlen(outer)", Count);
            RunRetained("retained_list_append", "outer = []\nfor i in range(K):\n    a = []\n    a.append(i)\n    outer.append(a)\nlen(outer)", Count);
            RunRetained("retained_set_literal", "outer = []\nfor i in range(K):\n    s = set([i])\n    outer.append(s)\nlen(outer)", Count);
            RunRetained("retained_set_add", "outer = []\nfor i in range(K):\n    s = set()\n    s.add(i)\n    outer.append(s)\nlen(outer)", Count);
            RunRetained("retained_dict_plain", "outer = []\nfor i in range(K):\n    d = {i: i}\n    outer.append(d)\nlen(outer)", Count);
            RunRetained("retained_dict_get", "outer = []\nfor i in range(K):\n    d = {i: i}\n    d.get(i)\n    outer.append(d)\nlen(outer)", Count);
        }

        static void RunRetained(string name, string source, int count)
        {
            if (!Wanted(name))
            {
                return;
            }

            var program = ChowEngine.Compile(Sized(source, "K", count));
            s_kept.Add(RunInNewScope(program));

            var best = long.MaxValue;

            for (var r = 0; r < 3; r++)
            {
                var before = GC.GetTotalMemory(true);
                s_kept.Add(RunInNewScope(program));
                var after = GC.GetTotalMemory(true);

                best = Math.Min(best, after - before);
            }

            s_kept.Clear();

            Console.WriteLine(name + ";retained_bytes_per_object;"
                + (best / (double)count).ToString("F1", CultureInfo.InvariantCulture));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static ChowScope RunInNewScope(ChowProgram program)
        {
            var scope = new ChowScope();
            ChowEngine.Run(program, scope);
            return scope;
        }

        #endregion

        #region Helpers

        static bool Wanted(string name)
        {
            return s_only == null || Array.IndexOf(s_only, name) >= 0;
        }

        static string Sized(string source, string placeholder, int value)
        {
            return source.Replace(placeholder, value.ToString(CultureInfo.InvariantCulture));
        }

        static string Format(string name, long ticks, int iterations, long bytes)
        {
            var milliseconds = ticks * 1000.0 / Stopwatch.Frequency;
            var nanoseconds = ticks * 1e9 / Stopwatch.Frequency / iterations;
            var perIteration = s_allocSupported
                ? (bytes / (double)iterations).ToString("F1", CultureInfo.InvariantCulture)
                : "n/a";

            return name + ";" + milliseconds.ToString("F2", CultureInfo.InvariantCulture)
                + ";" + nanoseconds.ToString("F1", CultureInfo.InvariantCulture) + ";" + perIteration;
        }

        // The first eight digits of the loaded Chow.dll's module version id, which every build gets
        // anew. Not every runtime can read it (Native AOT has no separate Chow.dll).
        static string ChowBuildId()
        {
            try
            {
                return typeof(ChowEngine).Assembly.ManifestModule.ModuleVersionId.ToString("N").Substring(0, 8);
            }
            catch (Exception)
            {
                return "unknown";
            }
        }

        static long Allocated()
        {
            if (!s_allocSupported)
            {
                return 0;
            }

            try
            {
                return AllocatedCore();
            }
            catch (Exception)
            {
                s_allocSupported = false;
                return 0;
            }
        }

        // Kept out of line: where the method is missing, the failure then happens here and not in
        // the caller, where it could not be caught.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static long AllocatedCore()
        {
            return GC.GetAllocatedBytesForCurrentThread();
        }

        static void TryPin()
        {
            try
            {
                PinCore();
            }
            catch (Exception)
            {
                // Not available on every runtime (WebAssembly). The numbers are just noisier there.
            }
        }

        // CA1416: these calls don't exist on every platform, which is what TryPin's catch is for.
#pragma warning disable CA1416
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void PinCore()
        {
            var process = Process.GetCurrentProcess();
            process.ProcessorAffinity = (IntPtr)4;
            process.PriorityClass = ProcessPriorityClass.High;
        }
#pragma warning restore CA1416

        #endregion
    }
}
