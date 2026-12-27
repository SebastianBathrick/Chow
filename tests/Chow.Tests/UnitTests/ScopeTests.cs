using Chow.Bytecode;
using Chow.SourceData;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Checks that a <see cref="Scope"/> answers the same through the members that take a name whether it
/// keeps its variables in slots or in a dictionary.
/// </summary>
public class ScopeTests
{
    const int OperationCount = 5000;

    [TestCase(1, 1)]
    [TestCase(2, 5)]
    [TestCase(3, LocalSlotTable.MaxSlots)]
    public void RandomOperations_SlotsMatchDictionary(int seed, int localCount)
    {
        var rng = new Random(seed);
        var names = Enumerable.Range(0, localCount).Select(i => $"v{i}").ToList();
        var slots = new Scope(null, new LocalSlotTable(names));
        var dictionary = new Scope();

        for (var step = 0; step < OperationCount; step++)
        {
            var slot = rng.Next(localCount);
            var value = rng.Next(4) == 0 ? SourceValue.None : new SourceValue((long)step);

            // Read before the assignment, so that unassigned locals are compared too.
            AssertSameAnswers(slots, dictionary, names[slot]);

            if (rng.Next(2) == 0)
            {
                slots.AssignSlotValue(slot, ref value);
            }
            else
            {
                slots.AssignVariableValue(names[slot], ref value);
            }

            dictionary.AssignVariableValue(names[slot], ref value);

            AssertSameAnswers(slots, dictionary, names[slot]);
            Assert.That(slots.GetSlotValue(slot), Is.EqualTo(value));
        }
    }

    [Test]
    public void IsSlotAssigned_AssignedNone_DiffersFromUnassigned()
    {
        var scope = new Scope(null, new LocalSlotTable(["a", "b"]));
        var none = SourceValue.None;

        scope.AssignSlotValue(0, ref none);

        Assert.That(scope.IsSlotAssigned(0), Is.True);
        Assert.That(scope.IsSlotAssigned(1), Is.False);
        Assert.That(scope.TryGetVariableValue("a", out _), Is.True);
        Assert.That(scope.TryGetVariableValue("b", out _), Is.False);
        Assert.That(scope.Count, Is.EqualTo(1));
    }

    [Test]
    public void NameWithNoSlot_IsNeverBound()
    {
        var scope = new Scope(null, new LocalSlotTable(["a"]));
        var value = new SourceValue(1L);

        Assert.That(scope.ContainsVariable("other"), Is.False);
        Assert.That(scope.TryGetVariableValue("other", out _), Is.False);
        Assert.Throws<KeyNotFoundException>(() => scope.GetVariableValue("other"));
        Assert.Throws<InvalidOperationException>(() => scope.AssignVariableValue("other", ref value));
    }

    [Test]
    public void Constructor_NoTable_KeepsVariablesByName()
    {
        var parent = new Scope();
        var scope = new Scope(parent, null);
        var value = new SourceValue(1L);

        scope.AssignVariableValue("anything", ref value);

        Assert.That(scope.HasSlots, Is.False);
        Assert.That(scope.Parent, Is.SameAs(parent));
        Assert.That(scope.GetVariableValue("anything"), Is.EqualTo(value));
    }

    static void AssertSameAnswers(Scope slots, Scope dictionary, string name)
    {
        var isBound = dictionary.TryGetVariableValue(name, out var expected);

        Assert.That(slots.TryGetVariableValue(name, out var actual), Is.EqualTo(isBound));
        Assert.That(slots.ContainsVariable(name), Is.EqualTo(isBound));
        Assert.That(slots.Count, Is.EqualTo(dictionary.Count));

        if (isBound)
        {
            Assert.That(actual, Is.EqualTo(expected));
            Assert.That(slots.GetVariableValue(name), Is.EqualTo(expected));
        }
    }
}
