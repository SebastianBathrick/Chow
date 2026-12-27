using System;
using Chow.Benchmarks.Workloads;

namespace Chow.Benchmarks.Engines
{
    /// <summary>
    /// Chow, through its public API only: a <see cref="ChowScope"/> per session and a
    /// <see cref="ChowProgram"/> per script.
    /// </summary>
    public sealed class ChowAdapter : EngineAdapter
    {
        /// <inheritdoc />
        public override string Name => "Chow";

        /// <inheritdoc />
        public override ScriptLanguage Language => ScriptLanguage.Python;

        /// <inheritdoc />
        public override ScriptSession CreateSession()
        {
            return new Session();
        }

        sealed class Session : ScriptSession
        {
            readonly ChowScope _scope = new ChowScope();

            public override object Compile(string source)
            {
                return ChowEngine.Compile(source);
            }

            public override void Execute(object compiled)
            {
                ChowEngine.Run((ChowProgram)compiled, _scope);
            }

            public override long GetNumber(string name)
            {
                return _scope[name];
            }

            public override void SetNumber(string name, long value)
            {
                _scope[name] = value;
            }

            public override void RegisterAdd()
            {
                Func<ChowObject, ChowObject, ChowObject> add = (a, b) => (long)a + (long)b;
                _scope["add"] = add;
            }

            public override Func<long, long> BindFunction(string name)
            {
                var function = _scope[name];
                return x => function.CallSelf((ChowObject)x);
            }
        }
    }
}
