using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using Chow.Benchmarks.Engines;
using Chow.Benchmarks.Workloads;

namespace Chow.Benchmarks.Comparison
{
    /// <summary>
    /// One category of the workload catalog on every library. Chow is the baseline, so the Ratio
    /// column reads as "times Chow's time". IronPython runs the same source as Chow; MoonSharp and
    /// Jint run the same algorithm in Lua and JavaScript.
    /// </summary>
    [MemoryDiagnoser]
    public abstract class ComparisonBenchmarks
    {
        PreparedWorkload _prepared;

        protected abstract WorkloadCategory Category { get; }

        [ParamsSource(nameof(Names))]
        public string Workload { get; set; }

        public IEnumerable<string> Names()
        {
            return WorkloadCatalog.NamesIn(Category);
        }

        // Each setup prepares one library only, and Prepare fails unless the workload's result is
        // the expected one.
        [GlobalSetup(Target = nameof(Chow))]
        public void SetupChow()
        {
            Prepare(new ChowAdapter());
        }

        [GlobalSetup(Target = nameof(IronPython))]
        public void SetupIronPython()
        {
            Prepare(new IronPythonAdapter());
        }

        [GlobalSetup(Target = nameof(MoonSharp))]
        public void SetupMoonSharp()
        {
            Prepare(new MoonSharpAdapter());
        }

        [GlobalSetup(Target = nameof(Jint))]
        public void SetupJint()
        {
            Prepare(new JintAdapter());
        }

        [Benchmark(Baseline = true)]
        public long Chow()
        {
            return _prepared.Run();
        }

        [Benchmark]
        public long IronPython()
        {
            return _prepared.Run();
        }

        [Benchmark]
        public long MoonSharp()
        {
            return _prepared.Run();
        }

        [Benchmark]
        public long Jint()
        {
            return _prepared.Run();
        }

        void Prepare(EngineAdapter adapter)
        {
            _prepared = PreparedWorkload.Prepare(adapter, WorkloadCatalog.Get(Workload));
        }
    }

    /// <summary>Script code running on its own.</summary>
    public class ExecutionBenchmarks : ComparisonBenchmarks
    {
        protected override WorkloadCategory Category => WorkloadCategory.Execution;
    }

    /// <summary>Calls that cross between the host and the script.</summary>
    public class InteropBenchmarks : ComparisonBenchmarks
    {
        protected override WorkloadCategory Category => WorkloadCategory.Interop;
    }

    /// <summary>Fresh globals, compile, run, read the result.</summary>
    public class StartupBenchmarks : ComparisonBenchmarks
    {
        protected override WorkloadCategory Category => WorkloadCategory.Startup;
    }
}
