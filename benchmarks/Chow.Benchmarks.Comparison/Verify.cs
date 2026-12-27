using System;
using System.Diagnostics;
using System.Reflection;
using Chow.Benchmarks.Engines;
using Chow.Benchmarks.Workloads;

namespace Chow.Benchmarks.Comparison
{
    /// <summary>
    /// Runs every workload once on every library and checks each result against the expected one.
    /// Nothing here is a measurement: it shows that the ports compute the same thing.
    /// </summary>
    static class Verify
    {
        public static int Run()
        {
            var failures = 0;
            var factories = new Func<EngineAdapter>[]
            {
                () => new ChowAdapter(),
                () => new IronPythonAdapter(),
                () => new MoonSharpAdapter(),
                () => new JintAdapter(),
            };

            foreach (var factory in factories)
            {
                var stopwatch = Stopwatch.StartNew();
                var adapter = factory();
                stopwatch.Stop();

                Console.WriteLine();
                Console.WriteLine(adapter.Name + " (" + adapter.Language + "), adapter created in "
                    + stopwatch.ElapsedMilliseconds + " ms");

                foreach (var workload in WorkloadCatalog.All)
                {
                    string outcome;

                    try
                    {
                        PreparedWorkload.Prepare(adapter, workload).Run();
                        outcome = "ok";
                    }
                    catch (Exception exception)
                    {
                        failures++;
                        outcome = "FAILED: " + exception.GetType().Name + ": " + exception.Message;
                    }

                    Console.WriteLine("  " + workload.Name.PadRight(18) + workload.Expected.ToString().PadLeft(12)
                        + "  " + outcome);
                }
            }

            Console.WriteLine();
            Console.WriteLine("Versions: " + Version(typeof(ChowEngine)) + ", "
                + Version(typeof(IronPython.Hosting.Python)) + ", "
                + Version(typeof(MoonSharp.Interpreter.Script)) + ", "
                + Version(typeof(Jint.Engine)));
            Console.WriteLine(failures == 0
                ? "Every library gave the expected result for every workload."
                : failures + " failures.");

            return failures == 0 ? 0 : 1;
        }

        static string Version(Type type)
        {
            var assembly = type.Assembly;
            var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            var version = informational != null ? informational.InformationalVersion : assembly.GetName().Version.ToString();
            var plus = version.IndexOf('+');

            version = plus < 0 ? version : version.Substring(0, plus);

            // IronPython's own version text already starts with its name.
            var name = assembly.GetName().Name;
            return version.StartsWith(name, StringComparison.Ordinal) ? version : name + " " + version;
        }
    }
}
