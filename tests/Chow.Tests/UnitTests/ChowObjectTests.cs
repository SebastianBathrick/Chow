using System.Numerics;
using Chow;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.Tests.UnitTests;

[TestFixture]
public class ChowObjectTests
{
    #region Helpers

    static ChowObject CreateEmptyList()
    {
        return new(new(new SourceList()));
    }

    static ChowObject CreateEmptyDictionary()
    {
        return new(new(new SourceDict()));
    }

    static bool IsSameAtListIndex(ChowObject list, int index, ChowObject item)
    {
        return list[index] == item;
    }

    static ChowObject CreateOneElementList(string item)
    {
        var list = ChowObject.CreateList();
        list.CallMethod("append", item);
        return list;
    }

    static ChowObject CreateDictionaryWithEntry(string key, string value)
    {
        var dictionary = ChowObject.CreateDictionary();
        dictionary[key] = value;
        return dictionary;
    }

    #endregion

    #region Properties

    [Test]
    public void None_Singleton_EqualsSelfAndNoneConstant()
    {
        var none = ChowObject.None;

        Assert.That(none == ChowObject.None, Is.True);
    }

    [Test]
    public void None_NotEqualToNullChowValueReference()
    {
        ChowObject nullObject = null!;

        Assert.That(nullObject != ChowObject.None, Is.True);
    }

    [Test]
    public void Length_EmptyList_ReturnsZero()
    {
        var list = ChowObject.CreateList();

        Assert.That(list.Length, Is.Zero);
    }

    [Test]
    public void Length_ListAfterTwoAppends_ReturnsTwo()
    {
        var list = ChowObject.CreateList();

        list.CallMethod("append", "first");
        list.CallMethod("append", "second");

        Assert.That(list.Length, Is.EqualTo(2));
    }

    [Test]
    public void Length_EmptyDictionary_ReturnsZero()
    {
        var dictionary = ChowObject.CreateDictionary();

        Assert.That(dictionary.Length, Is.Zero);
    }

    [Test]
    public void Length_DictionaryAfterOneEntry_ReturnsOne()
    {
        var dictionary = CreateDictionaryWithEntry("key", "@object");

        Assert.That(dictionary.Length, Is.EqualTo(1));
    }

    [Test]
    public void IndexerGet_ListIndex_ReturnsStoredItem()
    {
        var list = CreateOneElementList("item");

        Assert.That(list[0L] == "item", Is.True);
    }

    [Test]
    public void IndexerGet_DictionaryKey_ReturnsStoredValue()
    {
        var dictionary = CreateDictionaryWithEntry("key", "@object");

        Assert.That(dictionary["key"] == "@object", Is.True);
    }

    [Test]
    public void SetIndexer_InsertAtValidListIndex_AssignedItemAtValidListIndex()
    {
        var list = CreateOneElementList("wrong");

        list[0L] = "correct";
        
        Assert.That(list[0L] == "correct", Is.True);
    }

    [Test]
    public void SetIndexer_DictionaryKey_AssignedValueAtKey()
    {
        var dictionary = ChowObject.CreateDictionary();

        dictionary["key"] = "@object";

        Assert.That(dictionary["key"] == "@object", Is.True);
    }

    #endregion

    #region Factory Methods
    
    [Test]
    public void CreateList_NoArgs_ReturnEmptyList()
    {
        var list = ChowObject.CreateList();
        
        Assert.That(list == CreateEmptyList(), Is.True);
    }

    [Test]
    public void CreateDictionary_NoArgs_ReturnEmptyDictionary()
    {
        var dictionary = ChowObject.CreateDictionary();

        Assert.That(dictionary == CreateEmptyDictionary(), Is.True);
    }

    #endregion

    #region Attribute Methods

    [Test]
    public void GetAttribute_ListAppendMethod_ReturnsNonNoneValue()
    {
        var list = ChowObject.CreateList();

        Assert.That(list.GetAttribute("append") != ChowObject.None, Is.True);
    }

    [Test]
    public void GetAttribute_TwiceSameName_ReturnsEqualValues()
    {
        var list = ChowObject.CreateList();

        var first = list.GetAttribute("append");
        var second = list.GetAttribute("append");

        Assert.That(first == second, Is.True);
    }

    [Test]
    public void GetAttribute_MethodOfAnotherList_ReturnsUnequalValue()
    {
        var first = ChowObject.CreateList().GetAttribute("append");
        var second = ChowObject.CreateList().GetAttribute("append");

        Assert.That(first == second, Is.False);
    }

    [Test]
    public void GetAttribute_BuiltInMethod_ReadsAsPythonsBuiltInMethod()
    {
        var append = ChowObject.CreateList().GetAttribute("append");

        // CPython adds " at 0x..." before the closing bracket. Chow leaves addresses out.
        Assert.That(append.ToString(), Is.EqualTo("<built-in method append of list object>"));
    }

