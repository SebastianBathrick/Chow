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
        const int ListLength = 100;

        static readonly string[] RecordFields = { "health", "armor", "speed", "x", "y" };

        readonly EngineAdapter _adapter;
        readonly Workload _workload;
        readonly string _source;
        readonly ScriptSession _session;
        readonly object _compiled;
        readonly Func<long, long> _step;
        readonly Func<long[], long> _consume;
        readonly Action<long, long[]> _produce;
        readonly long[] _numbers;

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
                case WorkloadDriver.ListIn:
                    _session.Execute(_compiled);
                    _consume = _session.BindListFunction("total");
                    _numbers = new long[ListLength];
                    break;
                case WorkloadDriver.ListOut:
                    _session.Execute(_compiled);
                    _produce = _session.BindListSource("make");
                    _numbers = new long[ListLength];
                    break;
                case WorkloadDriver.DictIn:
                    _session.Execute(_compiled);
                    _consume = _session.BindRecordFunction("score", RecordFields);
                    _numbers = new long[RecordFields.Length];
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

                case WorkloadDriver.ListIn:
                case WorkloadDriver.DictIn:
                {
                    var consume = _consume;
                    var numbers = _numbers;
                    long total = 0;

                    // Every run starts from the same numbers and every call gets different ones.
                    for (var i = 0; i < numbers.Length; i++)
                    {
                        numbers[i] = i;
                    }

                    for (var i = 0; i < _workload.Iterations; i++)
                    {
                        numbers[i % numbers.Length] = i % 1000;
                        total += consume(numbers);
                    }

                    return total;
                }

                case WorkloadDriver.ListOut:
                {
                    var produce = _produce;
                    var numbers = _numbers;
                    long total = 0;

                    for (var i = 0; i < _workload.Iterations; i++)
                    {
                        produce(i, numbers);

                        foreach (var number in numbers)
                        {
                            total += number;
                        }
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
