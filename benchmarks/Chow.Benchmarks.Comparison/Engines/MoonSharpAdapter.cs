using System;
using Chow.Benchmarks.Workloads;
using MoonSharp.Interpreter;

namespace Chow.Benchmarks.Engines
{
    /// <summary>
    /// MoonSharp with its default options: a <see cref="Script"/> per session, and a script loaded
    /// once into a function that is then called. Its scripts are Lua, so its rows are the same
    /// algorithm in a different language.
    /// </summary>
    public sealed class MoonSharpAdapter : EngineAdapter
    {
        /// <inheritdoc />
        public override string Name => "MoonSharp";

        /// <inheritdoc />
        public override ScriptLanguage Language => ScriptLanguage.Lua;

        // A loaded chunk belongs to the Script that loaded it.
        /// <inheritdoc />
        public override bool SharesCompiledScripts => false;

        /// <inheritdoc />
        public override ScriptSession CreateSession()
        {
            return new Session();
        }

        sealed class Session : ScriptSession
        {
            readonly Script _script = new Script();

            public override object Compile(string source)
            {
                return _script.LoadString(source);
            }

            public override void Execute(object compiled)
            {
                _script.Call((DynValue)compiled);
            }

            public override long GetNumber(string name)
            {
                return (long)_script.Globals.Get(name).Number;
            }

            public override void SetNumber(string name, long value)
            {
                _script.Globals.Set(name, DynValue.NewNumber(value));
            }

            public override void RegisterAdd()
            {
                Func<double, double, double> add = (a, b) => a + b;
                _script.Globals["add"] = add;
            }

            public override Func<long, long> BindFunction(string name)
            {
                var function = _script.Globals.Get(name);
                return x => (long)_script.Call(function, DynValue.NewNumber(x)).Number;
            }

            public override Func<long[], long> BindListFunction(string name)
            {
                var function = _script.Globals.Get(name);

                return numbers =>
                {
                    var table = new Table(_script);

                    // By index and not with Append, which looks for the end of the table each time.
                    for (var i = 0; i < numbers.Length; i++)
                    {
                        table.Set(i + 1, DynValue.NewNumber(numbers[i]));
                    }

                    return (long)_script.Call(function, DynValue.NewTable(table)).Number;
                };
            }

            public override Action<long, long[]> BindListSource(string name)
            {
                var function = _script.Globals.Get(name);

                return (start, numbers) =>
                {
                    var table = _script.Call(function, DynValue.NewNumber(start)).Table;

                    for (var i = 0; i < numbers.Length; i++)
                    {
                        numbers[i] = (long)table.Get(i + 1).Number;
                    }
                };
            }

            public override Func<long[], long> BindRecordFunction(string name, string[] fields)
            {
                var function = _script.Globals.Get(name);

                return numbers =>
                {
                    var table = new Table(_script);

                    for (var i = 0; i < fields.Length; i++)
                    {
                        table.Set(fields[i], DynValue.NewNumber(numbers[i]));
                    }

                    return (long)_script.Call(function, DynValue.NewTable(table)).Number;
                };
            }
        }
    }
}
