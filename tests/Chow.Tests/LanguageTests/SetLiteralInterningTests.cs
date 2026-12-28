using Chow;

namespace Chow.Tests;

/// <summary>
/// The order of a constant set literal that holds the text of a name. CPython builds such a set once
/// more when the string was already interned as another object, and for two kinds of name that
/// depends on where things are written. A private name of a class (<c>__kv</c> in class <c>A</c> is
/// <c>_A__kv</c>) is interned when CPython finishes the first piece of code that uses it: the names
/// the code refers to by name, then its string constants, then its variables. A class's name, and a
/// name a <c>from</c> statement imports, is also a constant, and a string of the same text written
/// after it is that same object.
/// <para>
/// Each expected value is what CPython 3.11 gives for the same text, compiled whole in a fresh process
/// with PYTHONHASHSEED=0. The cases that import a module are in ModuleTests. A string that only
/// unreachable code holds is left out: CPython drops such a constant, which is a listed difference.
/// </para>
/// </summary>
[TestFixture]
public class SetLiteralInterningTests
{
    [TestCaseSource(nameof(PrivateNameCases))]
    [TestCaseSource(nameof(ConstantNameCases))]
    public void Run_SetLiteralOfAName_IsOrderedAsInPython(string program, string expectedLog)
    {
        var scope = new ChowScope();

        ChowEngine.Run(program, scope);

        Assert.That(scope.TryGetValue("log", out var log) ? log.ToString() : "", Is.EqualTo(expectedLog));
    }

    static TestCaseData Case(string name, string program, string expectedLog)
    {
        return new TestCaseData(program, expectedLog).SetArgDisplayNames(name);
    }

    #region Private names

