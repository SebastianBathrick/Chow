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
        }
    }
}
