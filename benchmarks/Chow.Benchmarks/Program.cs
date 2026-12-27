using BenchmarkDotNet.Running;

namespace Chow.Benchmarks
{
    static class Program
    {
        // dotnet run -c Release --project benchmarks/Chow.Benchmarks -- --filter "*"
        static void Main(string[] args)
        {
            BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
        }
    }
}
