using System.Collections.Generic;
using BenchmarkDotNet.Attributes;

namespace Chow.Benchmarks
{
    /// <summary>
    /// Chow features the shared catalog can't use, because IronPython, Lua or JavaScript has no
    /// counterpart: f-strings, set algebra, ints beyond 64 bits, slices and iterators.
    /// </summary>
    [MemoryDiagnoser]
    public class LanguageBenchmarks
    {
        static readonly Dictionary<string, string> Sources = new Dictionary<string, string>
        {
            ["fstring"] =
                "def run():\n"
                + "    t = 0\n"
                + "    for i in range(20000):\n"
                + "        s = f'item{i}:{i % 7}'\n"
                + "        t = t + len(s)\n"
                + "    return t\n"
                + "result = run()",

            ["set_algebra"] =
                "def run():\n"
                + "    evens = set()\n"
                + "    threes = set()\n"
                + "    for i in range(3000):\n"
                + "        evens.add(i * 2)\n"
                + "        threes.add(i * 3)\n"
                + "    t = 0\n"
                + "    for i in range(20):\n"
                + "        t = t + len(evens & threes) + len(evens | threes) + len(evens - threes)\n"
                + "    return t\n"
                + "result = run()",

            ["big_int"] =
                "def run():\n"
                + "    a = 1\n"
                + "    for i in range(1, 300):\n"
                + "        a = a * i\n"
                + "    t = 0\n"
                + "    while a > 0:\n"
                + "        t = t + a % 10\n"
                + "        a = a // 10\n"
                + "    return t\n"
                + "result = run()",

            ["int_near_64_bits"] =
                "def run():\n"
                + "    a = 9223372036854775000\n"
                + "    t = 0\n"
                + "    for i in range(50000):\n"
                + "        t = (t + a + i) % 1000003\n"
                + "    return t\n"
                + "result = run()",

            ["slices"] =
                "def run():\n"
                + "    items = list(range(2000))\n"
                + "    t = 0\n"
                + "    for i in range(2000):\n"
                + "        part = items[i:i + 8]\n"
                + "        t = t + len(part) + part[0]\n"
                + "    return t\n"
                + "result = run()",

            ["iterate_list"] =
                "def run():\n"
                + "    items = list(range(50000))\n"
                + "    t = 0\n"
                + "    for v in items:\n"
                + "        t = t + v\n"
                + "    return t\n"
                + "result = run()",

            ["iterate_dict"] =
                "def run():\n"
                + "    d = {}\n"
                + "    for i in range(20000):\n"
                + "        d[i] = i\n"
                + "    t = 0\n"
                + "    for k in d:\n"
                + "        t = t + d[k]\n"
                + "    return t\n"
                + "result = run()",
        };

        ChowProgram _program;
        ChowScope _scope;

        [ParamsSource(nameof(Names))]
        public string Script { get; set; }

        public static IEnumerable<string> Names()
        {
            return Sources.Keys;
        }

        [GlobalSetup]
        public void Setup()
        {
            _program = ChowEngine.Compile(Sources[Script]);
            _scope = new ChowScope();
            ChowEngine.Run(_program, _scope);
        }

        [Benchmark]
        public ChowObject Run()
        {
            ChowEngine.Run(_program, _scope);
            return _scope["result"];
        }
    }
}
