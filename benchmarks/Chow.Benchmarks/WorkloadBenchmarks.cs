using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using Chow.Benchmarks.Engines;
using Chow.Benchmarks.Workloads;

namespace Chow.Benchmarks
{
    /// <summary>
    /// Every workload in the shared catalog, on Chow. These are the same workloads the comparison
    /// project runs on the other libraries.
    /// </summary>
    [MemoryDiagnoser]
    public class WorkloadBenchmarks
    {
        PreparedWorkload _prepared;

        [ParamsSource(nameof(Names))]
        public string Workload { get; set; }

        public static IEnumerable<string> Names()
        {
            foreach (var workload in WorkloadCatalog.All)
            {
                yield return workload.Name;
            }
        }

        [GlobalSetup]
        public void Setup()
        {
            _prepared = PreparedWorkload.Prepare(new ChowAdapter(), WorkloadCatalog.Get(Workload));
        }

        [Benchmark]
        public long Run()
        {
            return _prepared.Run();
        }
    }
}
