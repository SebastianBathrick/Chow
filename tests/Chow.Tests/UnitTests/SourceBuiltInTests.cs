using Chow.Interpreter.Exceptions;
using Chow.SourceData;
using Chow.StandardLibrary.BuiltIns;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Covers the built-in callables as objects: the functions and types in
/// <see cref="BuiltInFunctions"/>, and the methods of list, dict, dict_keys, set and frozenset.
/// Names, reprs and error messages were produced by Python 3.11.0, except where a comment says
/// that Chow differs.
/// </summary>
public class SourceBuiltInTests
{
    static readonly string[] BuiltInNames =
    [
        "print", "input", "clear", "float", "str", "int", "bool", "list", "dict", "len", "abs", "round",
        "min", "max", "range", "iter", "next", "reversed", "set", "frozenset", "type"
    ];

    // The built-ins Python 3.11.0 calls a type: type(x) is type. The rest are functions.
    static readonly string[] BuiltInTypeNames =
    [
        "float", "str", "int", "bool", "list", "dict", "range", "reversed", "set", "frozenset", "type"
    ];

    static readonly string[] ReceiverTypeNames = ["list", "dict", "dict_keys", "set", "frozenset"];

    #region Functions and types

    [Test]
    public void All_Names_AreEveryBuiltInOnce()
    {
        var names = BuiltInFunctions.All.Select(BuiltInFunctions.NameOf);

        Assert.That(names, Is.EqualTo(BuiltInNames));
    }

    // A built-in type is tagged as a user-defined class is, and a built-in function as a method of
    // a built-in type is.
    [Test]
    public void All_EveryBuiltIn_IsATruthyFunctionOrType()
    {
        Assert.Multiple(() =>
        {
            foreach (var builtIn in BuiltInFunctions.All)
            {
                var name = BuiltInFunctions.NameOf(builtIn);
                var isType = BuiltInTypeNames.Contains(name);
                var value = new SourceValue(builtIn);

                Assert.That(value.DataType, Is.EqualTo(isType ? DataType.Class : DataType.BuiltIn), name);
                Assert.That(builtIn is SourceType, Is.EqualTo(isType), name);
                Assert.That(builtIn is SourceBuiltIn, Is.EqualTo(!isType), name);
                Assert.That(value.ToBool(), Is.True, name);
            }
        });
    }

    [Test]
    public void TryGetValue_NameOfEachBuiltIn_ReturnsIt()
    {
        Assert.Multiple(() =>
        {
            foreach (var builtIn in BuiltInFunctions.All)
            {
                var name = BuiltInFunctions.NameOf(builtIn);

                Assert.That(BuiltInFunctions.TryGetValue(name, out var value), Is.True, name);
                Assert.That(value.ToObject(), Is.SameAs(builtIn), name);
            }
        });
    }

    // The compiler puts the index into an instruction and the VM reads it back.
    [Test]
    public void TryGetIndex_NameOfEachBuiltIn_LeadsBackToIt()
    {
        Assert.Multiple(() =>
        {
            foreach (var builtIn in BuiltInFunctions.All)
            {
                var name = BuiltInFunctions.NameOf(builtIn);

                Assert.That(BuiltInFunctions.TryGetIndex(name, out var index), Is.True, name);
                Assert.That(BuiltInFunctions.GetName(index), Is.EqualTo(name));
                Assert.That(BuiltInFunctions.GetValue(index).ToObject(), Is.SameAs(builtIn), name);
            }
        });
    }

    [TestCase("sorted")]
    [TestCase("Len")]
    [TestCase("")]
    public void TryGetValue_AnyOtherName_ReturnsFalse(string name)
    {
        Assert.That(BuiltInFunctions.TryGetValue(name, out _), Is.False);
    }

    // The VM decides how to call a built-in from its signature alone, so the mark there has to
    // agree with the class: print, input and clear take the run's console and nothing else does.
    [Test]
    public void All_SignatureUsesConsole_ExactlyForTheConsoleFunctions()
    {
        Assert.Multiple(() =>
        {
            foreach (var builtIn in BuiltInFunctions.All)
            {
                var name = BuiltInFunctions.NameOf(builtIn);
                var signature = SignatureOf(builtIn);

                Assert.That(signature.UsesConsole, Is.EqualTo(builtIn is SourceBuiltInConsoleFunction), name);
                Assert.That(signature.UsesConsole, Is.EqualTo(name is "print" or "input" or "clear"), name);
            }
        });
    }

