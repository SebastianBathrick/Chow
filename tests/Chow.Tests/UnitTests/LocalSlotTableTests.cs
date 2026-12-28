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

    // The name of a built-in is most likely the built-in, so it is read through an index of its own.
    // Not when it is one of the function's locals, or declared global, which skips the scopes between.
    [TestCase("def f():\n    return len", OperationCode.PushBuiltInOrVariable)]
    [TestCase("def f():\n    return f'{len}'", OperationCode.PushBuiltInOrVariable)]
    [TestCase("def f(len):\n    return len", OperationCode.PushLocalSlotValue)]
    [TestCase("def f():\n    global len\n    return len", OperationCode.PushGlobalValue)]
    [TestCase("def f():\n    return other", OperationCode.PushVariableValue)]
    [TestCase("def f():\n    other += 1", OperationCode.PushLocalSlotValue)]
    public void Compile_NameReadInFunction_UsesTheInstructionForItsKind(string source, object expected)
    {
        var codes = CompileFunction(source).Instructions.Select(instr => instr.Code).ToList();
        OperationCode[] reads =
        [
            OperationCode.PushBuiltInOrVariable, OperationCode.PushLocalSlotValue, OperationCode.PushGlobalValue,
            OperationCode.PushVariableValue, OperationCode.PushModuleValue
        ];

        Assert.That(codes.Where(code => reads.Contains(code)), Is.EqualTo(new[] { (OperationCode)expected }));
    }

    // A name that an enclosing function assigns anywhere is read from the functions around this one,
    // so neither a global nor a built-in of that name can stand in for it.
    [TestCase("def f():\n    x = 1\n    def g():\n        return x")]
    [TestCase("def f(len):\n    def g():\n        return len")]
    [TestCase("def f():\n    def g():\n        return f'{x}'\n    x = 1")]
    [TestCase("def f():\n    x = 1\n    def m():\n        def g():\n            return x")]
    public void Compile_EnclosingFunctionsLocal_IsReadAsNonlocal(string source)
    {
        var chunk = CompileFunction(source);

        while (FindFunction(chunk) is { } inner)
        {
            chunk = inner;
        }

        var codes = chunk.Instructions.Select(instr => instr.Code).ToList();

        Assert.That(codes, Does.Contain(OperationCode.PushNonLocalValue));
        Assert.That(codes, Does.Not.Contain(OperationCode.PushVariableValue));
        Assert.That(codes, Does.Not.Contain(OperationCode.PushBuiltInOrVariable));
    }

    [Test]
    public void Compile_BuiltInNameInModule_IsReadByIndex()
    {
        var codes = VirtualMachine.Compile("len").Instructions.Select(instr => instr.Code).ToList();

        Assert.That(codes, Does.Contain(OperationCode.PushBuiltInOrVariable));
        Assert.That(codes, Does.Not.Contain(OperationCode.PushModuleValue));
    }

    // A function with too many locals for slots keeps them by name, so a local called len is found by
    // the same walk that ends at the built-in.
    [TestCase("", 2L)]
    [TestCase("    def len(items):\n        return 99\n", 99L)]
    public void Run_BuiltInNameInFunctionWithoutSlots_LocalComesFirst(string localLen, long expected)
    {
        var locals = string.Concat(Enumerable.Range(0, LocalSlotTable.MaxSlots + 1).Select(i => $"    v{i} = {i}\n"));

        var result = ChowEngine.Run($"def f():\n{locals}{localLen}    return len([1, 2])\nf()");

        Assert.That(result, Is.EqualTo((ChowObject)expected));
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

    // The function that this code declares, or null.
    static BytecodeChunk? FindFunction(BytecodeChunk chunk)
    {
        foreach (var instr in chunk.Instructions.Where(instr => instr.Code == OperationCode.PushConstantValue))
        {
            if (chunk.ReadConstant(instr.Operand).ToObject() is FunctionDefinition definition)
            {
                return definition.BytecodeChunk;
            }
        }

        return null;
    }

    static string[] NamesOf(LocalSlotTable table)
    {
        return Enumerable.Range(0, table.Count).Select(table.GetName).ToArray();
    }

    #endregion
}
