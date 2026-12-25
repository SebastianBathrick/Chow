using System.Runtime.CompilerServices;
using Chow.Interpreter.VM;
using Chow.SourceData;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Checks ValueStack against Stack&lt;T&gt; as a reference model over long runs of random operations,
/// and that it holds an object for exactly as long as the object is on it.
/// </summary>
public class ValueStackTests
{
    const int OperationCount = 20000;
    const int PeekOneIn = 4;

    [TestCase(1, 70)] // net growth: the array is resized many times
    [TestCase(2, 50)] // hovers around a few values, crossing the starting capacity both ways
    [TestCase(3, 30)] // empty most of the time
    public void RandomOperations_MatchReferenceModel(int seed, int pushPercent)
    {
        var rng = new Random(seed);
        var stack = new ValueStack();
        var model = new Stack<SourceValue>();

        for (var step = 0; step < OperationCount; step++)
        {
            if (rng.Next(100) < pushPercent)
            {
                var value = RandomValue(rng);

                stack.Push(value);
                model.Push(value);
            }
            else if (model.Count > 0 && rng.Next(PeekOneIn) == 0)
            {
                AssertSameValue(stack.Peek(), model.Peek(), $"peek at step {step}");
            }
            else if (model.Count > 0)
            {
                AssertSameValue(stack.Pop(), model.Pop(), $"pop at step {step}");
            }

            Assert.That(stack.Count, Is.EqualTo(model.Count), $"count after step {step}");
        }

        // Whatever is left comes off in the model's order.
        while (model.Count > 0)
        {
            AssertSameValue(stack.Pop(), model.Pop(), $"drain with {model.Count} left");
        }

        Assert.That(stack.Count, Is.Zero);
    }

    [Test]
    public void Push_ObjectValue_IsHeldWhileOnStack()
    {
        var stack = new ValueStack();
        var pushed = PushNewObject(stack);

        CollectGarbage();

        // The control for the test below: a reference the stack holds does keep its object alive.
        Assert.That(pushed.IsAlive, Is.True);
        GC.KeepAlive(stack);
    }

    [Test]
    public void Pop_ObjectValue_IsNoLongerHeldByStack()
    {
        var stack = new ValueStack();
        var popped = PushAndPopNewObject(stack);

        CollectGarbage();

        Assert.That(popped.IsAlive, Is.False);
        GC.KeepAlive(stack);
    }

    #region Helpers

    // These two are not inlined, so no local or temporary of a test method can be what keeps the
    // object alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference PushNewObject(ValueStack stack)
    {
        var obj = new object();

        stack.Push(new SourceValue(obj));
        return new WeakReference(obj);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference PushAndPopNewObject(ValueStack stack)
    {
        var popped = PushNewObject(stack);

        stack.Pop();
        return popped;
    }

    static void CollectGarbage()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    static SourceValue RandomValue(Random rng)
    {
        switch (rng.Next(5))
        {
            case 0:
                return SourceValue.None;
            case 1:
                return new SourceValue(rng.Next(2) == 0);
            case 2:
                return new SourceValue(rng.NextInt64());
            case 3:
                return new SourceValue(rng.NextDouble());
            default:
                return new SourceValue("s" + rng.Next(1000));
        }
    }

    static void AssertSameValue(SourceValue actual, SourceValue expected, string what)
    {
        Assert.That(actual.DataType, Is.EqualTo(expected.DataType), what);
        Assert.That(actual.Equals(expected), Is.True, what);
    }

    #endregion
}