    static IEnumerable<TestCaseData> PrivateNameCases()
    {
        yield return Case(
            "LiteralInAFunctionBeforeTheClass",
            """
            def early():
                return list({3, '_A__kv', 11})
            class A:
                def m(self):
                    return self.__kv
            log = [early()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "AttributeInAMethodLiteralInALaterFunction",
            """
            class A:
                def m(self):
                    self.__kv = 1
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "SameMethodAttributeAndLiteral",
            """
            class A:
                def m(self):
                    self.__kv = 1
                    return list({3, '_A__kv', 11})
            log = [A().m()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "SameMethodParameterAndLiteral",
            """
            class A:
                def m(self, __kv):
                    return list({3, '_A__kv', 11})
            log = [A().m(1)]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "SameMethodLocalVariableAndLiteral",
            """
            class A:
                def m(self):
                    __kv = 1
                    return list({3, '_A__kv', 11})
            log = [A().m()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "AttributeInAMethodLiteralAtModuleLevel",
            """
            class A:
                def m(self):
                    self.__kv = 1
            log = [list({3, '_A__kv', 11})]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "ClassVariableLiteralInTheClassBody",
            """
            class A:
                __kv = 1
                x = list({3, '_A__kv', 11})
            log = [A.x]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "LiteralInTheClassBodyAttributeInALaterMethod",
            """
            class A:
                x = list({3, '_A__kv', 11})
                def m(self):
                    return self.__kv
            log = [A.x]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "LiteralInTheFirstMethodAttributeInTheSecond",
            """
            class A:
                def m1(self):
                    return list({3, '_A__kv', 11})
                def m2(self):
                    return self.__kv
            log = [A().m1()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "AsH2fAndTheLiteralAgainInAThirdMethod",
            """
            class A:
                def m1(self):
                    return list({3, '_A__kv', 11})
                def m2(self):
                    return self.__kv
                def m3(self):
                    return list({3, '_A__kv', 11})
            log = [A().m3()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "LiteralInANestedFunctionAttributeInTheMethod",
            """
            class A:
                def m(self):
                    def inner():
                        return list({3, '_A__kv', 11})
                    self.__kv = 1
                    return inner()
            log = [A().m()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "GlobalReadInTheSameMethod",
            """
            _A__kv = 5
            class A:
                def m(self):
                    return [__kv, list({3, '_A__kv', 11})]
            log = [A().m()]
            """,
            "[[5, [11, 3, '_A__kv']]]");

        yield return Case(
            "GlobalReadLiteralWrittenFirstInTheMethod",
            """
            class A:
                def m(self):
                    x = list({3, '_A__kv', 11})
                    return [x, __kv]
            log = [0]
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "CellVariableInTheSameFunctionAsTheLiteral",
            """
            class A:
                def m(self):
                    __kv = 1
                    def inner():
                        return __kv
                    return list({3, '_A__kv', 11})
            log = [A().m()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "FreeVariableInTheInnerFunctionWithTheLiteral",
            """
            class A:
                def m(self):
                    __kv = 1
                    def inner():
                        return [__kv, list({3, '_A__kv', 11})]
                    return inner()
            log = [A().m()]
            """,
            "[[1, [3, 11, '_A__kv']]]");

        yield return Case(
            "GlobalDeclarationAndAssignmentInTheMethod",
            """
            class A:
                def m(self):
                    global __kv
                    __kv = 1
                    return list({3, '_A__kv', 11})
            log = [A().m()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "ClassVariableFirstLiteralInAMethod",
            """
            class A:
                __kv = 1
                def m(self):
                    return list({3, '_A__kv', 11})
            log = [A().m()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "ClassVariableFirstLiteralInAMethodUsedAfter",
            """
            class A:
                __kv = 1
                def m(self):
                    return list({3, '_A__kv', 11})
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "PlainLiteralInLiveCodeOfAnEarlierFunction",
            """
            def early():
                x = '_A__kv'
                return 1
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "LiteralAsAnExpressionStatementEarlier",
            """
            def early():
                x = 1
                '_A__kv'
                return x
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "FStringTextInAnEarlierFunction",
            """
            def early(x):
                return f'_A__kv'
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "FStringPartInAnEarlierFunction",
            """
            def early(x):
                return f'{x}_A__kv'
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "FoldedTextInAnEarlierFunction",
            """
            def early(x):
                return '_A' + '__kv'
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "PrivateClassInAClassLiteralAfter",
            """
            class A:
                class __B:
                    pass
                x = list({1, '__B', 5})
            log = [A.x]
            """,
            "[[1, '__B', 5]]");

        yield return Case(
            "PrivateClassInAClassMangledTextAfter",
            """
            class A:
                class __B:
                    pass
                x = list({1, '_A__B', 5})
            log = [A.x]
            """,
            "[[1, 5, '_A__B']]");

        yield return Case(
            "AttributeOnlyInDeadCodeLiteralLater",
            """
            class A:
                def m(self):
                    return 1
                    self.__kv = 2
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "LiteralUnderIfFalseInAnEarlierFunctionMoreCodeAfter",
            """
            def early():
                if False:
                    x = '_A__kv'
                return 5
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "LiteralAfterReturnLiveConstantAfterIt",
            """
            def early(c):
                if c:
                    return 1
                    x = '_A__kv'
                return 2
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "DocstringOfAnEarlierFunction",
            """
            def early():
                '_A__kv'
                return 1
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "FoldedFirstStatementOfAnEarlierFunction",
            """
            def early():
                '_A' + '__kv'
                return 1
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "FoldedLaterStatementOfAnEarlierFunction",
            """
            def early():
                x = 1
                '_A' + '__kv'
                return 1
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "ClassDocstringAttributeInAMethodAfter",
            """
            class A:
                '_A__kv'
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "ListOfConstantsAfterInEarlierFunction",
            """
            def early(x):
                return x in ['_A__kv', 'zz9']
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "DictDisplayKeyEarlierFunction",
            """
            def early(x):
                return {'_A__kv': 1, 'zz9': 2}
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "ListDisplayOfThreeConstantsEarlierFunction",
            """
            def early(x):
                return ['_A__kv', 'zz9', 'yy8']
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "SmallSetDisplayEarlierFunction",
            """
            def early(x):
                return {'_A__kv', 'zz9'}
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "SubscriptOfAConstantStringEarlierFunction",
            """
            def early(x):
                return '_A__kv'[0]
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "NotOfAConstantEarlierFunction",
            """
            def early(x):
                return not '_A__kv'
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "ComparisonOfConstantsEarlierFunction",
            """
            def early(x):
                return '_A__kv' == 'q'
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "ForOverTheDisplayInAnEarlierFunction",
            """
            def early():
                r = []
                for v in {3, '_A__kv', 11}:
                    r.append(v)
                return r
            class A:
                def m(self):
                    return self.__kv
            log = [early()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "ForOverTheDisplayAfterTheAttribute",
            """
            class A:
                def m(self):
                    return self.__kv
            def late():
                r = []
                for v in {3, '_A__kv', 11}:
                    r.append(v)
                return r
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "InTheDisplayEarlierFunction",
            """
            def early(x):
                return x in {3, '_A__kv', 11}
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "NonlocalDeclaredAndUnusedInAnInnerFunction",
            """
            class A:
                def m(self):
                    __kv = 1
                    def inner():
                        nonlocal __kv
                        return list({3, '_A__kv', 11})
                    return inner()
            log = [A().m()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "GlobalDeclaredAndUnusedLiteralInSameMethod",
            """
            class A:
                def m(self):
                    global __kv
                    return list({3, '_A__kv', 11})
            log = [A().m()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "MethodNameInTheClassBodyLiteralInTheMethod",
            """
            class A:
                def __kv(self):
                    return list({3, '_A__kv', 11})
            log = [A()._A__kv()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "MethodNameLiteralInALaterMethod",
            """
            class A:
                def __kv(self):
                    return 1
                def m(self):
                    return list({3, '_A__kv', 11})
            log = [A().m()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "MethodNameLiteralInTheClassBodyAfterIt",
            """
            class A:
                def __kv(self):
                    return 1
                x = list({3, '_A__kv', 11})
            log = [A.x]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "FStringNameInAMethodLiteralInTheSameMethod",
            """
            class A:
                def m(self):
                    return [f'{self.__kv}', list({3, '_A__kv', 11})]
                def __init__(self):
                    self.__kv = 3
            log = [A().m()]
            """,
            "[['3', [11, 3, '_A__kv']]]");

        yield return Case(
            "ForTargetInTheClassBody",
            """
            class A:
                for __kv in [1]:
                    pass
                x = list({3, '_A__kv', 11})
            log = [A.x]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "ParameterOfAnEarlierMethodLiteralInALaterOne",
            """
            class A:
                def m1(self, __kv):
                    return 1
                def m2(self):
                    return list({3, '_A__kv', 11})
            log = [A().m2()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "TheMangledTextWrittenAsANameElsewhere",
            """
            _A__kv = 0
            def early():
                return list({3, '_A__kv', 11})
            log = [early()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "ClassBodyReadsAFunctionVariableLiteralInThatBody",
            """
            class B:
                def m(self):
                    __kv = 1
                    class B:
                        x = __kv
                        y = list({1, '_B__kv', 7})
                    return B.y
            log = [B().m()]
            """,
            "[[1, '_B__kv', 7]]");

        yield return Case(
            "ClassBodyReadsAFunctionVariableLiteralAfterIt",
            """
            class B:
                def m(self):
                    __kv = 1
                    class B:
                        x = __kv
                    return list({1, '_B__kv', 7})
            log = [B().m()]
            """,
            "[[1, 7, '_B__kv']]");

        yield return Case(
            "ClassBodyDeclaresAFunctionVariableNonlocal",
            """
            class B:
                def m(self):
                    __kv = 1
                    class B:
                        nonlocal __kv
                        y = list({1, '_B__kv', 7})
                    return B.y
            log = [B().m()]
            """,
            "[[1, '_B__kv', 7]]");

        yield return Case(
            "NonlocalInOneInnerFunctionLiteralInTheNext",
            """
            class A:
                def m(self):
                    __kv = 1
                    def inner():
                        nonlocal __kv
                    def second():
                        return list({3, '_A__kv', 11})
                    return second()
            log = [A().m()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "VariableReadByOneInnerFunctionLiteralInTheNext",
            """
            class A:
                def m(self):
                    __kv = 1
                    def inner():
                        return __kv
                    def second():
                        return list({3, '_A__kv', 11})
                    return second()
            log = [A().m()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "AugmentedAttributeInAMethodLiteralInALaterFunction",
            """
            class A:
                def m(self):
                    self.__kv += 1
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "MethodCallInAMethodLiteralInALaterFunction",
            """
            class A:
                def m(self):
                    self.__kv()
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "LiteralAtModuleLevelBeforeTheClass",
            """
            x = '_A__kv'
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "GlobalReadInAMethodLiteralInALaterFunction",
            """
            class A:
                def m(self):
                    return __kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "LiteralInAFunctionAfterTheClassBodyUsedTheName",
            """
            class A:
                __kv = 1
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "PrivateNameInAClassWhoseNameStartsWithUnderscores",
            """
            class __A:
                def m(self):
                    self.__kv = 1
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "MethodNamedPrivatelyLiteralInIt",
            """
            class A:
                def __kv(self):
                    return list({3, '_A__kv', 11})
                def m(self):
                    return self.__kv()
            log = [A().m()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "MethodNamedPrivatelyLiteralInALaterMethod",
            """
            class A:
                def __kv(self):
                    return 1
                def m(self):
                    return list({3, '_A__kv', 11})
            log = [A().m()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "ClassDocstringFirstThenASecondClassOfTheNameUsesIt",
            """
            class A:
                '_A__kv'
            class A:
                def m(self):
                    return self.__kv
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[3, 11, '_A__kv']]");

        yield return Case(
            "AttributeOnlyInsideAnFString",
            """
            class A:
                def m(self):
                    return f'{self.__kv}'
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        yield return Case(
            "GlobalOnlyInsideAnFStringOfAMethod",
            """
            _A__kv = 5
            class A:
                def m(self):
                    return f'{__kv}'
            def late():
                return list({3, '_A__kv', 11})
            log = [late()]
            """,
            "[[11, 3, '_A__kv']]");

        // The program's only set display is in an f-string, which is parsed by a parser of its own.
        yield return Case(
            "LiteralOnlyInsideAnFStringBeforeTheClass",
            """
            def early():
                return f"{list({3, '_A__kv', 11})}"
            class A:
                def m(self):
                    return self.__kv
            log = [early()]
            """,
            """["[3, 11, '_A__kv']"]""");

        yield return Case(
            "LiteralOnlyInsideAnFStringAfterAnAttribute",
            """
            class A:
                def m(self):
                    self.__kv = 1
            def late():
                return f"{list({3, '_A__kv', 11})}"
            log = [late()]
            """,
            """["[11, 3, '_A__kv']"]""");
    }

    #endregion

    #region Names that are also constants

    static IEnumerable<TestCaseData> ConstantNameCases()
    {
        yield return Case(
            "ClassThenALiteralOfItsName",
            """
            class Alpha:
                pass
            log = [list({1, 'Alpha', 3})]
            """,
            "[[1, 'Alpha', 3]]");

        yield return Case(
            "LiteralOfTheNameThenTheClass",
            """
            x = list({1, 'Alpha', 3})
            class Alpha:
                pass
            log = [x]
            """,
            "[[3, 1, 'Alpha']]");

        yield return Case(
            "LiteralOfTheNameInTheClassBody",
            """
            class Alpha:
                x = list({1, 'Alpha', 3})
            log = [Alpha.x]
            """,
            "[[1, 'Alpha', 3]]");

        yield return Case(
            "ClassInAFunctionLiteralAfterIt",
            """
            def f():
                class Beta:
                    pass
                return list({3, 'Beta', 10})
            log = [f()]
            """,
            "[[3, 10, 'Beta']]");

        yield return Case(
            "ClassInAFunctionLiteralInItsBody",
            """
            def f():
                class Beta:
                    x = list({3, 'Beta', 10})
                return Beta.x
            log = [f()]
            """,
            "[[10, 3, 'Beta']]");

        yield return Case(
            "LiteralOfTheNameInAMethod",
            """
            class Alpha:
                def m(self):
                    return list({1, 'Alpha', 3})
            log = [Alpha().m()]
            """,
            "[[1, 'Alpha', 3]]");

        yield return Case(
            "FunctionThenALiteralOfItsName",
            """
            def gamma():
                pass
            log = [list({1, 'gamma', 7})]
            """,
            "[[1, 7, 'gamma']]");

        yield return Case(
            "VariableThenALiteralOfItsName",
            """
            delta = 1
            log = [list({1, 'delta', 3})]
            """,
            "[[3, 1, 'delta']]");

        yield return Case(
            "ClassDeclaredGlobalInAFunctionLiteralInItsBody",
            """
            def f():
                global Beta
                class Beta:
                    x = list({3, 'Beta', 10})
                return Beta.x
            log = [f()]
            """,
            "[[3, 10, 'Beta']]");

        yield return Case(
            "ClassInAClassLiteralInTheInnerBody",
            """
            class Outer:
                class Beta:
                    x = list({3, 'Beta', 10})
            log = [Outer.Beta.x]
            """,
            "[[10, 3, 'Beta']]");

        yield return Case(
            "ClassInAClassLiteralAfterTheInnerClass",
            """
            class Outer:
                class Beta:
                    pass
                x = list({3, 'Beta', 10})
            log = [Outer.x]
            """,
            "[[3, 10, 'Beta']]");

        yield return Case(
            "LiteralOfTheNameIsTheClassDocstring",
            """
            class Alpha:
                'Alpha'
            x = list({1, 'Alpha', 3})
            log = [x]
            """,
            "[[1, 'Alpha', 3]]");

        yield return Case(
            "LiteralInAFunctionBeforeTheClassUsedAfter",
            """
            def early():
                return 'Alpha'
            class Alpha:
                pass
            log = [list({1, 'Alpha', 3})]
            """,
            "[[3, 1, 'Alpha']]");

        yield return Case(
            "DroppedLiteralBeforeTheClass",
            """
            x = 1
            'Alpha'
            class Alpha:
                pass
            log = [list({1, 'Alpha', 3})]
            """,
            "[[1, 'Alpha', 3]]");

        yield return Case(
            "LiteralInDeadCodeBeforeTheClass",
            """
            def early():
                return 1
                y = 'Alpha'
            class Alpha:
                pass
            log = [list({1, 'Alpha', 3})]
            """,
            "[[3, 1, 'Alpha']]");

        yield return Case(
            "ClassTwiceLiteralBetween",
            """
            class Alpha:
                pass
            x = list({1, 'Alpha', 3})
            class Alpha:
                pass
            log = [x]
            """,
            "[[1, 'Alpha', 3]]");

        yield return Case(
            "ClassThenALiteralOfItsNameOnlyInsideAnFString",
            """
            class Alpha:
                pass
            log = [f"{list({1, 'Alpha', 3})}"]
            """,
            """["[1, 'Alpha', 3]"]""");

        yield return Case(
            "LiteralOfTheNameOnlyInsideAnFStringThenTheClass",
            """
            x = f"{list({1, 'Alpha', 3})}"
            class Alpha:
                pass
            log = [x]
            """,
            """["[3, 1, 'Alpha']"]""");
    }

    #endregion
}
