using Chow.Bytecode;
using Chow.Interpreter;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Covers <see cref="LocalSlotTable"/> and which names compiling a function gives a slot.
/// </summary>
public class LocalSlotTableTests
{
    #region Table

    // Short tables are scanned and long ones are hashed, on either side of eight names.
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(8)]
    [TestCase(9)]
    [TestCase(LocalSlotTable.MaxSlots)]
    public void TryGetSlot_EachName_ReturnsItsPosition(int count)
    {
        var table = new LocalSlotTable(Enumerable.Range(0, count).Select(i => $"v{i}").ToList());

        Assert.That(table.Count, Is.EqualTo(count));
        Assert.That(table.TryGetSlot("other", out _), Is.False);

        for (var i = 0; i < table.Count; i++)
        {
            Assert.That(table.TryGetSlot(table.GetName(i), out var slot), Is.True);
            Assert.That(slot, Is.EqualTo(i));
        }
    }

    [Test]
    public void Constructor_ListChangedAfterwards_TableIsUnchanged()
    {
        List<string> names = ["a"];
        var table = new LocalSlotTable(names);

        names[0] = "b";

        Assert.That(table.GetName(0), Is.EqualTo("a"));
    }

    [Test]
    public void Constructor_MoreNamesThanSlots_Throws()
    {
        var names = Enumerable.Range(0, LocalSlotTable.MaxSlots + 1).Select(i => $"v{i}").ToList();

        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new LocalSlotTable(names));
    }

    #endregion

    #region Compiled Functions

    [Test]
    public void Compile_Function_GivesParametersThenBindingsSlots()
    {
        var table = CompileFunction(
            """
            def f(a, b):
                c = a
                for d in b:
                    a = d
                def e():
                    hidden = 1
                class G:
                    field = 1
                return len(b)
            """).LocalSlots;

        Assert.That(NamesOf(table), Is.EqualTo(new[] { "a", "b", "c", "d", "e", "G" }));
    }

    [Test]
    public void Compile_GlobalAndNonlocalNames_GetNoSlot()
    {
        var outer = CompileFunction(
            """
            def outer():
                n = 1
                def inner():
                    global g
                    nonlocal n
                    g = n
                    n = 2
                    own = 3
            """);

        var inner = ((FunctionDefinition)outer.ReadConstant(1).ToObject()).BytecodeChunk;

        Assert.That(NamesOf(outer.LocalSlots), Is.EqualTo(new[] { "n", "inner" }));
        Assert.That(NamesOf(inner.LocalSlots), Is.EqualTo(new[] { "own" }));
    }

    [Test]
    public void Compile_Module_HasNoTable()
    {
        Assert.That(VirtualMachine.Compile("x = 1").LocalSlots, Is.Null);
    }

    // Module code runs in the scope that holds its names, so it neither walks up the scopes nor looks
    // for the module scope.
    [Test]
    public void Compile_ModuleNames_UseTheCurrentScopeDirectly()
    {
        var codes = VirtualMachine.Compile("x = 1\nx").Instructions.Select(instr => instr.Code).ToList();

        Assert.That(codes, Does.Contain(OperationCode.AssignLocal));
        Assert.That(codes, Does.Contain(OperationCode.PushModuleValue));
        Assert.That(codes, Does.Not.Contain(OperationCode.PushVariableValue));
        Assert.That(codes, Does.Not.Contain(OperationCode.PushGlobalValue));
    }

    [Test]
    public void Compile_GlobalInFunction_UsesTheGlobalInstructions()
    {
        var codes = CompileFunction("def f():\n    global x\n    x = 1\n    return x")
            .Instructions.Select(instr => instr.Code).ToList();

        Assert.That(codes, Does.Contain(OperationCode.AssignGlobal));
        Assert.That(codes, Does.Contain(OperationCode.PushGlobalValue));
        Assert.That(codes, Does.Not.Contain(OperationCode.PushModuleValue));
    }

    [TestCase(LocalSlotTable.MaxSlots, true)]
    [TestCase(LocalSlotTable.MaxSlots + 1, false)]
    public void Compile_FunctionAtTheSlotLimit_HasTableOnlyWhenItFits(int localCount, bool hasTable)
    {
        var body = string.Concat(Enumerable.Range(0, localCount).Select(i => $"    v{i} = {i}\n"));

        Assert.That(CompileFunction("def f():\n" + body).LocalSlots != null, Is.EqualTo(hasTable));
    }

    // The function's definition is the module chunk's first constant.
    static BytecodeChunk CompileFunction(string sourceCode)
    {
        return ((FunctionDefinition)VirtualMachine.Compile(sourceCode).ReadConstant(0).ToObject()).BytecodeChunk;
    }

    static string[] NamesOf(LocalSlotTable table)
    {
        return Enumerable.Range(0, table.Count).Select(table.GetName).ToArray();
    }

    #endregion
}
