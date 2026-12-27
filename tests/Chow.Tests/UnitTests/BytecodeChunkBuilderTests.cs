using Chow.Bytecode;
using Chow.SourceData;

namespace Chow.Tests.UnitTests;

public class BytecodeChunkBuilderTests
{
    const int FirstLine = 3;
    const int SecondLine = 7;

    [Test]
    public void Build_AfterAdds_ChunkHoldsWhatWasAdded()
    {
        var builder = new BytecodeChunkBuilder();
        var constIdx = builder.RegisterConstant(new SourceValue(42L));
        var nameIdx = builder.RegisterVariableName("x");

        builder.Add(OperationCode.PushConstantValue, FirstLine, constIdx);
        builder.Add(OperationCode.AssignLocal, SecondLine, nameIdx);

        var chunk = builder.Build();

        Assert.That(chunk.Instructions, Has.Length.EqualTo(2));
        Assert.That(chunk.Instructions[0].Code, Is.EqualTo(OperationCode.PushConstantValue));
        Assert.That(chunk.Instructions[0].Operand, Is.EqualTo(constIdx));
        Assert.That(chunk.Instructions[1].Code, Is.EqualTo(OperationCode.AssignLocal));
        Assert.That(chunk.Instructions[1].Operand, Is.EqualTo(nameIdx));
        Assert.That(chunk.GetLineIndex(0), Is.EqualTo(FirstLine));
        Assert.That(chunk.GetLineIndex(1), Is.EqualTo(SecondLine));
        Assert.That(chunk.ReadConstant(constIdx).ToLong(), Is.EqualTo(42L));
        Assert.That(chunk.GetVariableName(nameIdx), Is.EqualTo("x"));
    }

    [Test]
    public void Build_PatchedOperand_ChunkHoldsPatchedValue()
    {
        var builder = new BytecodeChunkBuilder();

        builder.Add(OperationCode.JumpIfFalse, FirstLine);
        builder.PatchOperand(0, 5);

        Assert.That(builder.Build().Instructions[0].Operand, Is.EqualTo(5));
    }

    [Test]
    public void Build_BuilderChangedAfterwards_ChunkIsUnchanged()
    {
        var builder = new BytecodeChunkBuilder();

        builder.Add(OperationCode.JumpIfFalse, FirstLine, 1);

        var chunk = builder.Build();

        builder.PatchOperand(0, 9);
        builder.Add(OperationCode.Pop, SecondLine);

        Assert.That(chunk.Instructions, Has.Length.EqualTo(1));
        Assert.That(chunk.Instructions[0].Operand, Is.EqualTo(1));
        Assert.That(builder.Build().Instructions, Has.Length.EqualTo(2));
    }

    [Test]
    public void Build_LocalSlots_ChunkHoldsTheTable()
    {
        var table = new LocalSlotTable(["x"]);

        Assert.That(new BytecodeChunkBuilder(table).Build().LocalSlots, Is.SameAs(table));
        Assert.That(new BytecodeChunkBuilder().Build().LocalSlots, Is.Null);
    }

    [Test]
    public void Empty_HasNoInstructions()
    {
        Assert.That(BytecodeChunk.Empty.Instructions, Is.Empty);
    }

    [Test]
    public void RegisterConstant_EqualValue_ReusesIndex()
    {
        var builder = new BytecodeChunkBuilder();
        var first = builder.RegisterConstant(new SourceValue("a"));
        var other = builder.RegisterConstant(new SourceValue(1L));
        var again = builder.RegisterConstant(new SourceValue("a"));

        Assert.That(again, Is.EqualTo(first));
        Assert.That(other, Is.Not.EqualTo(first));
    }

    [Test]
    public void RegisterConstantByReference_DistinctObjects_GetSeparateIndexes()
    {
        var builder = new BytecodeChunkBuilder();
        var set = new SourceValue(new SourceSet(isFrozen: true));
        var equalSet = new SourceValue(new SourceSet(isFrozen: true));

        var first = builder.RegisterConstantByReference(set);
        var other = builder.RegisterConstantByReference(equalSet);
        var again = builder.RegisterConstantByReference(set);

        Assert.That(again, Is.EqualTo(first));
        Assert.That(other, Is.Not.EqualTo(first));
    }

    [Test]
    public void RegisterVariableName_SameName_ReusesIndex()
    {
        var builder = new BytecodeChunkBuilder();
        var first = builder.RegisterVariableName("x");
        var other = builder.RegisterVariableName("y");
        var again = builder.RegisterVariableName("x");

        Assert.That(again, Is.EqualTo(first));
        Assert.That(other, Is.Not.EqualTo(first));
        Assert.That(builder.FindVariableName("y"), Is.EqualTo(other));
    }
}