    // clear() is Chow's own, so its row has no CPython value: it reads as the other functions do.
    [TestCase("print", "<built-in function print>", "builtin_function_or_method")]
    [TestCase("input", "<built-in function input>", "builtin_function_or_method")]
    [TestCase("clear", "<built-in function clear>", "builtin_function_or_method")]
    [TestCase("len", "<built-in function len>", "builtin_function_or_method")]
    [TestCase("abs", "<built-in function abs>", "builtin_function_or_method")]
    [TestCase("round", "<built-in function round>", "builtin_function_or_method")]
    [TestCase("min", "<built-in function min>", "builtin_function_or_method")]
    [TestCase("max", "<built-in function max>", "builtin_function_or_method")]
    [TestCase("iter", "<built-in function iter>", "builtin_function_or_method")]
    [TestCase("next", "<built-in function next>", "builtin_function_or_method")]
    [TestCase("float", "<class 'float'>", "type")]
    [TestCase("str", "<class 'str'>", "type")]
    [TestCase("int", "<class 'int'>", "type")]
    [TestCase("bool", "<class 'bool'>", "type")]
    [TestCase("list", "<class 'list'>", "type")]
    [TestCase("dict", "<class 'dict'>", "type")]
    [TestCase("range", "<class 'range'>", "type")]
    [TestCase("reversed", "<class 'reversed'>", "type")]
    [TestCase("set", "<class 'set'>", "type")]
    [TestCase("frozenset", "<class 'frozenset'>", "type")]
    public void ToRepresentation_BuiltIn_MatchesPython(string name, string expectedRepr, string expectedTypeName)
    {
        var builtIn = GetBuiltIn(name);

        Assert.Multiple(() =>
        {
            Assert.That(builtIn.ToRepresentation(), Is.EqualTo(expectedRepr));
            Assert.That(new SourceValue(builtIn).ToString(), Is.EqualTo(expectedRepr));
            Assert.That(builtIn.TypeName, Is.EqualTo(expectedTypeName));
        });
    }

    [TestCase("len", 0, "len() takes exactly one argument (0 given)")]
    [TestCase("len", 2, "len() takes exactly one argument (2 given)")]
    [TestCase("abs", 0, "abs() takes exactly one argument (0 given)")]
    [TestCase("abs", 2, "abs() takes exactly one argument (2 given)")]
    [TestCase("round", 0, "round() missing required argument 'number' (pos 1)")]
    [TestCase("round", 3, "round() takes at most 2 arguments (3 given)")]
    [TestCase("min", 0, "min expected at least 1 argument, got 0")]
    [TestCase("max", 0, "max expected at least 1 argument, got 0")]
    [TestCase("range", 0, "range expected at least 1 argument, got 0")]
    [TestCase("range", 4, "range expected at most 3 arguments, got 4")]
    [TestCase("next", 0, "next expected at least 1 argument, got 0")]
    [TestCase("next", 3, "next expected at most 2 arguments, got 3")]
    [TestCase("reversed", 0, "reversed expected 1 argument, got 0")]
    [TestCase("reversed", 2, "reversed expected 1 argument, got 2")]
    [TestCase("input", 2, "input expected at most 1 argument, got 2")]
    [TestCase("float", 2, "float expected at most 1 argument, got 2")]
    [TestCase("bool", 2, "bool expected at most 1 argument, got 2")]
    [TestCase("list", 2, "list expected at most 1 argument, got 2")]
    [TestCase("dict", 2, "dict expected at most 1 argument, got 2")]
    [TestCase("set", 2, "set expected at most 1 argument, got 2")]
    [TestCase("frozenset", 2, "frozenset expected at most 1 argument, got 2")]
    public void Call_WrongArgumentCount_ThrowsTypeErrorWithPythonMessage(
        string name, int argumentCount, string expected)
    {
        AssertArityError(GetBuiltIn(name), argumentCount, expected);
    }

