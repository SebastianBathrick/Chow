using System;
using Chow.Benchmarks.Workloads;
using Jint;
using Jint.Native;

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
        public override bool SharesCompiledScripts => true;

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

            public override Func<long[], long> BindListFunction(string name)
            {
                var function = _engine.GetValue(name);

                return numbers =>
                {
                    // The new JsArray keeps the array it is given, so each call needs its own.
                    var items = new JsValue[numbers.Length];

                    for (var i = 0; i < numbers.Length; i++)
                    {
                        items[i] = JsNumber.Create(numbers[i]);
                    }

                    return (long)_engine.Invoke(function, new JsArray(_engine, items)).AsNumber();
                };
            }

            public override Action<long, long[]> BindListSource(string name)
            {
                var function = _engine.GetValue(name);

                return (start, numbers) =>
                {
                    var array = (JsArray)_engine.Invoke(function, (double)start);

                    for (var i = 0; i < numbers.Length; i++)
                    {
                        numbers[i] = (long)array[(uint)i].AsNumber();
                    }
                };
            }

            // A layout is what Jint's documentation recommends for records with fixed fields. The
            // object made from it is an ordinary one.
            public override Func<long[], long> BindRecordFunction(string name, string[] fields)
            {
                var function = _engine.GetValue(name);
                var layout = new JsObjectLayout(fields);
                var values = new JsValue[fields.Length];

                return numbers =>
                {
                    for (var i = 0; i < fields.Length; i++)
                    {
                        values[i] = JsNumber.Create(numbers[i]);
                    }

                    return (long)_engine.Invoke(function, JsObject.Create(_engine, layout, values)).AsNumber();
                };
            }
        }
    }
}
