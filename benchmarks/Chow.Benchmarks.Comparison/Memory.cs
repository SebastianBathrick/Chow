using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using Chow.Benchmarks.Engines;
using Chow.Benchmarks.Workloads;

namespace Chow.Benchmarks.Comparison
{
    /// <summary>
    /// How much memory a library still holds for each set of globals a host keeps, which
    /// BenchmarkDotNet doesn't measure: its figures are what a run allocated, kept or not.
    /// <para>
    /// Counts the managed heap only. Machine code generated for a script is outside it, and so is
    /// anything a library makes once for the whole process, which the warm-up sessions pay for.
    /// </para>
    /// </summary>
    static class Memory
    {
        const int WarmUpSessions = 10;
        // Every round's sessions are kept, and a MoonSharp Script holds over 2 MB.
        const int Sessions = 250;
        const int Rounds = 3;

        // Holds every session measured so far, so that a round's "before" figure has the earlier
        // rounds in it whole and doesn't depend on when the previous one is let go.
        static readonly List<ScriptSession[]> s_kept = new List<ScriptSession[]>();

        public static int Run()
        {
            var factories = new Func<EngineAdapter>[]
            {
                () => new ChowAdapter(),
                () => new IronPythonAdapter(),
                () => new MoonSharpAdapter(),
                () => new JintAdapter(),
            };

            Console.WriteLine("Managed bytes held by each of " + Sessions + " sessions, lowest of " + Rounds + " rounds");
            Console.WriteLine("empty: has run startup_tiny. loaded: has run startup_program.");
            Console.WriteLine();
            Console.WriteLine("library".PadRight(12) + "empty".PadLeft(12) + "loaded".PadLeft(12) + "  compiled script");

            foreach (var factory in factories)
            {
                var adapter = factory();

                Console.WriteLine(adapter.Name.PadRight(12)
                    + Format(Measure(adapter, "startup_tiny"))
                    + Format(Measure(adapter, "startup_program"))
                    + (adapter.SharesCompiledScripts ? "  one, shared by every session" : "  one in each session"));
            }

            return 0;
        }

        static double Measure(EngineAdapter adapter, string workloadName)
        {
            var workload = WorkloadCatalog.Get(workloadName);
            var source = workload.GetSource(adapter.Language);
            var shared = adapter.SharesCompiledScripts ? adapter.CreateSession().Compile(source) : null;

            s_kept.Add(CreateSessions(adapter, workload, source, shared, WarmUpSessions));

            var best = long.MaxValue;

            for (var round = 0; round < Rounds; round++)
            {
                var before = GC.GetTotalMemory(true);
                s_kept.Add(CreateSessions(adapter, workload, source, shared, Sessions));
                var after = GC.GetTotalMemory(true);

                best = Math.Min(best, after - before);
            }

            s_kept.Clear();
            GC.KeepAlive(shared);

            return best / (double)Sessions;
        }

        // Kept out of line so that no session is left in a register or stack slot of the caller.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static ScriptSession[] CreateSessions(
            EngineAdapter adapter, Workload workload, string source, object shared, int count)
        {
            var sessions = new ScriptSession[count];

            for (var i = 0; i < count; i++)
            {
                var session = adapter.CreateSession();
                session.Execute(shared ?? session.Compile(source));

                if (session.GetNumber("result") != workload.Expected)
                {
                    throw new InvalidOperationException(adapter.Name + " gave a wrong result for " + workload.Name);
                }

                sessions[i] = session;
            }

            return sessions;
        }

        static string Format(double bytes)
        {
            return bytes.ToString("N0", CultureInfo.InvariantCulture).PadLeft(12);
        }
    }
}
