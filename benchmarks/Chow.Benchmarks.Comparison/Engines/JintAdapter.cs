using System;
using Chow.Benchmarks.Workloads;
using Jint;

namespace Chow.Benchmarks.Engines
{
    /// <summary>
    /// Jint with its default options: an <see cref="Engine"/> per session and a prepared script
    /// per source. Its scripts are JavaScript, so its rows are the same algorithm in a different
    /// language.
    /// </summary>
    public sealed class JintAdapter : EngineAdapter
    {
        /// <inheritdoc />
        public override string Name => "Jint";

        /// <inheritdoc />
        public override ScriptLanguage Language => ScriptLanguage.JavaScript;

        /// <inheritdoc />
        public override ScriptSession CreateSession()
        {
            return new Session();
        }

        sealed class Session : ScriptSession
        {
            readonly Engine _engine = new Engine();

            public override object Compile(string source)
            {
                return Engine.PrepareScript(source);
            }

            public override void Execute(object compiled)
            {
                _engine.Execute((Prepared<Acornima.Ast.Script>)compiled);
            }

            public override long GetNumber(string name)
            {
                return (long)_engine.GetValue(name).AsNumber();
            }

            public override void SetNumber(string name, long value)
            {
                _engine.SetValue(name, (double)value);
            }

            public override void RegisterAdd()
            {
                Func<double, double, double> add = (a, b) => a + b;
                _engine.SetValue("add", add);
            }

            public override Func<long, long> BindFunction(string name)
            {
                var function = _engine.GetValue(name);
                return x => (long)_engine.Invoke(function, (double)x).AsNumber();
            }
        }
    }
}