    // Chow's iter, int and str take one argument where CPython's take two, two and three, and
    // clear() is Chow's own. Each is worded as CPython words its own limit. All four are listed in
    // docs/CPYTHON_DIFFERENCES.md.
    [TestCase("iter", 0, "iter expected 1 argument, got 0")]
    [TestCase("iter", 2, "iter expected 1 argument, got 2")]
    [TestCase("int", 2, "int() takes at most 1 argument (2 given)")]
    [TestCase("str", 2, "str() takes at most 1 argument (2 given)")]
    [TestCase("clear", 1, "clear() takes no arguments (1 given)")]
    public void Call_WrongArgumentCountWhereChowTakesFewer_ThrowsTypeErrorInPythonWording(
        string name, int argumentCount, string expected)
    {
        AssertArityError(GetBuiltIn(name), argumentCount, expected);
    }

    [Test]
    public void Call_NullArguments_IsACallWithNoArguments()
    {
        var result = GetBuiltIn("list").Call(null);

        Assert.That(((SourceList)result.ToObject()).Count, Is.Zero);
    }

    [Test]
    public void Call_ArgumentsPassedSeparately_AreAllPassed()
    {
        var min = GetBuiltIn("min");

        Assert.Multiple(() =>
        {
            Assert.That(GetBuiltIn("abs").Call(new SourceValue(-3L)).ToLong(), Is.EqualTo(3L));
            Assert.That(min.Call(new SourceValue(3L), new SourceValue(1L)).ToLong(), Is.EqualTo(1L));
            Assert.That(
                min.Call(new SourceValue(3L), new SourceValue(1L), new SourceValue(-2L)).ToLong(),
                Is.EqualTo(-2L));
        });
    }

    [Test]
    public void EqualsTo_BuiltInFunction_EqualsOnlyItself()
    {
        var len = new SourceValue(GetBuiltIn("len"));
        var abs = new SourceValue(GetBuiltIn("abs"));

        Assert.Multiple(() =>
        {
            Assert.That(SourceValue.IsEqual(len, len).ToBool(), Is.True);
            Assert.That(SourceValue.IsIdentical(len, len).ToBool(), Is.True);
            Assert.That(SourceValue.IsEqual(len, abs).ToBool(), Is.False);
            Assert.That(SourceValue.IsNotEqual(len, len).ToBool(), Is.False);
        });
    }

    #endregion

    #region Methods

    [TestCase("list", new[] { "append", "clear", "insert", "pop", "remove", "reverse" })]
    [TestCase("dict", new[] { "get", "clear", "pop", "update", "setdefault", "keys", "values" })]
    [TestCase("dict_keys", new[] { "isdisjoint" })]
    [TestCase("set", new[]
    {
        "add", "clear", "copy", "difference", "difference_update", "discard", "intersection",
        "intersection_update", "isdisjoint", "issubset", "issuperset", "pop", "remove",
        "symmetric_difference", "symmetric_difference_update", "union", "update"
    })]
    [TestCase("frozenset", new[]
    {
        "copy", "difference", "intersection", "isdisjoint", "issubset", "issuperset",
        "symmetric_difference", "union"
    })]
    public void Directory_BuiltInType_ListsItsMethods(string typeName, string[] expectedNames)
    {
        Assert.That(CreateReceiver(typeName).Directory, Is.EquivalentTo(expectedNames));
    }

    // The lookup is all that keeps a frozenset from being changed, by a script or by a host.
    [TestCase("add")]
    [TestCase("clear")]
    [TestCase("difference_update")]
    [TestCase("discard")]
    [TestCase("intersection_update")]
    [TestCase("pop")]
    [TestCase("remove")]
    [TestCase("symmetric_difference_update")]
    [TestCase("update")]
    public void TryGetMethod_MutatingMethodOnFrozenSet_IsNotFound(string name)
    {
        var frozenSet = CreateReceiver("frozenset");

        Assert.Multiple(() =>
        {
            Assert.That(frozenSet.TryGetMethod(name, out _), Is.False);
            Assert.That(CreateReceiver("set").TryGetMethod(name, out _), Is.True);

            var exception = Assert.Throws<AttributeException>(() => frozenSet.GetAttribute(new SourceValue(name)));
            Assert.That(
                exception!.Message,
                Is.EqualTo($"AttributeError: 'frozenset' object has no attribute '{name}'"));
        });
    }

