using System;

namespace Chow.Benchmarks.Workloads
{
    /// <summary>What a workload measures.</summary>
    public enum WorkloadCategory
    {
        /// <summary>Script code running on its own.</summary>
        Execution,

        /// <summary>Calls that cross between the host and the script.</summary>
        Interop,

        /// <summary>Getting from source text to a first result in fresh globals.</summary>
        Startup,
    }

    /// <summary>How the host runs a workload. Each harness implements these once per engine.</summary>
    public enum WorkloadDriver
    {
        /// <summary>Run the compiled script, then read the global <c>result</c>.</summary>
        Script,

        /// <summary>As <see cref="Script"/>, with a host function <c>add(a, b)</c> registered first.</summary>
        HostAdd,

        /// <summary>
        /// Run the script once to define <c>step(x)</c>, then call it from the host
        /// <see cref="Workload.Iterations"/> times, feeding each result into the next call, from 1.
        /// </summary>
        CallStep,

        /// <summary>
        /// <see cref="Workload.Iterations"/> times: set <c>price</c> to the iteration number and
        /// <c>quantity</c> to 3, run the compiled script, read <c>total</c>. The result is the sum.
        /// </summary>
        SetRunGet,

        /// <summary>
        /// Run the script once to define <c>total(values)</c>, then <see cref="Workload.Iterations"/>
        /// times: change one of 100 numbers, build the language's own list from them and pass it to
        /// the function. The result is the sum of what it returns.
        /// </summary>
        ListIn,

        /// <summary>
        /// Run the script once to define <c>make(start)</c>, then call it with 0, 1, 2 and so on,
        /// <see cref="Workload.Iterations"/> times, and read the 100 numbers in the list it returns.
        /// The result is the sum of them all.
        /// </summary>
        ListOut,

        /// <summary>
        /// Run the script once to define <c>score(unit)</c>, then <see cref="Workload.Iterations"/>
        /// times: change one of five numbers, build the language's own dictionary or object from
        /// them, with the field names as keys, and pass it to the function. The result is the sum of
        /// what it returns.
        /// </summary>
        DictIn,

        /// <summary>Make fresh globals, compile the source, run it, read the global <c>result</c>.</summary>
        Startup,
    }

    /// <summary>The language a script is written in.</summary>
    public enum ScriptLanguage
    {
        /// <summary>The subset of Python that both Chow and IronPython 3.4 accept.</summary>
        Python,

        /// <summary>Lua 5.2, as MoonSharp implements it.</summary>
        Lua,

        /// <summary>JavaScript.</summary>
        JavaScript,
    }

    /// <summary>One workload: the same algorithm in each language, and the result all must give.</summary>
    public sealed class Workload
    {
        readonly string _python;
        readonly string _lua;
        readonly string _javaScript;

        internal Workload(
            string name, WorkloadCategory category, WorkloadDriver driver, int iterations, long expected,
            string python, string lua, string javaScript)
        {
            Name = name;
            Category = category;
            Driver = driver;
            Iterations = iterations;
            Expected = expected;
            _python = python;
            _lua = lua;
            _javaScript = javaScript;
        }

        /// <summary>The workload's name, which is also the file name of its scripts.</summary>
        public string Name { get; }

        /// <summary>What the workload measures.</summary>
        public WorkloadCategory Category { get; }

        /// <summary>How the host runs it.</summary>
        public WorkloadDriver Driver { get; }

        /// <summary>How many times the host loops, for the drivers that loop. Otherwise 0.</summary>
        public int Iterations { get; }

        /// <summary>The result every engine has to produce. Confirmed with CPython 3.11.</summary>
        public long Expected { get; }

        /// <summary>The workload's source in <paramref name="language"/>.</summary>
        public string GetSource(ScriptLanguage language)
        {
            switch (language)
            {
                case ScriptLanguage.Python:
                    return _python;
                case ScriptLanguage.Lua:
                    return _lua;
                case ScriptLanguage.JavaScript:
                    return _javaScript;
                default:
                    throw new ArgumentOutOfRangeException(nameof(language), language, null);
            }
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return Name;
        }
    }
}