    [TestCase("x = [1]", "list")]
    [TestCase("x = {1: 2}", "dict")]
    [TestCase("x = {1: 2}.keys()", "dict_keys")]
    [TestCase("x = set([1])", "set")]
    [TestCase("x = frozenset([1])", "frozenset")]
    public void GetAttribute_UnknownNameOnBuiltInType_ThrowsAttributeError(string sourceCode, string typeName)
    {
        var target = RunAndGet(sourceCode, "x");

        var exception = Assert.Throws<AttributeException>(() => target.GetAttribute("nope"));

        Assert.That(exception!.Message, Is.EqualTo($"AttributeError: '{typeName}' object has no attribute 'nope'"));
    }

    #endregion

    #region Call Self Method Methods

    [Test]
    public void Call_SingleItemListAppend_ListWithSingleItem()
    {
        var list = ChowObject.CreateList();
        var item = "item";
        
        list.CallMethod("append", item);
        
        Assert.That(IsSameAtListIndex(list, 0, item), Is.True);
    }

    [Test]
    public void Call_DictionaryClear_EmptiesDictionary()
    {
        var dictionary = CreateDictionaryWithEntry("key", "@object");

        dictionary.CallMethod("clear");

        Assert.That(dictionary.Length, Is.Zero);
    }

    [Test]
    public void CallMethod_UnknownName_ThrowsAttributeError()
    {
        var list = ChowObject.CreateList();

        var exception = Assert.Throws<AttributeException>(() => list.CallMethod("nope"));

        Assert.That(exception!.Message, Is.EqualTo("AttributeError: 'list' object has no attribute 'nope'"));
    }

