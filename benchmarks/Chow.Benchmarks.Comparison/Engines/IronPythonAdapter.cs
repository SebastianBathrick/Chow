using System;
using System.Numerics;
using Chow.Benchmarks.Workloads;
using IronPython.Hosting;
using Microsoft.Scripting;
using Microsoft.Scripting.Hosting;

namespace Chow.Benchmarks.Engines
{
    /// <summary>
    /// IronPython with its default options: one <see cref="ScriptEngine"/> for the process, a
    /// <see cref="ScriptScope"/> per session and <see cref="CompiledCode"/> per script. It runs
    /// the same Python source as Chow.
    /// </summary>
    public sealed class IronPythonAdapter : EngineAdapter
    {
        // Created once: an engine is the costly, process-wide part, and scopes are what hosts
        // make per script. `verify` reports how long this takes.
        readonly ScriptEngine _engine = Python.CreateEngine();

        /// <inheritdoc />
        public override string Name => "IronPython";

        /// <inheritdoc />
        public override ScriptLanguage Language => ScriptLanguage.Python;

        /// <inheritdoc />
        public override ScriptSession CreateSession()
        {
            return new Session(_engine);
        }

        sealed class Session : ScriptSession
        {
            readonly ScriptEngine _engine;
            readonly ScriptScope _scope;

            public Session(ScriptEngine engine)
            {
                _engine = engine;
                _scope = engine.CreateScope();
            }

            public override object Compile(string source)
            {
                return _engine.CreateScriptSourceFromString(source, SourceCodeKind.File).Compile();
            }

            public override void Execute(object compiled)
            {
                ((CompiledCode)compiled).Execute(_scope);
            }

            public override long GetNumber(string name)
            {
                return ToLong(_scope.GetVariable(name));
            }

            // Every number a workload hands over fits in 32 bits, which is IronPython's own small int.
            public override void SetNumber(string name, long value)
            {
                _scope.SetVariable(name, checked((int)value));
            }

            public override void RegisterAdd()
            {
                Func<int, int, int> add = (a, b) => a + b;
                _scope.SetVariable("add", add);
            }

            public override Func<long, long> BindFunction(string name)
            {
                var function = _scope.GetVariable<Func<int, object>>(name);
                return x => ToLong(function(checked((int)x)));
            }

            // A Python int arrives as an Int32 while it fits, and as a BigInteger beyond that.
            static long ToLong(object value)
            {
                return value is BigInteger big ? (long)big : Convert.ToInt64(value);
            }
        }
    }
}
