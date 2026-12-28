using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace Chow.Unity.Tests
{
    /// <summary>
    /// Not a pass or fail test. It logs what a thousand components cost each frame, so the cost of
    /// the design can be watched as it grows. Run it on its own, by name.
    /// <para>
    /// The time of each of Unity's phases is taken between two components that run first and last
    /// in it, so the Editor's own work and the frame rate cap don't count.
    /// </para>
    /// </summary>
    [TestFixture]
    [Explicit("A measurement, not a test. Run it by name.")]
    [Category("Measurement")]
    public class CostMeasurement : BridgeTestBase
    {
        const int ComponentCount = 1000;
        const int WarmUpFrames = 20;
        const int MeasuredFrames = 200;

        [UnityTest]
        public IEnumerator ThousandComponents_CostPerFrame()
        {
            var scope = NewScope(
                "class Empty:\n    pass\n" +
                "class EmptyUpdate:\n    def update(self):\n        pass\n" +
                "class CountingUpdate:\n    def __init__(self):\n        self.count = 0\n" +
                "    def update(self):\n        self.count = self.count + 1\n");

            var report = new StringBuilder();
            report.AppendLine($"COST {ComponentCount} components, median of {MeasuredFrames} frames, microseconds per frame");
            report.AppendLine("COST case | Update | LateUpdate | FixedUpdate | whole frame");

            yield return Measure("nothing", report, gameObject => { });
            yield return Measure("C# MonoBehaviour with four empty events", report, gameObject =>
            {
                gameObject.AddComponent<FourEmptyEvents>();
            });
            yield return Measure("ChowMonoBehaviour with no class", report, gameObject =>
            {
                gameObject.AddComponent<ChowMonoBehaviour>();
            });
            yield return Measure("Chow class with no events", report, gameObject =>
            {
                gameObject.AddComponent<ChowMonoBehaviour>().SetClass(scope["Empty"]);
            });
            yield return Measure("Chow class with an empty update", report, gameObject =>
            {
                gameObject.AddComponent<ChowMonoBehaviour>().SetClass(scope["EmptyUpdate"]);
            });
            yield return Measure("Chow class whose update adds 1 to a counter", report, gameObject =>
            {
                gameObject.AddComponent<ChowMonoBehaviour>().SetClass(scope["CountingUpdate"]);
            });

            report.AppendLine($"COST OnGUI calls seen by the C# components: {FourEmptyEvents.OnGuiCalls}");
            Debug.Log(report.ToString());
        }

        IEnumerator Measure(string caseName, StringBuilder report, System.Action<GameObject> addComponent)
        {
            var times = new PhaseTimes();
            var objects = new List<GameObject>();
            var timers = new GameObject("Timers");
            timers.AddComponent<PhaseStart>().Times = times;
            timers.AddComponent<PhaseEnd>().Times = times;
            objects.Add(timers);

            for (var i = 0; i < ComponentCount; i++)
            {
                var gameObject = new GameObject("Measured");
                addComponent(gameObject);
                objects.Add(gameObject);
            }

            yield return Frames(WarmUpFrames);

            times.IsRecording = true;
            var frames = new List<long>(MeasuredFrames);
            var previous = Stopwatch.GetTimestamp();

            for (var i = 0; i < MeasuredFrames; i++)
            {
                yield return null;

                var now = Stopwatch.GetTimestamp();
                frames.Add(now - previous);
                previous = now;
            }

            times.IsRecording = false;

            foreach (var gameObject in objects)
            {
                Object.DestroyImmediate(gameObject);
            }

            report.AppendLine(
                $"COST {caseName} | {Median(times.Update):F1} | {Median(times.LateUpdate):F1} | " +
                $"{Median(times.FixedUpdate):F1} | {Median(frames):F1}");

            yield return Frames(2);
        }

        static double Median(List<long> ticks)
        {
            if (ticks.Count == 0)
            {
                return double.NaN;
            }

            ticks.Sort();

            return ticks[ticks.Count / 2] * 1000000.0 / Stopwatch.Frequency;
        }
    }

    /// <summary>How long each of Unity's phases took, in Stopwatch ticks, one entry a frame.</summary>
    class PhaseTimes
    {
        public bool IsRecording;
        public long UpdateStart;
        public long LateUpdateStart;
        public long FixedUpdateStart;
        public readonly List<long> Update = new List<long>();
        public readonly List<long> LateUpdate = new List<long>();
        public readonly List<long> FixedUpdate = new List<long>();
    }

    /// <summary>Runs before every other component in each phase, and notes the time.</summary>
    [DefaultExecutionOrder(-30000)]
    class PhaseStart : MonoBehaviour
    {
        public PhaseTimes Times;

        void Update() => Times.UpdateStart = Stopwatch.GetTimestamp();

        void LateUpdate() => Times.LateUpdateStart = Stopwatch.GetTimestamp();

        void FixedUpdate() => Times.FixedUpdateStart = Stopwatch.GetTimestamp();
    }

    /// <summary>Runs after every other component in each phase, and records how long it took.</summary>
    [DefaultExecutionOrder(30000)]
    class PhaseEnd : MonoBehaviour
    {
        public PhaseTimes Times;

        void Update() => Record(Times.Update, Times.UpdateStart);

        void LateUpdate() => Record(Times.LateUpdate, Times.LateUpdateStart);

        void FixedUpdate() => Record(Times.FixedUpdate, Times.FixedUpdateStart);

        void Record(List<long> phase, long start)
        {
            if (Times.IsRecording)
            {
                phase.Add(Stopwatch.GetTimestamp() - start);
            }
        }
    }

    /// <summary>What Unity itself charges for the events ChowMonoBehaviour listens to.</summary>
    class FourEmptyEvents : MonoBehaviour
    {
        public static int OnGuiCalls;

        void Update()
        {
        }

        void FixedUpdate()
        {
        }

        void LateUpdate()
        {
        }

        void OnGUI()
        {
            OnGuiCalls++;
        }
    }
}