    // A frozenset has no mutating methods for a host either, so it can't be changed through one.
    [Test]
    public void CallMethod_AddOnFrozenSet_ThrowsAttributeErrorAndLeavesItUnchanged()
    {
        var frozenSet = RunAndGet("x = frozenset([1])", "x");

        var exception = Assert.Throws<AttributeException>(() => frozenSet.CallMethod("add", 2L));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.Message, Is.EqualTo("AttributeError: 'frozenset' object has no attribute 'add'"));
            Assert.That(frozenSet.ToString(), Is.EqualTo("frozenset({1})"));
        });
    }

    [Test]
    public void CallMethod_WrongArgumentCount_ThrowsTypeErrorWithPythonMessage()
    {
        var list = ChowObject.CreateList();

        var exception = Assert.Throws<DataTypeException>(() => list.CallMethod("append"));

        Assert.That(exception!.Message, Is.EqualTo("TypeError: list.append() takes exactly one argument (0 given)"));
    }

    #endregion

    #region As Method

    [Test]
    public void As_BoolTrue_ReturnsTrue()
    {
        ChowObject @object = true;

        Assert.That(@object.As<bool>(), Is.True);
    }

    [Test]
    public void As_LongValue_ReturnsSameLong()
    {
        ChowObject @object = 42L;

        Assert.That(@object.As<long>(), Is.EqualTo(42L));
    }

    [Test]
    public void As_DoubleValue_ReturnsSameDouble()
    {
        ChowObject @object = 3.5;

        Assert.That(@object.As<double>(), Is.EqualTo(3.5));
    }

    [Test]
    public void As_StringValue_ReturnsSameString()
    {
        ChowObject @object = "hello";

        Assert.That(@object.As<string>(), Is.EqualTo("hello"));
    }

    [Test]
    public void As_None_ReturnsNull()
    {
        Assert.That(ChowObject.None.As<object>(), Is.Null);
    }

    [Test]
    public void As_StringOnLong_ThrowsInvalidCastException()
    {
        ChowObject @object = 42L;

        Assert.Throws<InvalidCastException>(() => @object.As<string>());
    }

    #endregion

    #region Implicit Operators

    [Test]
    public void ImplicitToChowValue_Bool_RoundTripsViaConversion()
    {
        ChowObject @object = true;

        Assert.That((bool)@object, Is.True);
    }

    [Test]
    public void ImplicitToChowValue_Long_RoundTripsViaConversion()
    {
        ChowObject @object = 42L;

        Assert.That((long)@object, Is.EqualTo(42L));
    }

    [Test]
    public void ImplicitToChowValue_Double_RoundTripsViaConversion()
    {
        ChowObject @object = 3.5;

        Assert.That((double)@object, Is.EqualTo(3.5));
    }

    [Test]
    public void ImplicitToChowValue_String_RoundTripsViaConversion()
    {
        ChowObject @object = "hello";

        Assert.That(@object.ToString(), Is.EqualTo("hello"));
    }

    [Test]
    public void ImplicitFromChowValue_Bool_MatchesExpectedScalar()
    {
        ChowObject @object = true;

        bool scalar = @object;

        Assert.That(scalar, Is.True);
    }

    [Test]
    public void ImplicitFromChowValue_Long_MatchesExpectedScalar()
    {
        ChowObject @object = 42L;

        long scalar = @object;

        Assert.That(scalar, Is.EqualTo(42L));
    }

    [Test]
    public void ImplicitFromChowValue_Double_MatchesExpectedScalar()
    {
        ChowObject @object = 3.5;

        double scalar = @object;

        Assert.That(scalar, Is.EqualTo(3.5));
    }

    [Test]
    public void ImplicitFromChowValue_String_MatchesExpectedScalar()
    {
        ChowObject @object = "hello";

        string scalar = @object.As<string>();

        Assert.That(scalar, Is.EqualTo("hello"));
    }

    [Test]
    public void Equality_SameReference_ReturnsTrue()
    {
        ChowObject @object = "same";
        var sameReference = @object;

        Assert.That(@object == sameReference, Is.True);
    }

    [Test]
    public void Equality_EqualScalars_ReturnsTrue()
    {
        ChowObject left = 42L;
        ChowObject right = 42L;

        Assert.That(left == right, Is.True);
    }

    [Test]
    public void Equality_DifferentScalars_ReturnsFalse()
    {
        ChowObject left = 42L;
        ChowObject right = 43L;

        Assert.That(left == right, Is.False);
    }

    [Test]
    public void Equality_NullReferences_ReturnsTrue()
    {
        ChowObject left = null!;
        ChowObject right = null!;

        Assert.That(left == right, Is.True);
    }

    [Test]
    public void Equality_OneNullOneValue_ReturnsFalse()
    {
        ChowObject left = null!;
        ChowObject right = 42L;

        Assert.That(left == right, Is.False);
    }

    [Test]
    public void Inequality_DifferentScalars_ReturnsTrue()
    {
        ChowObject left = 42L;
        ChowObject right = 43L;

        Assert.That(left != right, Is.True);
    }

    [Test]
    public void Equality_ChowValueBool_MatchesValue()
    {
        ChowObject trueObject = true;
        ChowObject falseObject = false;
        ChowObject longObject = 42L;

        Assert.Multiple(() =>
        {
            Assert.That(trueObject == true, Is.True);
            Assert.That(falseObject == false, Is.True);
            Assert.That(longObject == false, Is.False);
        });
    }

    [Test]
    public void Equality_ChowValueLong_MatchesValue()
    {
        ChowObject @object = 42L;

        Assert.Multiple(() =>
        {
            Assert.That(@object == 42L, Is.True);
            Assert.That(@object != 43L, Is.True);
        });
    }

    [Test]
    public void Equality_ChowValueDouble_MatchesValue()
    {
        ChowObject doubleObject = 3.5;
        ChowObject longObject = 1L;

        Assert.Multiple(() =>
        {
            Assert.That(doubleObject == 3.5, Is.True);
            Assert.That(doubleObject != 4.5, Is.True);
            Assert.That(longObject == 1.0, Is.True);
        });
    }

    #endregion

    #region Ints Of Any Size

    [Test]
    public void ImplicitToChowValue_BigInteger_RoundTripsViaConversion()
    {
        var value = BigInteger.Pow(2, 64);

        ChowObject @object = value;

        Assert.Multiple(() =>
        {
            Assert.That((BigInteger)@object, Is.EqualTo(value));
            Assert.That(@object.ToString(), Is.EqualTo("18446744073709551616"));
        });
    }

    [Test]
    public void ImplicitToChowValue_BigIntegerThatFitsInLong_IsTheSameIntAsTheLong()
    {
        ChowObject fromBigInteger = new BigInteger(42);
        ChowObject fromLong = 42L;

        Assert.Multiple(() =>
        {
            Assert.That(fromBigInteger == fromLong, Is.True);
            Assert.That((long)fromBigInteger, Is.EqualTo(42L));
        });
    }

    [Test]
    public void ImplicitFromChowValue_BigInteger_ConvertsAsChowsIntDoes()
    {
        // Python: int(42) -> 42, int(True) -> 1, int(9.9) -> 9,
        //         int('18446744073709551616') -> 18446744073709551616
        ChowObject longObject = 42L;
        ChowObject boolObject = true;
        ChowObject doubleObject = 9.9;
        ChowObject stringObject = "18446744073709551616";

        Assert.Multiple(() =>
        {
            Assert.That((BigInteger)longObject, Is.EqualTo(new BigInteger(42)));
            Assert.That((BigInteger)boolObject, Is.EqualTo(BigInteger.One));
            Assert.That((BigInteger)doubleObject, Is.EqualTo(new BigInteger(9)));
            Assert.That((BigInteger)stringObject, Is.EqualTo(BigInteger.Pow(2, 64)));
        });
    }

    [Test]
    public void ImplicitFromChowValue_BigIntegerOnList_ThrowsTypeError()
    {
        var list = ChowObject.CreateList();

        var exception = Assert.Catch<RuntimeException>(() => _ = (BigInteger)list);

        Assert.That(exception!.ErrorName, Is.EqualTo("TypeError"));
    }

    [Test]
    public void ImplicitFromChowValue_LongOnIntPast64Bits_ThrowsOverflowError()
    {
        ChowObject @object = BigInteger.Pow(2, 64);

        var exception = Assert.Catch<RuntimeException>(() => _ = (long)@object);

        Assert.Multiple(() =>
        {
            Assert.That(exception!.ErrorName, Is.EqualTo("OverflowError"));
            Assert.That(exception.LineNumber, Is.Null);
            Assert.That(
                exception.Message,
                Is.EqualTo("OverflowError: Python int too large to convert to C long"));
        });
    }

    [Test]
    public void ImplicitFromChowValue_DoubleOnIntPast64Bits_ReturnsNearestDouble()
    {
        // Python: float(2**64) -> 1.8446744073709552e+19
        ChowObject @object = BigInteger.Pow(2, 64);

        Assert.That((double)@object, Is.EqualTo(18446744073709551616.0));
    }

    [Test]
    public void Create_BigInteger_ReturnsChowInt()
    {
        var value = BigInteger.Pow(2, 64);

        var @object = ChowObject.Create(value);

        Assert.Multiple(() =>
        {
            Assert.That(@object == value, Is.True);
            Assert.That(@object.As<BigInteger>(), Is.EqualTo(value));
        });
    }

    [Test]
    public void Equality_ChowValueBigInteger_MatchesValue()
    {
        var value = BigInteger.Pow(2, 64);
        ChowObject bigObject = value;
        ChowObject longObject = 42L;

        Assert.Multiple(() =>
        {
            Assert.That(bigObject == value, Is.True);
            Assert.That(bigObject != value + 1, Is.True);
            Assert.That(longObject == new BigInteger(42), Is.True);
            Assert.That(longObject != value, Is.True);
            Assert.That(bigObject == (ChowObject)value, Is.True);
            Assert.That(bigObject.GetHashCode(), Is.EqualTo(((ChowObject)value).GetHashCode()));
        });
    }

    [Test]
    public void Equality_IntPast64BitsWithLong_IsFalseWithoutThrowing()
    {
        ChowObject @object = BigInteger.Pow(2, 64);

        Assert.Multiple(() =>
        {
            Assert.That(@object == 0L, Is.False);
            Assert.That(@object != long.MaxValue, Is.True);
        });
    }

    [Test]
    public void Equality_ChowValueWithLongDoubleOrBigInteger_EachStillBinds()
    {
        // A comparison picks its operator by the host type on the right. If the BigInteger
        // operators made a comparison with a long or a double ambiguous, this would stop
        // compiling. (A comparison with an int, such as `value == 5`, has always been ambiguous
        // between the long and ChowObject operators, which is why these tests write 5L.)
        ChowObject @object = 5;
        long asLong = 5;
        var asDouble = 5.0;
        BigInteger asBigInteger = 5;

        Assert.Multiple(() =>
        {
            Assert.That(@object == 5L, Is.True);
            Assert.That(@object == asLong, Is.True);
            Assert.That(@object == 5.0, Is.True);
            Assert.That(@object == asDouble, Is.True);
            Assert.That(@object == asBigInteger, Is.True);
            Assert.That(@object != 6L, Is.True);
            Assert.That(@object != 5.5, Is.True);
            Assert.That(@object != asBigInteger + 1, Is.True);
        });
    }

    [Test]
    public void ToString_IntPast64Bits_ReturnsItsDigits()
    {
        ChowObject @object = -BigInteger.Pow(10, 30);

        Assert.That(@object.ToString(), Is.EqualTo("-1000000000000000000000000000000"));
    }

    #endregion

    #region Equality Methods

    [Test]
    public void Equals_BoxedChowValue_ReturnsTrueForEqualValues()
    {
        ChowObject left = 42L;
        object right = (ChowObject)42L;

        Assert.That(left, Is.EqualTo(right));
    }

    // Read twice, so a method is bound twice and a range is made twice.
    [TestCase("cow", true)]
    [TestCase("Cow", true)]
    [TestCase("cow.moo", true)]
    [TestCase("range(0, 3, 2)", true)]
    [TestCase("range(4, 4)", true)]
    [TestCase("Cow()", false)]
    public void Equals_ObjectReadTwice_MatchesPythonEquality(string expression, bool expected)
    {
        var scope = new ChowScope();
        ChowEngine.Run("class Cow:\n    def moo(self):\n        return 1\ncow = Cow()", scope);

        var first = ChowEngine.Run(expression, scope);
        var second = ChowEngine.Run(expression, scope);

        Assert.Multiple(() =>
        {
            Assert.That(first == second, Is.EqualTo(expected));
            Assert.That(ChowEngine.Run($"({expression}) == ({expression})", scope) == true, Is.EqualTo(expected));

            if (expected)
            {
                Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
            }
        });
    }

    [Test]
    public void GetHashCode_EqualRangesWrittenDifferently_SameHashCode()
    {
        var left = ChowEngine.Run("range(0, 3, 2)");
        var right = ChowEngine.Run("range(0, 4, 2)");

        Assert.Multiple(() =>
        {
            Assert.That(left == right, Is.True);
            Assert.That(left.GetHashCode(), Is.EqualTo(right.GetHashCode()));
        });
    }

    [Test]
    public void GetHashCode_EqualValues_SameHashCode()
    {
        ChowObject left = 42L;
        ChowObject right = 42L;

        Assert.That(left.GetHashCode(), Is.EqualTo(right.GetHashCode()));
    }

    #endregion

    #region ToString Method

    [Test]
    public void ToString_None_ReturnsNoneLiteral()
    {
        Assert.That(ChowObject.None.ToString(), Is.EqualTo("None"));
    }

    [Test]
    public void ToString_BoolTrue_ReturnsTrueLiteral()
    {
        ChowObject @object = true;

        Assert.That(@object.ToString(), Is.EqualTo("True"));
    }

    [Test]
    public void ToString_Long_ReturnsInvariantString()
    {
        ChowObject @object = 42L;

        Assert.That(@object.ToString(), Is.EqualTo("42"));
    }

    [Test]
    public void ToString_String_ReturnsSameString()
    {
        ChowObject @object = "hello";

        Assert.That(@object.ToString(), Is.EqualTo("hello"));
    }

    [Test]
    public void ToString_EmptyList_MatchesSourceRepresentation()
    {
        var list = ChowObject.CreateList();

        Assert.That(list.ToString(), Is.EqualTo(CreateEmptyList().ToString()));
    }

    #endregion

    #region Calling Chow-Defined Methods

    // Runs source in a fresh scope and hands back one of the variables it defined.
    static ChowObject RunAndGet(string sourceCode, string variableName)
    {
        var scope = new ChowScope();
        ChowEngine.Run(sourceCode, scope);

        return scope[variableName];
    }

    static ChowObject CreateCounterInstance()
    {
        return RunAndGet(
            """
            class Counter:
                def __init__(self, start):
                    self.value = start

                def read(self):
                    return self.value

                def bump(self, amount):
                    self.value = self.value + amount

                def bump_twice(self, amount):
                    self.bump(amount)
                    self.bump(amount)

            counter = Counter(5)
            """,
            "counter");
    }

    [Test]
    public void Call_MethodWithArgument_ReturnsResult()
    {
        var instance = RunAndGet(
            """
            class Scaler:
                def __init__(self, factor):
                    self.factor = factor

                def scale(self, value):
                    return self.factor * value

            scaler = Scaler(3)
            """,
            "scaler");

        Assert.That(instance.CallMethod("scale", 4L), Is.EqualTo((ChowObject)12L));
    }

    [Test]
    public void Call_MethodWithNoArguments_ReturnsResult()
    {
        var counter = CreateCounterInstance();

        Assert.That(counter.CallMethod("read"), Is.EqualTo((ChowObject)5L));
    }

    [Test]
    public void Call_MethodWithoutReturn_ReturnsNone()
    {
        var counter = CreateCounterInstance();

        Assert.That(counter.CallMethod("bump", 1L), Is.EqualTo(ChowObject.None));
    }

    [Test]
    public void Call_MutatingMethod_UpdatesInstanceState()
    {
        var counter = CreateCounterInstance();

        counter.CallMethod("bump", 3L);

        Assert.That(counter.GetAttribute("value"), Is.EqualTo((ChowObject)8L));
    }

    // The receiver has to survive a call the method makes back through self.
    [Test]
    public void Call_MethodCallingAnotherMethod_AppliesBothCalls()
    {
        var counter = CreateCounterInstance();

        counter.CallMethod("bump_twice", 10L);

        Assert.That(counter.CallMethod("read"), Is.EqualTo((ChowObject)25L));
    }

    // A host call has no surrounding frame, so the module scope is recovered from the closure.
    [Test]
    public void Call_MethodUsingGlobal_ResolvesAgainstModuleScope()
    {
        var scope = new ChowScope();

        ChowEngine.Run(
            """
            tally = 0

            class Recorder:
                def record(self, amount):
                    global tally
                    tally = tally + amount
                    return tally

            recorder = Recorder()
            """,
            scope);

        ChowObject recorder = scope["recorder"];
        recorder.CallMethod("record", 4L);

        Assert.That(recorder.CallMethod("record", 6L), Is.EqualTo((ChowObject)10L));
        Assert.That(scope["tally"], Is.EqualTo((ChowObject)10L));
    }

    // A class carries no scope of its own, so the module scope has to come from its __init__.
    [Test]
    public void CallSelf_ClassWhoseInitializerUsesGlobal_ResolvesAgainstModuleScope()
    {
        var scope = new ChowScope();

        ChowEngine.Run(
            """
            made = 0

            class Ticket:
                def __init__(self, step):
                    global made
                    made = made + step
                    self.number = made
            """,
            scope);

        ChowObject ticketClass = scope["Ticket"];
        ticketClass.CallSelf(2L);

        Assert.That(ticketClass.CallSelf(3L).GetAttribute("number"), Is.EqualTo((ChowObject)5L));
        Assert.That(scope["made"], Is.EqualTo((ChowObject)5L));
    }

    [Test]
    public void Call_MethodWithWrongArgumentCount_ThrowsDataTypeException()
    {
        var counter = CreateCounterInstance();

        Assert.Throws<DataTypeException>(() => counter.CallMethod("read", 1L));
    }

    [Test]
    public void Call_UndefinedMethodName_ThrowsAttributeException()
    {
        var counter = CreateCounterInstance();

        Assert.Throws<AttributeException>(() => counter.CallMethod("missing"));
    }

    #endregion

    #region Class Attributes

    const string ConfigSourceCode = """
                                    class Config:
                                        limit = 10

                                        def __init__(self, name):
                                            self.name = name

                                    config = Config("primary")
                                    """;

    [Test]
    public void SetAttribute_NewName_AddsReadableField()
    {
        var counter = CreateCounterInstance();

        counter.SetAttribute("label", "totals");

        Assert.That(counter.GetAttribute("label"), Is.EqualTo((ChowObject)"totals"));
    }

    [Test]
    public void SetAttribute_ExistingName_OverwritesField()
    {
        var counter = CreateCounterInstance();

        counter.SetAttribute("value", 42L);

        Assert.That(counter.GetAttribute("value"), Is.EqualTo((ChowObject)42L));
    }

    [Test]
    public void SetAttribute_OnClass_RebindsClassVariableForInstances()
    {
        var scope = new ChowScope();
        ChowEngine.Run(ConfigSourceCode, scope);

        ChowObject configClass = scope["Config"];
        configClass.SetAttribute("limit", 25L);

        Assert.That(((ChowObject)scope["config"]).GetAttribute("limit"), Is.EqualTo((ChowObject)25L));
    }

    // A field written from the host has to be visible to Chow code that runs afterwards.
    [Test]
    public void SetAttribute_FieldReadByLaterChowCode_UsesAssignedValue()
    {
        var scope = new ChowScope();
        ChowEngine.Run(ConfigSourceCode, scope);

        ((ChowObject)scope["config"]).SetAttribute("name", "replaced");

        Assert.That(ChowEngine.Run("config.name", scope), Is.EqualTo((ChowObject)"replaced"));
    }

    [Test]
    public void SetAttribute_TypeWithoutAttributes_ThrowsRuntimeException()
    {
        var list = ChowObject.CreateList();

        Assert.Throws<AttributeException>(() => list.SetAttribute("total", 1L));
    }

    // Each message is what Python 3.11.0 gives for setattr(<type>, 'total', 1).
    [TestCase("int", "TypeError: cannot set 'total' attribute of immutable type 'int'")]
    [TestCase("list", "TypeError: cannot set 'total' attribute of immutable type 'list'")]
    [TestCase("type(None)", "TypeError: cannot set 'total' attribute of immutable type 'NoneType'")]
    public void SetAttribute_BuiltInType_ThrowsTypeErrorWithPythonMessage(string expression, string expected)
    {
        var builtInType = ChowEngine.Run(expression);

        var exception = Assert.Throws<DataTypeException>(() => builtInType.SetAttribute("total", 1L));

        Assert.That(exception!.Message, Is.EqualTo(expected));
    }

    // Types with no attribute protocol used to let the SourceObject base's NotSupportedException
    // escape through the public API.
    [Test]
    public void GetAttribute_TypeWithoutAttributes_ThrowsRuntimeException()
    {
        var scope = new ChowScope();

        Assert.Throws<AttributeException>(() => ((ChowObject)scope).GetAttribute("missing"));
    }

    [Test]
    public void GetAttribute_UndefinedName_MessageOmitsLineNumber()
    {
        var counter = CreateCounterInstance();

        var exception = Assert.Throws<AttributeException>(() => counter.GetAttribute("missing"));

        Assert.That(exception.Message, Does.Not.Contain("on line"));
    }

    #endregion

    #region Class Type Checks

    static ChowObject CreateConfigClass()
    {
        return RunAndGet(ConfigSourceCode, "Config");
    }

    static ChowObject CreateConfigInstance()
    {
        return RunAndGet(ConfigSourceCode, "config");
    }

    [Test]
    public void IsClass_ClassObject_ReturnsTrue()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CreateConfigClass().IsClass, Is.True);
            Assert.That(CreateConfigClass().IsClassInstance, Is.False);
        });
    }

    [Test]
    public void IsClassInstance_Instance_ReturnsTrue()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CreateConfigInstance().IsClassInstance, Is.True);
            Assert.That(CreateConfigInstance().IsClass, Is.False);
        });
    }

    [TestCaseSource(nameof(NonClassObjects))]
    public void IsClass_NonClassObject_ReturnsFalse(ChowObject @object)
    {
        Assert.Multiple(() =>
        {
            Assert.That(@object.IsClass, Is.False);
            Assert.That(@object.IsClassInstance, Is.False);
        });
    }

    static IEnumerable<ChowObject> NonClassObjects()
    {
        yield return ChowObject.CreateList();
        yield return ChowObject.CreateDictionary();
        yield return ChowObject.CreateScope();
        yield return "text";
        yield return 1L;
        yield return ChowObject.None;
    }

    // A built-in type is a type to Python. IsClass means a class that a class statement made.
    [TestCase("int")]
    [TestCase("list")]
    [TestCase("type")]
    [TestCase("type(None)")]
    [TestCase("len")]
    [TestCase("[].append")]
    public void IsClass_BuiltInTypeFunctionOrMethod_ReturnsFalse(string expression)
    {
        var builtIn = ChowEngine.Run(expression);

        Assert.Multiple(() =>
        {
            Assert.That(builtIn.IsClass, Is.False);
            Assert.That(builtIn.IsClassInstance, Is.False);
            Assert.That(builtIn.ClassName, Is.Null);
        });
    }

    [Test]
    public void ClassName_Instance_ReturnsDeclaringClassName()
    {
        Assert.That(CreateConfigInstance().ClassName, Is.EqualTo("Config"));
    }

    [Test]
    public void ClassName_ClassObject_ReturnsOwnName()
    {
        Assert.That(CreateConfigClass().ClassName, Is.EqualTo("Config"));
    }

    [Test]
    public void ClassName_NonClassObject_ReturnsNull()
    {
        Assert.That(ChowObject.CreateList().ClassName, Is.Null);
    }

    #endregion

    #region Calling The Object Itself

    const string ScalerSourceCode = """
                                    class Scaler:
                                        def __init__(self, factor):
                                            self.factor = factor

                                        def scale(self, value):
                                            return self.factor * value

                                    def triple(value):
                                        return value * 3

                                    def greet():
                                        return "hi"

                                    def ignore(value):
                                        pass

                                    scaler = Scaler(2)
                                    """;

    [Test]
    public void CallSelf_ChowFunctionWithArgument_ReturnsResult()
    {
        var function = RunAndGet(ScalerSourceCode, "triple");

        Assert.That(function.CallSelf(5L), Is.EqualTo((ChowObject)15L));
    }

    [Test]
    public void CallSelf_ChowFunctionWithNoArguments_ReturnsResult()
    {
        var function = RunAndGet(ScalerSourceCode, "greet");

        Assert.That(function.CallSelf(), Is.EqualTo((ChowObject)"hi"));
    }

    // Calling a class constructs an instance, the same as calling it from Chow source.
    [Test]
    public void CallSelf_Class_ConstructsInstance()
    {
        var scalerClass = RunAndGet(ScalerSourceCode, "Scaler");

        var instance = scalerClass.CallSelf(7L);

        Assert.Multiple(() =>
        {
            Assert.That(instance.IsClassInstance, Is.True);
            Assert.That(instance.ClassName, Is.EqualTo("Scaler"));
            Assert.That(instance.GetAttribute("factor"), Is.EqualTo((ChowObject)7L));
        });
    }

    [Test]
    public void CallSelf_BoundMethodFromGetAttribute_ReturnsResult()
    {
        var instance = RunAndGet(ScalerSourceCode, "scaler");

        var boundMethod = instance.GetAttribute("scale");

        Assert.That(boundMethod.CallSelf(4L), Is.EqualTo((ChowObject)8L));
    }

    [Test]
    public void CallSelf_HostDelegateStoredInScope_ReturnsResult()
    {
        var scope = new ChowScope();
        scope["double"] = ChowObject.Create((Func<object, object>)(value => (long)value * 2));

        ChowObject storedDelegate = scope["double"];

        Assert.That(storedDelegate.CallSelf(21L), Is.EqualTo((ChowObject)42L));
    }

    [Test]
    public void CallSelf_CallableWithoutReturn_ReturnsNone()
    {
        var function = RunAndGet(ScalerSourceCode, "ignore");

        Assert.That(function.CallSelf(1L), Is.EqualTo(ChowObject.None));
    }

    [Test]
    public void CallSelf_WrongArgumentCount_ThrowsDataTypeException()
    {
        var function = RunAndGet(ScalerSourceCode, "triple");

        Assert.Throws<DataTypeException>(() => function.CallSelf(1L, 2L));
    }

    [Test]
    public void CallSelf_BuiltInFunction_ReturnsResult()
    {
        var abs = ChowEngine.Run("abs");

        Assert.That(abs.CallSelf(-5L), Is.EqualTo((ChowObject)5L));
    }

    [Test]
    public void CallSelf_BuiltInType_ConstructsValue()
    {
        var str = ChowEngine.Run("str");

        Assert.That(str.CallSelf(12L), Is.EqualTo((ChowObject)"12"));
    }

    [Test]
    public void CallSelf_BuiltInMethodFromGetAttribute_ActsOnItsObject()
    {
        var list = ChowObject.CreateList();
        var append = list.GetAttribute("append");

        append.CallSelf(7L);

        Assert.That(IsSameAtListIndex(list, 0, 7L), Is.True);
    }

    [Test]
    public void CallSelf_BuiltInFunctionWithWrongArgumentCount_ThrowsTypeErrorWithPythonMessage()
    {
        var len = ChowEngine.Run("len");

        var exception = Assert.Throws<DataTypeException>(() => len.CallSelf());

        Assert.That(exception!.Message, Is.EqualTo("TypeError: len() takes exactly one argument (0 given)"));
    }

    [Test]
    public void ToString_BuiltInFunctionAndType_ReadAsPythonsDo()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ChowEngine.Run("len").ToString(), Is.EqualTo("<built-in function len>"));
            Assert.That(ChowEngine.Run("int").ToString(), Is.EqualTo("<class 'int'>"));
        });
    }

    // Documents current behaviour: the failure surfaces as the internal DataTypeException rather
    // than a RuntimeException. See docs/KNOWN_ISSUES.md.
    [Test]
    public void CallSelf_NonCallableObject_Throws()
    {
        var number = ChowObject.Create(5L);

        Assert.Throws<DataTypeException>(() => number.CallSelf());
    }

    #endregion

    #region Native Argument Overloads

    [TestCase(5, 15L)]
    [TestCase(5L, 15L)]
    public void CallSelf_NativeIntegerArgument_ConvertsToChowInt(object argument, long expected)
    {
        var function = RunAndGet(ScalerSourceCode, "triple");

        Assert.That(function.CallSelf(argument), Is.EqualTo((ChowObject)expected));
    }

    [Test]
    public void CallSelf_NativeDoubleArgument_ConvertsToChowFloat()
    {
        var function = RunAndGet(ScalerSourceCode, "triple");

        Assert.That(function.CallSelf(1.5), Is.EqualTo((ChowObject)4.5));
    }

    [Test]
    public void CallSelf_NativeStringArgument_ConvertsToChowString()
    {
        var function = RunAndGet(ScalerSourceCode, "triple");

        Assert.That(function.CallSelf("ab"), Is.EqualTo((ChowObject)"ababab"));
    }

    [Test]
    public void CallSelf_NullArgument_PassesNone()
    {
        var scope = new ChowScope();
        ChowEngine.Run(
            """
            def is_none(value):
                return value == None
            """,
            scope);

        ChowObject function = scope["is_none"];

        Assert.That(function.CallSelf((object?)null), Is.EqualTo((ChowObject)true));
    }

    // A ChowObject reaching the object[] overload has to be unwrapped, not wrapped a second time —
    // a re-wrapped one would enter the VM as an opaque host object.
    [Test]
    public void CallSelf_ChowObjectThroughNativeOverload_MatchesTypedOverload()
    {
        var function = RunAndGet(ScalerSourceCode, "triple");
        ChowObject argument = 5L;

        var throughTyped = function.CallSelf(argument);
        var throughNative = function.CallSelf(new object[] { argument });

        Assert.Multiple(() =>
        {
            Assert.That(throughNative, Is.EqualTo(throughTyped));
            Assert.That(throughNative, Is.EqualTo((ChowObject)15L));
        });
    }

    [Test]
    public void CallMethod_ChowObjectThroughNativeOverload_MatchesTypedOverload()
    {
        var instance = RunAndGet(ScalerSourceCode, "scaler");
        ChowObject argument = 4L;

        var throughTyped = instance.CallMethod("scale", argument);
        var throughNative = instance.CallMethod("scale", new object[] { argument });

        Assert.Multiple(() =>
        {
            Assert.That(throughNative, Is.EqualTo(throughTyped));
            Assert.That(throughNative, Is.EqualTo((ChowObject)8L));
        });
    }

    // The wrapper types are IChowObject but not ChowObject, so they need unwrapping of their own.
    [Test]
    public void CallSelf_ChowListWrapperThroughNativeOverload_PassesUnderlyingList()
    {
        var scope = new ChowScope();
        ChowEngine.Run(
            """
            def count(values):
                return len(values)
            """,
            scope);

        var list = new ChowList();
        list.Append("first");
        list.Append("second");

        ChowObject function = scope["count"];

        Assert.That(function.CallSelf(new object[] { list }), Is.EqualTo((ChowObject)2L));
    }

    [Test]
    public void CallSelf_MixedChowObjectAndNativeArguments_PassesBoth()
    {
        var scope = new ChowScope();
        ChowEngine.Run(
            """
            def combine(left, right):
                return left + right
            """,
            scope);

        ChowObject function = scope["combine"];
        ChowObject left = 10L;

        Assert.That(function.CallSelf(new object[] { left, 5 }), Is.EqualTo((ChowObject)15L));
    }

    [Test]
    public void CallMethod_NativeIntegerArgument_ConvertsToChowInt()
    {
        var counter = CreateCounterInstance();

        counter.CallMethod("bump", 3);

        Assert.That(counter.GetAttribute("value"), Is.EqualTo((ChowObject)8L));
    }

    #endregion
}
