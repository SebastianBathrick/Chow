using System;
using System.Collections.Generic;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    static class BuiltInFunctions
    {
        // Leaving callables as objects because SourceValue will box it into one anyway, and to make
        // it easy to change built-in function object types later. The way built-in functions are
        // currently handled is likely a temporary solution and is subject to change.
        static List<(string name, object callableObject)> _namedInvocableObjects;

        #region Properties

        /// <summary>List of built-in function names paired with their first-class function objects.</summary>
        public static List<(string name, object callableObject)> NamedInvocableObjects
        {
            get
            {
                if (_namedInvocableObjects != null)
                {
                    return _namedInvocableObjects;
                }

                // Lazily initialize in case the library client never imports built-ins
                _namedInvocableObjects = CreateBuiltInsMap();

                // Return a copy to avoid accidentally mutating the built-in functions field
                return new List<(string name, object callableObject)>(_namedInvocableObjects);
            }
        }

        // This property is used for unit tests
        public static string[] InvocableObjectNames
        {
            get
            {
                if (_namedInvocableObjects == null)
                {
                    _namedInvocableObjects = CreateBuiltInsMap();
                }

                var names = new string[_namedInvocableObjects.Count];

                for (var i = 0; i < _namedInvocableObjects.Count; i++)
                {
                    names[i] = _namedInvocableObjects[i].name;
                }

                return names;
            }
        }

        #endregion

        #region Invocable Object Creation Methods

        static List<(string, object)> CreateBuiltInsMap()
        {
            var printDef = new BuiltInDefinition(BuiltInNamePrint, Print, 0, short.MaxValue);
            var inputDef = new BuiltInDefinition(BuiltInNameInput, Input, 0, 1);
            var clearDef = new BuiltInDefinition(BuiltInNameClear, Clear);
            var floatDef = new BuiltInDefinition(BuiltInNameFloat, Float, 0, 1);
            var strDef = new BuiltInDefinition(BuiltInNameStr, Str, 0, 1);
            var intDef = new BuiltInDefinition(BuiltInNameInt, Int, 0, 1);
            var boolDef = new BuiltInDefinition(BuiltInNameBool, Bool, 0, 1);
            var listDef = new BuiltInDefinition(BuiltInNameList, List, 0, 1);
            var dictDef = new BuiltInDefinition(BuiltInNameDict, Dict, 0, 1);
            var lenDef = new BuiltInDefinition(BuiltInNameLen, Len, 1, 1);
            var absDef = new BuiltInDefinition(BuiltInNameAbs, Abs, 1, 1);
            var roundDef = new BuiltInDefinition(BuiltInNameRound, Round, 1, 2);
            var minDef = new BuiltInDefinition(BuiltInNameMin, Min, 1, short.MaxValue);
            var maxDef = new BuiltInDefinition(BuiltInNameMax, Max, 1, short.MaxValue);
            var rangeDef = new BuiltInDefinition(BuiltInNameRange, Range, 1, 3);
            var iterDef = new BuiltInDefinition(BuiltInNameIter, Iter, 1, 1);
            var nextDef = new BuiltInDefinition(BuiltInNameNext, Next, 1, 2);
            var reversedDef = new BuiltInDefinition(BuiltInNameReversed, Reversed, 1, 1);
            var setDef = new BuiltInDefinition(BuiltInNameSet, Set, 0, 1);
            var frozenSetDef = new BuiltInDefinition(BuiltInNameFrozenSet, FrozenSet, 0, 1);

            return new List<(string, object)>
            {
                (printDef.Name, BuildGuardedBuiltIn(printDef)),
                (inputDef.Name, BuildGuardedBuiltIn(inputDef)),
                (clearDef.Name, BuildGuardedBuiltIn(clearDef)),
                (floatDef.Name, BuildGuardedBuiltIn(floatDef)),
                (strDef.Name, BuildGuardedBuiltIn(strDef)),
                (intDef.Name, BuildGuardedBuiltIn(intDef)),
                (boolDef.Name, BuildGuardedBuiltIn(boolDef)),
                (listDef.Name, BuildGuardedBuiltIn(listDef)),
                (dictDef.Name, BuildGuardedBuiltIn(dictDef)),
                (lenDef.Name, BuildGuardedBuiltIn(lenDef)),
                (absDef.Name, BuildGuardedBuiltIn(absDef)),
                (roundDef.Name, BuildGuardedBuiltIn(roundDef)),
                (minDef.Name, BuildGuardedBuiltIn(minDef)),
                (maxDef.Name, BuildGuardedBuiltIn(maxDef)),
                (rangeDef.Name, BuildGuardedBuiltIn(rangeDef)),
                (iterDef.Name, BuildGuardedBuiltIn(iterDef)),
                (nextDef.Name, BuildGuardedBuiltIn(nextDef)),
                (reversedDef.Name, BuildGuardedBuiltIn(reversedDef)),
                (setDef.Name, BuildGuardedBuiltIn(setDef)),
                (frozenSetDef.Name, BuildGuardedBuiltIn(frozenSetDef))
            };
        }

        static Func<SourceValue[], SourceValue> BuildGuardedBuiltIn(BuiltInDefinition builtInDef)
        {

            return GuardedDelegateInvocation;

            SourceValue GuardedDelegateInvocation(SourceValue[] args)
            {
                if (builtInDef.HasParameters)
                {
                    ValidateArgumentCount(builtInDef, args);

                    if (!builtInDef.IsVoid)
                    {
                        return builtInDef.ValueReturnDelegateWithParams(args);
                    }

                    builtInDef.VoidDelegateWithParams(args);
                    return SourceValue.None;
                }

                if (!builtInDef.IsVoid)
                {
                    return builtInDef.ValueReturnDelegate();
                }

                builtInDef.VoidDelegate();
                return SourceValue.None;
            }
        }

        static void ValidateArgumentCount(BuiltInDefinition builtInDef, SourceValue[] args)
        {
            if (args != null)
            {
                if (args.Length >= builtInDef.MinimumArguments && args.Length <= builtInDef.MaximumArguments)
                {
                    return;
                }
            }
            else if (builtInDef.MinimumArguments == 0)
            {
                return;
            }

            // Python raises TypeError for wrong arg count to built-ins.
            throw new DataTypeException(
                $"{builtInDef.Name}() takes {builtInDef.MinimumArguments} to {builtInDef.MaximumArguments} arguments");
        }

        #endregion

        #region Invocable Object Methods

        // NOTE: When converting ChowValues to other types, use the internal conversion methods
        // like SourceValue.ToBool(), SourceValue.ToSource(), SourceValue.ToLong(), etc...

        static void Print(SourceValue[] args)
        {
            // Match Python: arguments are space-separated and the line is terminated with a single
            // newline. Zero-arg call still emits a blank line.
            if (HasZeroArguments(args))
            {
                Console.WriteLine();
                return;
            }

            for (var i = 0; i < args.Length; i++)
            {
                if (i > 0)
                {
                    Console.Write(' ');
                }

                Console.Write(args[i].ToString());
            }

            Console.WriteLine();
        }



        static SourceValue Input(SourceValue[] args)
        {
            // If there is an argument, then that is considered a prompt
            if (!HasZeroArguments(args))
            {
                // The prompt will not end the line
                Console.Write(args[0].ToString());
            }

            var input = Console.ReadLine() ?? string.Empty;
            return new SourceValue(input);
        }

        static void Clear()
        {
            Console.Clear();
        }

        static SourceValue Float(SourceValue[] args)
        {
            return HasZeroArguments(args) 
                ? new SourceValue(0.0) : new SourceValue(args[0].ToDouble());

        }

        static SourceValue Str(SourceValue[] args)
        {
            return HasZeroArguments(args) 
                ? new SourceValue(string.Empty) : new SourceValue(args[0].ToString());

        }

        static SourceValue Int(SourceValue[] args)
        {
            return HasZeroArguments(args) 
                ? new SourceValue(0L) : new SourceValue(args[0].ToLong());

        }

        static SourceValue Bool(SourceValue[] args)
        {
            return HasZeroArguments(args) 
                ? new SourceValue(false) : new SourceValue(args[0].ToBool());

        }

        static SourceValue List(SourceValue[] args)
        {
            var result = new SourceList();

            if (HasZeroArguments(args))
            {
                return new SourceValue(result);
            }

            var iterator = IteratorFactory.GetIterator(args[0]);
            while (iterator.TryMoveNext(out var current))
            {
                result.AppendItem(current);
            }

            return new SourceValue(result);
        }

        static SourceValue Dict(SourceValue[] args)
        {
            var result = new SourceDict();

            if (HasZeroArguments(args))
            {
                return new SourceValue(result);
            }

            if (args[0].DataType != DataType.Dict)
            {
                // Python: TypeError. Chow has no kwargs/mapping protocol yet, so only dict copy is supported.
                throw new DataTypeException($"'{DataTypeNames.GetTypeName(args[0])}' object is not iterable");
            }

            result.GetMethod("update")(new[] { args[0] });

            return new SourceValue(result);
        }

        static SourceValue Len(SourceValue[] args)
        {
            var value = args[0];

            switch (value.DataType)
            {
                case DataType.Str:
                    return new SourceValue(value.ToString().Length);
                case DataType.List:
                case DataType.Dict:
                case DataType.Range:
                case DataType.DictKeys:
                case DataType.DictValues:
                case DataType.Set:
                case DataType.FrozenSet:
                    return new SourceValue(value.ToISourceObject().Length);
            }

            throw new DataTypeException($"object of type '{DataTypeNames.GetTypeName(value)}' has no len()");
        }

        static SourceValue Abs(SourceValue[] args)
        {
            var value = args[0];

            switch (value.DataType)
            {
                case DataType.Long:
                {
                    var number = value.ToLong();

                    // Not Math.Abs, which raises an OverflowException for the smallest integer.
                    // Negating that one wraps, as integer overflow does everywhere else.
                    return new SourceValue(number < 0L ? unchecked(-number) : number);
                }
                case DataType.Double:
                    return new SourceValue(Math.Abs(value.ToDouble()));
                case DataType.Bool:
                    return new SourceValue(value.ToBool() ? 1L : 0L);
            }

            throw new DataTypeException($"bad operand type for abs(): '{DataTypeNames.GetTypeName(value)}'");
        }

        static SourceValue Round(SourceValue[] args)
        {
            var number = args[0].ToDouble();

            if (args.Length == 1)
            {
                return new SourceValue((long)Math.Round(number, MidpointRounding.ToEven));
            }

            var ndigits = (int)args[1].ToLong();
            return new SourceValue(Math.Round(number, ndigits, MidpointRounding.ToEven));
        }

        static SourceValue Min(SourceValue[] args)
        {
            return MinMax(args, true, "min");
        }

        static SourceValue Max(SourceValue[] args)
        {
            return MinMax(args, false, "max");
        }

        static SourceValue MinMax(SourceValue[] args, bool findLess, string name)
        {
            SourceIterator iterator;

            if (args.Length == 1)
            {
                iterator = IteratorFactory.GetIterator(args[0]);
            }
            else
            {
                var packed = new SourceList();

                foreach (var arg in args)
                {
                    packed.AppendItem(arg);
                }

                iterator = packed.GetIterator();
            }

            if (!iterator.TryMoveNext(out var winner))
            {
                throw new ValueException($"{name}() arg is an empty sequence");
            }

            while (iterator.TryMoveNext(out var next))
            {
                var replace = findLess
                    ? SourceValue.IsLess(winner, next).ToBool()
                    : SourceValue.IsGreater(winner, next).ToBool();

                if (replace)
                {
                    winner = next;
                }
            }

            return winner;
        }

        static SourceValue Range(SourceValue[] args)
        {
            long start;
            long stop;
            long step;

            switch (args.Length)
            {
                case 1:
                    start = 0;
                    stop = RequireRangeInt(args[0]);
                    step = 1;
                    break;
                case 2:
                    start = RequireRangeInt(args[0]);
                    stop = RequireRangeInt(args[1]);
                    step = 1;
                    break;
                default:
                {
                    start = RequireRangeInt(args[0]);
                    stop = RequireRangeInt(args[1]);
                    step = RequireRangeInt(args[2]);

                    if (step == 0)
                    {
                        throw new ValueException("range() arg 3 must not be zero");
                    }

                    break;
                }
            }

            return new SourceValue(new SourceRange(start, stop, step));
        }

        static SourceValue Iter(SourceValue[] args)
        {
            return new SourceValue(IteratorFactory.GetIterator(args[0]));
        }

        static SourceValue Next(SourceValue[] args)
        {
            if (args[0].DataType != DataType.Iterator)
            {
                throw new DataTypeException($"'{DataTypeNames.GetTypeName(args[0])}' object is not an iterator");
            }

            var iterator = (SourceIterator)args[0].ToObject();

            if (iterator.TryMoveNext(out var next))
            {
                return next;
            }

            // Python only raises StopIteration when no default is given.
            return args.Length == 2 ? args[1] : throw new StopIterationException();
        }

        static SourceValue Reversed(SourceValue[] args)
        {
            return new SourceValue(IteratorFactory.GetReversedIterator(args[0]));
        }

        static SourceValue Set(SourceValue[] args)
        {
            return HasZeroArguments(args)
                ? new SourceValue(new SourceSet(isFrozen: false))
                : new SourceValue(SourceSet.FromIterable(args[0], isFrozen: false));
        }

        static SourceValue FrozenSet(SourceValue[] args)
        {
            if (HasZeroArguments(args))
            {
                return new SourceValue(new SourceSet(isFrozen: true));
            }

            // frozenset(f) is f itself, as in CPython.
            return args[0].DataType == DataType.FrozenSet
                ? args[0]
                : new SourceValue(SourceSet.FromIterable(args[0], isFrozen: true));
        }

        static long RequireRangeInt(SourceValue arg)
        {
            if (arg.DataType != DataType.Long)
            {
                throw new DataTypeException(
                    $"'{DataTypeNames.GetTypeName(arg)}' object cannot be interpreted as an integer");
            }

            return arg;
        }

        static bool HasZeroArguments(SourceValue[] args)
        {
            return args == null || args.Length == 0;
        }

        #endregion

        #region Constants

        const string BuiltInNamePrint = "print";
        const string BuiltInNameInput = "input";
        const string BuiltInNameClear = "clear";
        const string BuiltInNameFloat = "float";
        const string BuiltInNameStr = "str";
        const string BuiltInNameInt = "int";
        const string BuiltInNameBool = "bool";
        const string BuiltInNameList = "list";
        const string BuiltInNameDict = "dict";
        const string BuiltInNameLen = "len";
        const string BuiltInNameAbs = "abs";
        const string BuiltInNameRound = "round";
        const string BuiltInNameMin = "min";
        const string BuiltInNameMax = "max";
        const string BuiltInNameRange = "range";
        const string BuiltInNameIter = "iter";
        const string BuiltInNameNext = "next";
        const string BuiltInNameReversed = "reversed";
        const string BuiltInNameSet = "set";
        const string BuiltInNameFrozenSet = "frozenset";

        #endregion
    }
}