    [TestCase("list")]
    [TestCase("dict")]
    [TestCase("dict_keys")]
    [TestCase("set")]
    [TestCase("frozenset")]
    public void GetAttribute_UnknownName_ThrowsAttributeErrorWithPythonMessage(string typeName)
    {
        var receiver = CreateReceiver(typeName);

        var exception = Assert.Throws<AttributeException>(() => receiver.GetAttribute(new SourceValue("nope")));

        Assert.Multiple(() =>
        {
            Assert.That(
                exception!.Message,
                Is.EqualTo($"AttributeError: '{typeName}' object has no attribute 'nope'"));
            Assert.That(receiver.TryGetMethod("nope", out _), Is.False);
        });
    }

    // Each name in a type's table has to reach a method. A name without one surfaces as an
    // interpreter error, which is not a ChowException, on the first count that passes its arity.
    [Test]
    public void TryGetMethod_EveryMethodOfEveryType_IsImplemented()
    {
        Assert.Multiple(() =>
        {
            foreach (var typeName in ReceiverTypeNames)
            {
                foreach (var name in CreateReceiver(typeName).Directory)
                {
                    for (var argumentCount = 0; argumentCount <= 2; argumentCount++)
                    {
                        var method = GetMethod(CreateReceiver(typeName), name);

                        try
                        {
                            method.Call(Integers(argumentCount));
                        }
                        catch (ChowException)
                        {
                            // A script's own error: the wrong count, a missing key, a bad argument.
                        }
                        catch (Exception exception)
                        {
                            Assert.Fail($"{typeName}.{name} with {argumentCount} arguments: {exception}");
                        }
                    }
                }
            }
        });
    }

    // A method runs on its receiver and never on the console, so the VM must not hand it one.
    [Test]
    public void TryGetMethod_EveryMethodOfEveryType_DoesNotUseConsole()
    {
        Assert.Multiple(() =>
        {
            foreach (var typeName in ReceiverTypeNames)
            {
                var receiver = CreateReceiver(typeName);

                foreach (var name in receiver.Directory)
                {
                    Assert.That(GetMethod(receiver, name).Signature.UsesConsole, Is.False, $"{typeName}.{name}");
                }
            }
        });
    }

    [TestCase("list", "append", 0, "list.append() takes exactly one argument (0 given)")]
    [TestCase("list", "append", 2, "list.append() takes exactly one argument (2 given)")]
    [TestCase("list", "remove", 0, "list.remove() takes exactly one argument (0 given)")]
    [TestCase("list", "clear", 1, "list.clear() takes no arguments (1 given)")]
    [TestCase("list", "reverse", 1, "list.reverse() takes no arguments (1 given)")]
    [TestCase("list", "insert", 0, "insert expected 2 arguments, got 0")]
    [TestCase("list", "insert", 1, "insert expected 2 arguments, got 1")]
    [TestCase("list", "insert", 3, "insert expected 2 arguments, got 3")]
    [TestCase("list", "pop", 2, "pop expected at most 1 argument, got 2")]
    [TestCase("dict", "get", 0, "get expected at least 1 argument, got 0")]
    [TestCase("dict", "get", 3, "get expected at most 2 arguments, got 3")]
    [TestCase("dict", "pop", 0, "pop expected at least 1 argument, got 0")]
    [TestCase("dict", "pop", 3, "pop expected at most 2 arguments, got 3")]
    [TestCase("dict", "setdefault", 0, "setdefault expected at least 1 argument, got 0")]
    [TestCase("dict", "setdefault", 3, "setdefault expected at most 2 arguments, got 3")]
    [TestCase("dict", "update", 2, "update expected at most 1 argument, got 2")]
    [TestCase("dict", "clear", 1, "dict.clear() takes no arguments (1 given)")]
    [TestCase("dict", "keys", 1, "dict.keys() takes no arguments (1 given)")]
    [TestCase("dict", "values", 1, "dict.values() takes no arguments (1 given)")]
    [TestCase("dict_keys", "isdisjoint", 0, "dict_keys.isdisjoint() takes exactly one argument (0 given)")]
    [TestCase("dict_keys", "isdisjoint", 2, "dict_keys.isdisjoint() takes exactly one argument (2 given)")]
    [TestCase("set", "add", 0, "set.add() takes exactly one argument (0 given)")]
    [TestCase("set", "add", 2, "set.add() takes exactly one argument (2 given)")]
    [TestCase("set", "discard", 0, "set.discard() takes exactly one argument (0 given)")]
    [TestCase("set", "remove", 0, "set.remove() takes exactly one argument (0 given)")]
    [TestCase("set", "clear", 1, "set.clear() takes no arguments (1 given)")]
    [TestCase("set", "copy", 1, "set.copy() takes no arguments (1 given)")]
    [TestCase("set", "pop", 1, "set.pop() takes no arguments (1 given)")]
    [TestCase("set", "isdisjoint", 0, "set.isdisjoint() takes exactly one argument (0 given)")]
    [TestCase("set", "issubset", 0, "set.issubset() takes exactly one argument (0 given)")]
    [TestCase("set", "issuperset", 0, "set.issuperset() takes exactly one argument (0 given)")]
    [TestCase("set", "symmetric_difference", 0, "set.symmetric_difference() takes exactly one argument (0 given)")]
    [TestCase("set", "symmetric_difference_update", 0,
        "set.symmetric_difference_update() takes exactly one argument (0 given)")]
    [TestCase("frozenset", "copy", 1, "frozenset.copy() takes no arguments (1 given)")]
    [TestCase("frozenset", "issubset", 0, "frozenset.issubset() takes exactly one argument (0 given)")]
    [TestCase("frozenset", "isdisjoint", 2, "frozenset.isdisjoint() takes exactly one argument (2 given)")]
    [TestCase("frozenset", "symmetric_difference", 0,
        "frozenset.symmetric_difference() takes exactly one argument (0 given)")]
    public void Call_MethodWithWrongArgumentCount_ThrowsTypeErrorWithPythonMessage(
        string typeName, string name, int argumentCount, string expected)
    {
        AssertArityError(GetMethod(CreateReceiver(typeName), name), argumentCount, expected);
    }

