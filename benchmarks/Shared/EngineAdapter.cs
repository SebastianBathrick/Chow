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
        /// Whether what one session's <see cref="ScriptSession.Compile"/> returned can be executed in
        /// another session, so that a host with many sessions compiles a script once.
        /// </summary>
        public abstract bool SharesCompiledScripts { get; }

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

        // The three below hand over the list or dictionary type the library's own scripts create, and
        // fill it from the host's numbers on every call. A library that can also show a script the
        // host's own collection doesn't use that here: it isn't the same type, and a script that
        // changes it changes the host's data.

        /// <summary>
        /// Looks up a script function of one list once, and returns a delegate that builds a new list
        /// from the numbers it is given and passes that.
        /// </summary>
        public abstract Func<long[], long> BindListFunction(string name);

        /// <summary>
        /// Looks up a script function of one number that returns a list once, and returns a delegate
        /// that calls it and reads as many of the list's numbers as the array it is given holds.
        /// </summary>
        public abstract Action<long, long[]> BindListSource(string name);

        /// <summary>
        /// Looks up a script function of one record once, and returns a delegate that builds a new
        /// record, with <paramref name="fields"/> as its keys and the numbers it is given as their
        /// values, and passes that.
        /// </summary>
        public abstract Func<long[], long> BindRecordFunction(string name, string[] fields);
    }
}
