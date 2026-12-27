using System;
using Chow.Benchmarks.Engines;
using Chow.Benchmarks.Workloads;

namespace Chow.Benchmarks.AotCheck
{
    // Runs every workload once on the one library this build was made for, and reports which of
    // them gave the expected result. Published with Native AOT, that shows whether the library
    // works in a host with no JIT and no runtime code generation.
    //
    // Output: one line per workload, then "RESULT <library> <passed>/<total>".
    static class Program
    {
        static int Main()
        {
            EngineAdapter adapter;

            try
            {
                adapter = CreateAdapter();
            }
            catch (Exception exception)
            {
                Console.WriteLine("could not start: " + Describe(exception));
                Console.WriteLine("RESULT " + EngineName + " 0/" + WorkloadCatalog.All.Count);
                return 1;
            }

            var passed = 0;

            foreach (var workload in WorkloadCatalog.All)
            {
                string outcome;

                try
                {
                    PreparedWorkload.Prepare(adapter, workload);
                    passed++;
                    outcome = "ok";
                }
                catch (Exception exception)
                {
                    outcome = "FAILED: " + Describe(exception);
                }

                Console.WriteLine(workload.Name.PadRight(18) + outcome);
            }

            Console.WriteLine("RESULT " + adapter.Name + " " + passed + "/" + WorkloadCatalog.All.Count);
            return passed == WorkloadCatalog.All.Count ? 0 : 1;
        }

        static string Describe(Exception exception)
        {
            var message = exception.GetType().Name + ": " + exception.Message;
            var newLine = message.IndexOf('\n');

            return newLine < 0 ? message : message.Substring(0, newLine).TrimEnd();
        }

#if ENGINE_CHOW
        const string EngineName = "Chow";

        static EngineAdapter CreateAdapter()
        {
            return new ChowAdapter();
        }
#elif ENGINE_IRONPYTHON
        const string EngineName = "IronPython";

        static EngineAdapter CreateAdapter()
        {
            return new IronPythonAdapter();
        }
#elif ENGINE_MOONSHARP
        const string EngineName = "MoonSharp";

        static EngineAdapter CreateAdapter()
        {
            return new MoonSharpAdapter();
        }
#elif ENGINE_JINT
        const string EngineName = "Jint";

        static EngineAdapter CreateAdapter()
        {
            return new JintAdapter();
        }
#else
#error Set -p:Engine to Chow, IronPython, MoonSharp or Jint.
#endif
    }
}
