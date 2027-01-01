using System.Reflection;
using Chow.Code;
using Chow.SourceData;
using Chow.StandardLibrary.BuiltIns;

namespace Chow.Tests.UnitTests;

/// <summary>
/// Covers <see cref="TypeObjects"/>: that every kind of value has a type, and that the type is
/// named as Python 3.11.0 names it (<c>type(x).__name__</c>). The scripts are in the test cases.
/// </summary>
public class TypeObjectsTests
{
    const string Setup =
        """
        class A:
            def m(self):
                pass
        def f():
            pass
        d = {1: 2}
        """;

    // Each expected name is what Python 3.11.0 printed for type(<expression>).__name__.
    [TestCase("None", "NoneType")]
    [TestCase("True", "bool")]
    [TestCase("1", "int")]
    [TestCase("2 ** 70", "int")]
    [TestCase("1.5", "float")]
    [TestCase("'a'", "str")]
    [TestCase("[1]", "list")]
    [TestCase("d", "dict")]
    [TestCase("{1}", "set")]
    [TestCase("frozenset()", "frozenset")]
    [TestCase("range(3)", "range")]
    [TestCase("d.keys()", "dict_keys")]
    [TestCase("d.values()", "dict_values")]
    [TestCase("f", "function")]
    [TestCase("A.m", "function")]
    [TestCase("A().m", "method")]
    [TestCase("len", "builtin_function_or_method")]
    [TestCase("[].append", "builtin_function_or_method")]
    [TestCase("A", "type")]
    [TestCase("int", "type")]
    [TestCase("type", "type")]
    [TestCase("type(None)", "type")]
    [TestCase("A()", "A")]
    [TestCase("iter([1])", "list_iterator")]
    [TestCase("reversed([1])", "list_reverseiterator")]
    [TestCase("iter(range(3))", "range_iterator")]
    [TestCase("reversed(range(3))", "range_iterator")]
    [TestCase("iter(d)", "dict_keyiterator")]
    [TestCase("iter(d.keys())", "dict_keyiterator")]
    [TestCase("iter(d.values())", "dict_valueiterator")]
    [TestCase("reversed(d)", "dict_reversekeyiterator")]
    [TestCase("reversed(d.keys())", "dict_reversekeyiterator")]
    [TestCase("reversed(d.values())", "dict_reversevalueiterator")]
    [TestCase("iter({1})", "set_iterator")]
    [TestCase("iter(frozenset())", "set_iterator")]
    [TestCase("iter('a')", "str_ascii_iterator")]
    [TestCase("iter('\u00e9')", "str_iterator")]
    [TestCase("reversed('ab')", "reversed")]
    public void Of_Value_IsTheTypePythonNames(string expression, string expectedName)
    {
        var value = Evaluate(expression);

        var type = TypeObjects.Of(value);

        Assert.Multiple(() =>
        {
            Assert.That(NameOf(type), Is.EqualTo(expectedName));

            // Error messages name a value's type through DataTypeNames, and must agree with type().
            Assert.That(DataTypeNames.GetTypeName(value), Is.EqualTo(expectedName));
        });
    }

    // A user-defined class, a built-in type with a name and one without are all types, and nothing
    // else is: the tag alone tells a type from any other value.
    [TestCase("None")]
    [TestCase("1")]
    [TestCase("'a'")]
    [TestCase("[1]")]
    [TestCase("d.keys()")]
    [TestCase("f")]
    [TestCase("A().m")]
    [TestCase("len")]
    [TestCase("[].append")]
    [TestCase("A")]
    [TestCase("A()")]
    [TestCase("int")]
    [TestCase("type")]
    [TestCase("type(None)")]
    [TestCase("iter([1])")]
    public void Of_AnyValue_IsATypeTaggedClass(string expression)
    {
        var type = TypeObjects.Of(Evaluate(expression));

        Assert.Multiple(() =>
        {
            Assert.That(type.DataType, Is.EqualTo(DataType.Class));
            Assert.That(type.ToObject(), Is.InstanceOf<SourceType>());
            Assert.That(TypeObjects.Of(type).ToObject(), Is.SameAs(TypeObjects.Type.ToObject()));
        });
    }