    // These take any number of arguments in CPython, none included.
    [TestCase("set", "union")]
    [TestCase("set", "update")]
    [TestCase("set", "difference")]
    [TestCase("set", "difference_update")]
    [TestCase("set", "intersection")]
    [TestCase("set", "intersection_update")]
    [TestCase("frozenset", "union")]
    [TestCase("frozenset", "difference")]
    [TestCase("frozenset", "intersection")]
    [TestCase("dict", "update")]
    public void Call_MethodThatAcceptsNoArguments_LeavesTheReceiverUnchanged(string typeName, string name)
    {
        var receiver = CreateReceiver(typeName);
        var before = receiver.ToRepresentation();

        GetMethod(receiver, name).Call();

        Assert.That(receiver.ToRepresentation(), Is.EqualTo(before));
    }

    [Test]
    public void Call_BoundMethod_ActsOnTheObjectItWasReadFrom()
    {
        var list = new SourceList();
        var append = GetMethod(list, "append");

        append.Call(new SourceValue(7L));
        append.Call(new SourceValue("x"));

        Assert.That(list.ToRepresentation(), Is.EqualTo("[7, 'x']"));
    }

    // a.append is a.append is False in CPython, and a.append == a.append is True.
    [Test]
    public void TryGetMethod_SameNameTwice_ReturnsTwoObjectsThatAreEqual()
    {
        var list = new SourceList();

        list.TryGetMethod("append", out var first);
        list.TryGetMethod("append", out var second);

        Assert.Multiple(() =>
        {
            Assert.That(first.ToObject(), Is.Not.SameAs(second.ToObject()));
            Assert.That(SourceValue.IsIdentical(first, second).ToBool(), Is.False);
            Assert.That(SourceValue.IsEqual(first, second).ToBool(), Is.True);
            Assert.That(SourceValue.IsNotEqual(first, second).ToBool(), Is.False);
            Assert.That(first, Is.EqualTo(second));
            Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
        });
    }

    // [].append == [].append and a.append == a.pop are both False in CPython.
    [Test]
    public void EqualsTo_BoundMethod_NeedsTheSameObjectAndTheSameMethod()
    {
        var list = new SourceList();
        var equalList = new SourceList();

        list.TryGetMethod("append", out var append);
        list.TryGetMethod("pop", out var pop);
        equalList.TryGetMethod("append", out var otherAppend);

        Assert.Multiple(() =>
        {
            Assert.That(SourceValue.IsEqual(append, otherAppend).ToBool(), Is.False);
            Assert.That(SourceValue.IsEqual(append, pop).ToBool(), Is.False);
            Assert.That(append, Is.Not.EqualTo(otherAppend));
            Assert.That(append, Is.Not.EqualTo(pop));
        });
    }

