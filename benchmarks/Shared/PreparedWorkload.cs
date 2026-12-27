using System;
using Chow.Benchmarks.Workloads;

namespace Chow.Benchmarks.Engines
{
    /// <summary>
    /// One workload made ready to run on one engine. <see cref="Run"/> is the operation the
    /// harnesses time, and it plays the host's part for the workload's <see cref="WorkloadDriver"/>.
    /// </summary>
    public sealed class PreparedWorkload
    {
        readonly EngineAdapter _adapter;
        readonly Workload _workload;
        readonly string _source;
        readonly ScriptSession _session;
        readonly object _compiled;
        readonly Func<long, long> _step;

        PreparedWorkload(EngineAdapter adapter, Workload workload)
        {
            _adapter = adapter;
            _workload = workload;
            _source = workload.GetSource(adapter.Language);

            if (workload.Driver == WorkloadDriver.Startup)
            {
                return;
            }

            _session = adapter.CreateSession();
            _compiled = _session.Compile(_source);

            switch (workload.Driver)
            {
                case WorkloadDriver.HostAdd:
                    _session.RegisterAdd();
                    break;
                case WorkloadDriver.CallStep:
                    _session.Execute(_compiled);
                    _step = _session.BindFunction("step");
                    break;
            }
        }

        /// <summary>
        /// Prepares <paramref name="workload"/> on <paramref name="adapter"/> and runs it once,
        /// throwing unless the result is the expected one. A port that computes something else
        /// never gets as far as being timed.
        /// </summary>
        public static PreparedWorkload Prepare(EngineAdapter adapter, Workload workload)
        {
            var prepared = new PreparedWorkload(adapter, workload);
            var result = prepared.Run();

            if (result != workload.Expected)
            {
                throw new InvalidOperationException(
                    adapter.Name + " gave " + result + " for " + workload.Name
                    + ", expected " + workload.Expected);
            }

            return prepared;
        }

        /// <summary>Runs the workload once and returns its result.</summary>
        public long Run()
        {
            switch (_workload.Driver)
            {
                case WorkloadDriver.Script:
                case WorkloadDriver.HostAdd:
                    _session.Execute(_compiled);
                    return _session.GetNumber("result");

                case WorkloadDriver.CallStep:
                {
                    var step = _step;
                    long value = 1;

                    for (var i = 0; i < _workload.Iterations; i++)
                    {
                        value = step(value);
                    }

                    return value;
                }

                case WorkloadDriver.SetRunGet:
                {
                    long total = 0;

                    for (var i = 0; i < _workload.Iterations; i++)
                    {
                        _session.SetNumber("price", i);
                        _session.SetNumber("quantity", 3);
                        _session.Execute(_compiled);
                        total += _session.GetNumber("total");
                    }

                    return total;
                }

                case WorkloadDriver.Startup:
                {
                    var session = _adapter.CreateSession();
                    session.Execute(session.Compile(_source));
                    return session.GetNumber("result");
                }

                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}
