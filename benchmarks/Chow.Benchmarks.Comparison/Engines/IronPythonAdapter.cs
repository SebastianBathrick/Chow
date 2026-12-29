using System;
using System.Numerics;
using Chow.Benchmarks.Workloads;
using IronPython.Hosting;
using IronPython.Runtime;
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
        public override bool SharesCompiledScripts => true;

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

            public override Func<long[], long> BindListFunction(string name)
            {
                var function = _scope.GetVariable<Func<PythonList, object>>(name);

                return numbers =>
                {
                    var list = new PythonList();

                    foreach (var number in numbers)
                    {
                        list.append(checked((int)number));
                    }

                    return ToLong(function(list));
                };
            }

            public override Action<long, long[]> BindListSource(string name)
            {
                var function = _scope.GetVariable<Func<int, object>>(name);

                return (start, numbers) =>
                {
                    var list = (PythonList)function(checked((int)start));

                    for (var i = 0; i < numbers.Length; i++)
                    {
                        numbers[i] = ToLong(list[i]);
                    }
                };
            }

            public override Func<long[], long> BindRecordFunction(string name, string[] fields)
            {
                var function = _scope.GetVariable<Func<PythonDictionary, object>>(name);

                return numbers =>
                {
                    var record = new PythonDictionary();

                    for (var i = 0; i < fields.Length; i++)
                    {
                        record[fields[i]] = checked((int)numbers[i]);
                    }

                    return ToLong(function(record));
                };
            }

            // A Python int arrives as an Int32 while it fits, and as a BigInteger beyond that.
            static long ToLong(object value)
            {
                return value is BigInteger big ? (long)big : Convert.ToInt64(value);
            }
        }
    }
}