    // set().copy == frozenset().copy is False in CPython: the same name on two types.
    [Test]
    public void EqualsTo_SameMethodNameOnSetAndFrozenSet_IsNotEqual()
    {
        CreateReceiver("set").TryGetMethod("copy", out var setCopy);
        CreateReceiver("frozenset").TryGetMethod("copy", out var frozenSetCopy);

        Assert.That(SourceValue.IsEqual(setCopy, frozenSetCopy).ToBool(), Is.False);
    }

    // CPython adds the object's address: <built-in method append of list object at 0x...>. Chow
    // leaves addresses out of every repr, which docs/CPYTHON_DIFFERENCES.md lists.
    [TestCase("list", "append", "<built-in method append of list object>")]
    [TestCase("dict", "get", "<built-in method get of dict object>")]
    [TestCase("dict_keys", "isdisjoint", "<built-in method isdisjoint of dict_keys object>")]
    [TestCase("set", "add", "<built-in method add of set object>")]
    [TestCase("frozenset", "copy", "<built-in method copy of frozenset object>")]
    public void ToRepresentation_BoundMethod_NamesTheMethodAndItsObjectsType(
        string typeName, string name, string expected)
    {
        var method = GetMethod(CreateReceiver(typeName), name);

        Assert.Multiple(() =>
        {
            Assert.That(method.ToRepresentation(), Is.EqualTo(expected));
            Assert.That(method.TypeName, Is.EqualTo("builtin_function_or_method"));
            Assert.That(new SourceValue(method).ToBool(), Is.True);
        });
    }

    // A method of a built-in type is a function to Python, whatever its object is: never a type.
    [Test]
    public void TryGetMethod_AnyMethod_IsTaggedAsABuiltInFunction()
    {
        Assert.Multiple(() =>
        {
            foreach (var typeName in ReceiverTypeNames)
            {
                var receiver = CreateReceiver(typeName);

                foreach (var name in receiver.Directory)
                {
                    Assert.That(
                        new SourceValue(GetMethod(receiver, name)).DataType,
                        Is.EqualTo(DataType.BuiltIn),
                        $"{typeName}.{name}");
                }
            }
        });
    }

    #endregion

    #region Helpers

    static SourceObject GetBuiltIn(string name)
    {
        return BuiltInFunctions.All.Single(builtIn => BuiltInFunctions.NameOf(builtIn) == name);
    }

    // A function and a type each have a signature, and share no base class that declares one.
    static BuiltInSignature SignatureOf(SourceObject builtIn)
    {
        return builtIn is SourceBuiltInType type ? type.Signature : ((SourceBuiltIn)builtIn).Signature;
    }

    static SourceBuiltIn GetMethod(SourceObject receiver, string name)
    {
        Assert.That(receiver.TryGetMethod(name, out var method), Is.True, $"no method named {name}");
        return (SourceBuiltIn)method.ToObject();
    }

    // A new object of the named type holding the single element (or key) 1.
    static SourceObject CreateReceiver(string typeName)
    {
        var one = new SourceValue(1L);

        switch (typeName)
        {
            case "list":
            {
                var list = new SourceList();
                list.AppendItem(one);
                return list;
            }
            case "dict":
            case "dict_keys":
            {
                var dict = new SourceDict();
                dict.Add(one, one);
                return typeName == "dict" ? dict : new SourceDictKeys(dict);
            }
            case "set":
            case "frozenset":
            {
                var list = new SourceList();
                list.AppendItem(one);
                return SourceSet.FromIterable(new SourceValue(list), isFrozen: typeName == "frozenset");
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(typeName), typeName, null);
        }
    }

    static SourceValue[] Integers(int count)
    {
        var values = new SourceValue[count];

        for (var i = 0; i < count; i++)
        {
            values[i] = new SourceValue((long)i);
        }

        return values;
    }

    static void AssertArityError(SourceObject builtIn, int argumentCount, string expected)
    {
        var exception = Assert.Throws<DataTypeException>(() => builtIn.Call(Integers(argumentCount)));

        // Called away from the VM, so no line number follows the message.
        Assert.That(exception!.Message, Is.EqualTo($"TypeError: {expected}"));
    }

    #endregion
}