    [TestCase("None")]
    [TestCase("1")]
    [TestCase("[1]")]
    [TestCase("f")]
    [TestCase("A().m")]
    [TestCase("len")]
    [TestCase("[].append")]
    [TestCase("A()")]
    [TestCase("iter([1])")]
    public void Evaluate_ValueThatIsNotAType_IsNotTaggedClass(string expression)
    {
        Assert.That(Evaluate(expression).DataType, Is.Not.EqualTo(DataType.Class));
    }

    // Python has no such values. Chow names a host's value object and a scope that isn't a module scope.
    [Test]
    public void Of_HostValues_AreObjectAndScope()
    {
        var hostValue = ApiConverter.ConvertHostValue(new System.Text.StringBuilder());
        var plainScope = ApiConverter.Convert((IChowObject)(ChowObject)new ChowScope());

        Assert.Multiple(() =>
        {
            Assert.That(NameOf(TypeObjects.Of(hostValue)), Is.EqualTo("object"));
            Assert.That(NameOf(TypeObjects.Of(plainScope)), Is.EqualTo("scope"));
        });
    }

    [Test]
    public void Of_Module_IsModule()
    {
        var module = ApiConverter.Convert((IChowObject)(ChowObject)new ChowModule());

        Assert.That(NameOf(TypeObjects.Of(module)), Is.EqualTo("module"));
    }

    [TestCase("1", "2")]
    [TestCase("1", "2 ** 70")]
    [TestCase("None", "None")]
    [TestCase("f", "A.m")]
    [TestCase("A().m", "A().m")]
    [TestCase("len", "[].append")]
    [TestCase("iter([])", "iter([1])")]
    [TestCase("A", "int")]
    public void Of_TwoValuesOfOneType_IsTheSameObject(string first, string second)
    {
        var firstType = TypeObjects.Of(Evaluate(first)).ToObject();
        var secondType = TypeObjects.Of(Evaluate(second)).ToObject();

        Assert.That(firstType, Is.SameAs(secondType));
    }

    [Test]
    public void Of_Instance_IsItsClass()
    {
        var scope = new ChowScope();
        ChowEngine.Run(Setup + "a = A()", scope);

        var type = TypeObjects.Of(ApiConverter.Convert((IChowObject)scope["a"]));

        Assert.That(type.ToObject(), Is.SameAs(ApiConverter.Convert((IChowObject)scope["A"]).ToObject()));
    }

    [Test]
    public void Of_TypeOfAType_IsType()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TypeObjects.Of(TypeObjects.Type).ToObject(), Is.SameAs(TypeObjects.Type.ToObject()));
            Assert.That(BuiltInFunctions.TryGetValue("type", out var named), Is.True);
            Assert.That(named.ToObject(), Is.SameAs(TypeObjects.Type.ToObject()));
        });
    }

    // A new kind of iterator needs a type, or type() of one throws KeyNotFoundException.
    [Test]
    public void IteratorTypeNames_HoldEveryIteratorClassesName()
    {
        var iteratorClasses = typeof(SourceIterator).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(SourceIterator)) && !type.IsAbstract)
            .ToList();

        var declaredNames = iteratorClasses
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Where(field => field.IsLiteral && field.Name.EndsWith("IteratorTypeName"))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(iteratorClasses, Is.Not.Empty);

            // Every iterator class names its type or types in a constant, which is what this reads.
            foreach (var iteratorClass in iteratorClasses)
            {
                Assert.That(
                    iteratorClass.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                        .Any(field => field.IsLiteral && field.Name.EndsWith("IteratorTypeName")),
                    Is.True,
                    iteratorClass.Name);
            }

            Assert.That(IteratorFactory.TypeNames, Is.EquivalentTo(declaredNames));
            Assert.That(IteratorFactory.TypeNames, Is.Unique);
        });
    }

    static SourceValue Evaluate(string expression)
    {
        var scope = new ChowScope();
        ChowEngine.Run(Setup, scope);

        return ApiConverter.Convert((IChowObject)ChowEngine.Run(expression, scope));
    }

    static string NameOf(SourceValue type)
    {
        return ((SourceType)type.ToObject()).Name;
    }
}
