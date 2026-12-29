using BenchmarkDotNet.Running;

namespace Chow.Benchmarks.Comparison
{
    static class Program
    {
        // dotnet run -c Release --project benchmarks/Chow.Benchmarks.Comparison -- verify
        // dotnet run -c Release --project benchmarks/Chow.Benchmarks.Comparison -- memory
        // dotnet run -c Release --project benchmarks/Chow.Benchmarks.Comparison -- --filter "*Execution*"
        static int Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "verify")
            {
                return Verify.Run();
            }

            if (args.Length == 1 && args[0] == "memory")
            {
                return Memory.Run();
            }

            BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
            return 0;
        }
    }
}
