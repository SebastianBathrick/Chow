using System;
using Chow.Benchmarks.Workloads;

namespace Chow.Benchmarks.Engines
{
    /// <summary>
    /// One scripting library, as the benchmarks use it. Every harness measures through this, so each
    /// library pays the same small cost for the indirection.
    /// </summary>
    public abstract class EngineAdapter
    {
        /// <summary>The library's name, as shown in results.</summary>
        public abstract string Name { get; }

        /// <summary>The language its scripts are written in.</summary>
        public abstract ScriptLanguage Language { get; }

        /// <summary>
        /// Makes fresh globals: the smallest unit the library offers for running a script apart from
        /// others (a Chow scope, an IronPython scope, a MoonSharp script, a Jint engine).
        /// </summary>
        public abstract ScriptSession CreateSession();
    }

    /// <summary>One set of globals in one library, and what the host does with it.</summary>
    public abstract class ScriptSession
    {
        /// <summary>
        /// Turns source text into the form the library runs repeatedly, precompiled where the
        /// library supports that.
        /// </summary>
        public abstract object Compile(string source);

        /// <summary>Runs what <see cref="Compile"/> returned against this session's globals.</summary>
        public abstract void Execute(object compiled);

        /// <summary>Reads a global holding a whole number.</summary>
        public abstract long GetNumber(string name);

        /// <summary>Sets a global to a whole number.</summary>
        public abstract void SetNumber(string name, long value);

        /// <summary>Registers the host function <c>add(a, b)</c>, which returns <c>a + b</c>.</summary>
        public abstract void RegisterAdd();

        /// <summary>
        /// Looks up a script function of one argument once, and returns a delegate that calls it.
        /// </summary>
        public abstract Func<long, long> BindFunction(string name);
    }
}
