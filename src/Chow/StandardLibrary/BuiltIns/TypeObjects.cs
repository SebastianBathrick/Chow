using System.Collections.Generic;
using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>
    /// The type of every kind of value, which is what <c>type(x)</c> and <c>x.__class__</c> answer.
    /// An instance's type is its class. Every other value's is one shared object: a built-in such
    /// as <c>int</c>, or a type with no built-in name such as <c>NoneType</c>. Nothing here changes
    /// after it is made, so any number of threads can read it.
    /// </summary>
    static class TypeObjects
    {
        public const string ClassAttribute = "__class__";

        const string ClassAssignmentTypeErrorFormat = "__class__ must be set to a class, not '{0}' object";

        const string ClassAssignmentUnsupportedError =
            "__class__ assignment only supported for mutable types or ModuleType subclasses";

        /// <summary>The type of every class and of every type.</summary>
        public static readonly SourceValue Type = GetNamed("type");

        static readonly SourceValue Int = GetNamed("int");
        static readonly SourceValue Float = GetNamed("float");
        static readonly SourceValue Bool = GetNamed("bool");
        static readonly SourceValue Str = GetNamed("str");
        static readonly SourceValue List = GetNamed("list");
        static readonly SourceValue Dict = GetNamed("dict");
        static readonly SourceValue Set = GetNamed("set");
        static readonly SourceValue FrozenSet = GetNamed("frozenset");
        static readonly SourceValue Range = GetNamed("range");

        static readonly SourceValue NoneType =
            new SourceValue(new BuiltInUnnamedType(DataTypeNames.GetTypeName(DataType.None), SourceValue.None));

        static readonly SourceValue Function = CreateUnnamed(DataTypeNames.GetTypeName(DataType.Function));
        static readonly SourceValue Method = CreateUnnamed(SourceFunction.BoundMethodTypeName);
        static readonly SourceValue BuiltInFunction = CreateUnnamed(DataTypeNames.GetTypeName(DataType.BuiltIn));
        static readonly SourceValue Module = CreateUnnamed(SourceScope.ModuleTypeName);
        static readonly SourceValue DictKeys = CreateUnnamed(DataTypeNames.GetTypeName(DataType.DictKeys));
        static readonly SourceValue DictValues = CreateUnnamed(DataTypeNames.GetTypeName(DataType.DictValues));
        static readonly SourceValue Slice = CreateUnnamed(DataTypeNames.GetTypeName(DataType.Slice));

        // Neither is a type CPython has: a scope the host made that isn't a module, and a .NET value
        // or delegate the host passed in.
        static readonly SourceValue PlainScope = CreateUnnamed(DataTypeNames.GetTypeName(DataType.Scope));
        static readonly SourceValue HostObject = CreateUnnamed(DataTypeNames.GetTypeName(DataType.Object));

        // Each kind of iterator names its own type, so these are found by that name.
        static readonly Dictionary<string, SourceValue> IteratorTypes = CreateIteratorTypes();

        /// <summary>(CPython: <c>Py_TYPE</c>) Returns the type of <paramref name="value"/>.</summary>
        public static SourceValue Of(SourceValue value)
        {
            switch (value.DataType)
            {
                case DataType.Instance:
                    return new SourceValue(((SourceClassInstance)value.ToObject()).Class);
                case DataType.Long:
                case DataType.BigInt:
                    return Int;
                case DataType.Str:
                    return Str;
                case DataType.Double:
                    return Float;
                case DataType.Bool:
                    return Bool;
                case DataType.None:
                    return NoneType;
                case DataType.List:
                    return List;
                case DataType.Dict:
                    return Dict;
                case DataType.Set:
                    return Set;
                case DataType.FrozenSet:
                    return FrozenSet;
                case DataType.Range:
                    return Range;
                case DataType.Class:
                    return Type;
                case DataType.Function:
                    return ((SourceFunction)value.ToObject()).HasReceiver ? Method : Function;
                case DataType.BuiltIn:
                    return value.ToObject() is SourceBuiltInType ? Type : BuiltInFunction;
                case DataType.Scope:
                    return ((SourceScope)value.ToObject()).IsModule ? Module : PlainScope;
                case DataType.DictKeys:
                    return DictKeys;
                case DataType.DictValues:
                    return DictValues;
                case DataType.Slice:
                    return Slice;
                case DataType.Iterator:
                    return IteratorTypes[value.ToISourceObject().TypeName];
                case DataType.Object:
                    return HostObject;
                default:
                    throw new UnreachableException(nameof(Of));
            }
        }

        /// <summary>
        /// (CPython: object_set_class) The error for assigning <c>__class__</c> where that can't be
        /// done: the value isn't a class, or the object isn't an instance of a class a script made.
        /// </summary>
        public static DataTypeException CreateClassAssignmentError(SourceValue value)
        {
            var isType = value.DataType == DataType.Class
                || (value.DataType == DataType.BuiltIn && value.ToObject() is SourceBuiltInType);

            return new DataTypeException(
                isType
                    ? ClassAssignmentUnsupportedError
                    : string.Format(ClassAssignmentTypeErrorFormat, DataTypeNames.GetTypeName(value)));
        }

        static SourceValue GetNamed(string name)
        {
            return BuiltInFunctions.TryGetValue(name, out var type)
                ? type
                : throw new UnreachableException(nameof(GetNamed));
        }

        static SourceValue CreateUnnamed(string name)
        {
            return new SourceValue(new BuiltInUnnamedType(name));
        }

        static Dictionary<string, SourceValue> CreateIteratorTypes()
        {
            var types = new Dictionary<string, SourceValue>();

            foreach (var name in IteratorFactory.TypeNames)
            {
                // reversed is the one iterator type with a built-in name.
                types.Add(name, BuiltInFunctions.TryGetValue(name, out var named) ? named : CreateUnnamed(name));
            }

            return types;
        }
    }
}
