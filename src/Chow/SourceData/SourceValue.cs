using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Chow.Code;
using Chow.Interpreter.Exceptions;

namespace Chow.SourceData
{
    /// <summary>
    /// Represents an immutable Chow value of varying Chow data types, with the main types being:
    /// <b>int, float, str, bool, None, list, dict, and range</b>.
    /// </summary>
    [StructLayout(LayoutKind.Explicit)]
    readonly struct SourceValue : IEquatable<SourceValue>
    {
        // TODO: Major refactor going on currently
        public static readonly SourceValue None = new SourceValue(DataType.None);

        /// <summary>Represents the SourceValue equivalent to null/nil/none values.</summary>
        [FieldOffset(ObjectFieldOffset)] readonly object _obj;
        [FieldOffset(LongFieldOffset)] readonly long _long;
        [FieldOffset(DoubleFieldOffset)] readonly double _dbl;
        
        [field: FieldOffset(TagFieldOffset)]
        internal DataType DataType
        {
            get;
        }
        
        public bool IsNone => DataType == DataType.None;

        public bool IsList => DataType == DataType.List;

        public bool IsDictionary => DataType == DataType.Dict;

        public bool IsScope => DataType == DataType.Scope;

        public bool IsString => DataType == DataType.Str;

        public bool IsClass => DataType == DataType.Class;

        public bool IsClassInstance => DataType == DataType.Instance;

        bool LongToBoolValue => _long == BoolTrueToLong;

        #region Constructors

        SourceValue(
            DataType dataType = DataType.None,
            bool boolValue = NotBoolInitialValue,
            object objVal = NotObjectInitialValue,
            long longVal = NotLongInitialValue,
            double doubleVal = NotDoubleInitialValue)
        {
            DataType = dataType;
            _obj = objVal;

            // _long and _dbl share the same FieldOffset (explicit-layout union). The compiler still
            // requires both to be definitely assigned, so every branch sets the live field to its
            // value and the dead field to its default — each field is written exactly once.
            switch (dataType)
            {
                case DataType.Bool:
                    _dbl = NotDoubleInitialValue;
                    _long = boolValue ? BoolTrueToLong : BoolFalseToLong;
                    break;
                case DataType.Double:
                    _long = NotLongInitialValue;
                    _dbl = doubleVal;
                    break;
                case DataType.Object:
                case DataType.List:
                case DataType.Dict:
                case DataType.Range:
                case DataType.Function:
                case DataType.Slice:
                case DataType.Scope:
                case DataType.Class:
                case DataType.Instance:
                case DataType.DictKeys:
                case DataType.DictValues:
                case DataType.Iterator:
                case DataType.Set:
                case DataType.FrozenSet:
                case DataType.BuiltIn:
                case DataType.BigInt:
                case DataType.Str:
                case DataType.None:
                case DataType.Long:
                    _dbl = NotDoubleInitialValue;
                    _long = longVal;
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(dataType), dataType, null);
            }
        }

        internal SourceValue(long value) : this(DataType.Long, longVal: value) {}

        /// <summary>
        /// An int of any size. A number that fits in 64 bits becomes a <see cref="DataType.Long"/>,
        /// so a <see cref="DataType.BigInt"/> never holds one. That is what lets everything that
        /// reads a Long go on working for every number that fits one, and it means the two kinds
        /// never hold equal numbers. Nothing else creates a BigInt.
        /// </summary>
        internal SourceValue(BigInteger value)
        {
            this = value >= long.MinValue && value <= long.MaxValue
                ? new SourceValue((long)value)
                : new SourceValue(DataType.BigInt, objVal: value);
        }

        internal SourceValue(double val) : this(DataType.Double, doubleVal: val) {}

        internal SourceValue(bool value) : this(DataType.Bool, value) {}

        internal SourceValue(string value) : this(DataType.Str, objVal: value) {}

        /// <summary>
        /// The value's tag comes from the object itself, so every ISourceObject kind shares this
        /// path.
        /// </summary>
        internal SourceValue(ISourceObject srcObj) : this(srcObj.Type, objVal: srcObj) {}

        /// <summary>
        /// Resolves and converts the value of <paramref name="obj"/> and initializes instance with
        /// the converted value (if a dataType is defined for that type).
        /// </summary>
        internal SourceValue(object obj)
        {
            switch (obj)
            {
                case null:
                    // TODO: Look into changing this to SourceValue.None.
                    throw new ArgumentNullException(nameof(obj));
                case string strValue:
                    this = new SourceValue(strValue);
                    break;
                case long longValue:
                    this = new SourceValue(longValue);
                    break;
                case int intValue:
                    this = new SourceValue(intValue);
                    break;
                case BigInteger bigValue:
                    this = new SourceValue(bigValue);
                    break;
                case double doubleValue:
                    this = new SourceValue(doubleValue);
                    break;
                case bool boolValue:
                    this = new SourceValue(boolValue);
                    break;
                case ISourceObject srcObj:
                    this = new SourceValue(srcObj);
                    break;
                case SourceValue chowValue:
                    // **IMPORTANT**: CHOW VALUES ARE NEVER DIRECTLY WRAPPED IN OTHER CHOW VALUE INSTANCES
                    this = chowValue;
                    break;
                default:
                    DataType = DataType.Object;
                    _obj = obj;
                    _long = NotLongInitialValue;
                    _dbl = NotDoubleInitialValue;
                    break;
            }
        }

        #endregion

        #region Conversion Methods

        // NOTE: These methods are for internal use only and are more performant than AsType<T>()
        // that is intended for the library's client

        internal bool ToBool()
        {
            switch (DataType)
            {
                case DataType.None:
                    return NoneToBool;

                case DataType.Bool:
                    return LongToBoolValue;

                case DataType.Object:
                    return ObjectToBool;

                case DataType.Long:
                    return _long != LongToBoolFalse;

                case DataType.BigInt:
                    return BigIntToBool;

                case DataType.Double:
                    return Math.Abs(_dbl - DoubleToBoolFalse) > TOLERANCE;

                case DataType.Str:
                    return StringToBool();

                case DataType.List:
                case DataType.Dict:
                case DataType.Range:
                case DataType.Function:
                case DataType.Slice:
                case DataType.Class:
                case DataType.Instance:
                case DataType.DictKeys:
                case DataType.DictValues:
                case DataType.Iterator:
                case DataType.Set:
                case DataType.FrozenSet:
                case DataType.BuiltIn:
                    return ((ISourceObject)_obj).Truthiness;
                case DataType.Scope when ((SourceScope)_obj).IsModule:
                    return true;
                default:
                    throw new DataTypeException(GetConversionErrorMessage(this, DataType.Bool));
            }
        }

        const double TOLERANCE = 0.000000000000001;

        internal long ToLong()
        {
            switch (DataType)
            {
                case DataType.Bool:
                    return LongToBoolValue ? BoolTrueToLong : BoolFalseToLong;

                case DataType.Long:
                    return _long;

                case DataType.Double:
                    return (long)_dbl;

                case DataType.Str:
                    return StringToLong();

                case DataType.BigInt:
                    // Raised rather than wrapped, so a caller that needs 64 bits and was never
                    // taught about bigger ints fails with a Python error.
                    throw new OverflowErrorException(PythonInt.LongError);

                default:
                    throw new DataTypeException(GetConversionErrorMessage(this, DataType.Long));
            }

        }

        /// <summary>The number a bool or an int of either size holds.</summary>
        internal BigInteger ToBigInteger()
        {
            switch (DataType)
            {
                case DataType.Bool:
                    return LongToBoolValue ? BoolTrueToLong : BoolFalseToLong;

                case DataType.Long:
                    return _long;

                case DataType.BigInt:
                    return (BigInteger)_obj;

                default:
                    throw new DataTypeException(GetConversionErrorMessage(this, DataType.Long));
            }
        }

        /// <summary>
        /// (Python: <c>int(x)</c>) This value as an int of whichever size holds it: a float
        /// loses its fraction, and a string is read as decimal digits.
        /// </summary>
        internal SourceValue ToInteger()
        {
            switch (DataType)
            {
                case DataType.Bool:
                    return new SourceValue(LongToBoolValue ? BoolTrueToLong : BoolFalseToLong);

                case DataType.Long:
                case DataType.BigInt:
                    return this;

                case DataType.Double:
                    return PythonInt.FromDouble(_dbl);

                case DataType.Str:
                    return PythonInt.Parse((string)_obj);

                default:
                    throw new DataTypeException(GetConversionErrorMessage(this, DataType.Long));
            }
        }

        internal double ToDouble()
        {
            switch (DataType)
            {
                case DataType.Bool:
                    return LongToBoolValue ? BoolTrueToDouble : BoolFalseToDouble;

                case DataType.Long:
                    return _long;

                case DataType.Double:
                    return _dbl;

                case DataType.BigInt:
                    return BigIntToDouble();

                case DataType.Str:
                    return StringToDouble();

                default:
                    throw new DataTypeException(GetConversionErrorMessage(this, DataType.Double));
            }
        }

        internal object ToObject()
        {
            switch (DataType)
            {
                case DataType.None:
                    return null;

                case DataType.Bool:
                    return LongToBoolValue;

                case DataType.Long:
                    return _long;

                case DataType.Double:
                    return _dbl;

                default:
                    return _obj;
            }
        }

        public static SourceValue[] ToSourceValues(object[] args)
        {
            var srcValArgs = new SourceValue[args.Length];
            for (var i = 0; i < args.Length; i++)
            {
                srcValArgs[i] = new SourceValue(args[i]);
            }

            return srcValArgs;
        }

        public static object[] ToObjects(SourceValue[] args)
        {
            var objArgs = new object[args.Length];
            for (var i = 0; i < args.Length; i++)
            {
                objArgs[i] = args[i].ToObject();
            }

            return objArgs;
        }


        internal ISourceObject ToISourceObject()
        {
            return (ISourceObject)_obj;
        }

        // The object slot as it is, with no cast and none of the boxing ToObject() does. Null for
        // a value that holds no object. Small enough to be inlined wherever it is called, which
        // ToObject() isn't: a call that stays a call takes the value's address and keeps the
        // caller's local out of the registers.
        internal object ToObjectReference()
        {
            return _obj;
        }

        public override string ToString()
        {
            switch (DataType)
            {
                case DataType.None:
                    // TODO: Update this class to use DataTypeNames where literals or consts are used
                    return NoneToString;

                case DataType.Bool:
                    return LongToBoolValue ? BoolTrueToString : BoolFalseToString;

                case DataType.Long:
                    return _long.ToString(CultureInfo.InvariantCulture);

                case DataType.BigInt:
                    return BigIntToString();

                case DataType.Double:
                    return FloatToString();

                // Its own case because this is the conversion string concatenation and
                // f-strings make most, and the default case is a test further away.
                case DataType.Str:
                    return (string)_obj;

                default:
                    return _obj.ToString();
            }
        }

        /// <summary>
        /// Python's <c>repr()</c>: the same as <see cref="ToString"/> except that strings are quoted
        /// and escaped. Containers use it for their elements.
        /// </summary>
        internal string ToRepresentation()
        {
            switch (DataType)
            {
                case DataType.Str:
                    return StringRepresentation.Format((string)_obj);

                case DataType.None:
                case DataType.Bool:
                case DataType.Long:
                case DataType.BigInt:
                case DataType.Double:
                    return ToString();

                default:
                    return _obj is ISourceObject srcObj ? srcObj.ToRepresentation() : ToString();
            }
        }

        /// <summary>
        /// Appends <see cref="ToRepresentation"/> to <paramref name="sb"/>, writing strings straight
        /// into it so containers don't allocate a string per element.
        /// </summary>
        internal void AppendRepresentation(StringBuilder sb)
        {
            if (DataType == DataType.Str)
            {
                StringRepresentation.Append(sb, (string)_obj);
                return;
            }

            sb.Append(ToRepresentation());
        }

        static string GetConversionErrorMessage(SourceValue fromValue, DataType toDataType)
        {
            return
                $"Cannot convert {DataTypeNames.GetTypeName(fromValue)} to {DataTypeNames.GetTypeName(toDataType)}";
        }

        #endregion

        #region Conversion Helpers

        bool StringToBool()
        {
            if (_obj is string strValue)
            {
                return strValue.Length != StringLengthToBool;
            }

            throw new InvalidOperationException("Expected string value for boolean comparison");
        }

        long StringToLong()
        {
            if (!(_obj is string strValue))
            {
                throw new InvalidOperationException("Expected string value for long conversion");
            }

            // Read by the one parser there is for ints, so that a number too large for 64 bits is
            // reported as that and not as something that isn't a number.
            return PythonInt.Parse(strValue).ToLong();
        }

        double StringToDouble()
        {
            if (!(_obj is string strValue))
            {
                throw new InvalidOperationException("Expected string value for double conversion");
            }

            // Read by Chow's own parser: the runtime's differs from CPython's, and between
            // runtimes.
            return PythonFloat.Parse(strValue);
        }

        // The conversions of an int past 64 bits. Out of line so that ToDouble and ToString have
        // no BigInteger local: see the remarks on PythonInt.
        [MethodImpl(MethodImplOptions.NoInlining)]
        double BigIntToDouble()
        {
            return PythonInt.ToDouble((BigInteger)_obj);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        string BigIntToString()
        {
            return PythonInt.Format((BigInteger)_obj);
        }

        // Written by Chow's own formatter: the runtime's gives other digits than CPython on
        // every runtime, and far fewer of them on .NET Framework and Mono.
        string FloatToString()
        {
            return PythonFloat.Format(_dbl);
        }

        #endregion

        #region Constants

        // GetHashCode mixing multiplier (standard small prime for combining hashes)
        const int HashCombinePrime = 397;

        // Constructor defaults
        const bool NotBoolInitialValue = false;
        const object NotObjectInitialValue = null;
        const long NotLongInitialValue = 0L;
        const double NotDoubleInitialValue = 0.0;

        // ToBool source representations (numeric "false" values)
        const long LongToBoolFalse = 0L;
        const double DoubleToBoolFalse = 0.0;

        // ToBool source representations (container/string "false" lengths, plus None/Object fixed reps)
        const int StringLengthToBool = 0;
        const bool NoneToBool = false;
        const bool ObjectToBool = true;

        // A BigInt is never zero: zero fits in 64 bits, so it is a Long.
        const bool BigIntToBool = true;

        // ToLong source representations (bool -> long)
        const long BoolFalseToLong = 0L;
        const long BoolTrueToLong = 1L;

        // ToDouble source representations (bool -> double)
        const double BoolFalseToDouble = 0.0;
        const double BoolTrueToDouble = 1.0;

        // ToSource source representations (None/bool -> str)
        // TODO: Replace with Utility.DataTypeNames
        const string NoneToString = "None";
        const string BoolFalseToString = "False";
        const string BoolTrueToString = "True";

        const int ObjectFieldOffset = 0;
        const int LongFieldOffset = 8;
        const int DoubleFieldOffset = 8;
        const int TagFieldOffset = 16;

        #endregion

        #region Implicit Operators

        public static implicit operator SourceValue(bool value)
        {
            return new SourceValue(value);
        }

        public static implicit operator bool(SourceValue value)
        {
            return value.ToBool();
        }

        public static implicit operator SourceValue(long value)
        {
            return new SourceValue(value);
        }

        public static implicit operator long(SourceValue value)
        {
            return value.ToLong();
        }

        public static implicit operator SourceValue(BigInteger value)
        {
            return new SourceValue(value);
        }

        public static implicit operator BigInteger(SourceValue value)
        {
            return value.ToBigInteger();
        }

        public static implicit operator SourceValue(double value)
        {
            return new SourceValue(value);
        }

        public static implicit operator double(SourceValue value)
        {
            return value.ToDouble();
        }

        public static implicit operator SourceValue(string value)
        {
            return new SourceValue(value);
        }

        public static implicit operator string(SourceValue value)
        {
            return value.ToString();
        }
        
        #endregion

        // Add, Subtract, Multiply and the comparisons answer int-with-int and float-with-float here,
        // inline in the instruction loop, which skips the evaluator's table lookup and conversions.
        // Every other pairing goes to the evaluator, and so does a pair of ints whose result
        // doesn't fit in 64 bits: the evaluator works that one out again as a bigger int. Each of
        // these branches must give exactly what its evaluator gives for the same operands;
        // OperatorFastPathTests checks that they do. Add and Subtract also answer `+=` and `-=`, which
        // only differ for the operands that go to an evaluator.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SourceValue Add(SourceValue r, SourceValue l, bool isInPlace = false)
        {
            if (l.DataType == DataType.Long && r.DataType == DataType.Long)
            {
                var sum = unchecked(l._long + r._long);

                // The sum fits unless both operands have the sign it lacks.
                if (((l._long ^ sum) & (r._long ^ sum)) >= 0L)
                {
                    return new SourceValue(sum);
                }
            }
            else if (l.DataType == DataType.Double && r.DataType == DataType.Double)
            {
                return new SourceValue(l._dbl + r._dbl);
            }

            return isInPlace
                ? InPlaceEvaluator.Evaluate(Operator.Add, ref r, ref l)
                : ArithmeticEvaluator.Add(ref r, ref l);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SourceValue Subtract(SourceValue r, SourceValue l, bool isInPlace = false)
        {
            if (l.DataType == DataType.Long && r.DataType == DataType.Long)
            {
                var difference = unchecked(l._long - r._long);

                // The difference fits unless the operands' signs differ and it lost the left one's.
                if (((l._long ^ r._long) & (l._long ^ difference)) >= 0L)
                {
                    return new SourceValue(difference);
                }
            }
            else if (l.DataType == DataType.Double && r.DataType == DataType.Double)
            {
                return new SourceValue(l._dbl - r._dbl);
            }

            return isInPlace
                ? InPlaceEvaluator.Evaluate(Operator.Subtract, ref r, ref l)
                : ArithmeticEvaluator.Subtract(ref r, ref l);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SourceValue Multiply(SourceValue r, SourceValue l)
        {
            if (l.DataType == DataType.Long && r.DataType == DataType.Long)
            {
                // Two factors that each fit in 32 bits can't overflow 64. That is nearly every
                // multiplication a script does; the evaluator checks the product of any other pair.
                if ((int)l._long == l._long && (int)r._long == r._long)
                {
                    return new SourceValue(l._long * r._long);
                }
            }
            else if (l.DataType == DataType.Double && r.DataType == DataType.Double)
            {
                return new SourceValue(l._dbl * r._dbl);
            }

            return ArithmeticEvaluator.Multiply(ref r, ref l);
        }

        public static SourceValue Divide(SourceValue r, SourceValue l)
        {
            return ArithmeticEvaluator.Divide(ref r, ref l);
        }

        public static SourceValue Mod(SourceValue r, SourceValue l)
        {
            return ArithmeticEvaluator.Mod(ref r, ref l);
        }

        public static SourceValue Floor(SourceValue r, SourceValue l)
        {
            return ArithmeticEvaluator.EvaluateFloorDivision(ref r, ref l);
        }

        public static SourceValue Pow(SourceValue r, SourceValue l)
        {
            return ArithmeticEvaluator.Pow(ref r, ref l);
        }

        public static SourceValue Negate(SourceValue operand)
        {
            return ArithmeticEvaluator.EvaluateNegation(ref operand);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SourceValue IsEqual(SourceValue r, SourceValue l)
        {
            if (l.DataType == DataType.Long && r.DataType == DataType.Long)
            {
                return new SourceValue(l._long == r._long);
            }

            if (l.DataType == DataType.Double && r.DataType == DataType.Double)
            {
                return new SourceValue(l._dbl == r._dbl);
            }

            return ComparisonEvaluator.EvaluateEqual(ref r, ref l);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SourceValue IsNotEqual(SourceValue r, SourceValue l)
        {
            if (l.DataType == DataType.Long && r.DataType == DataType.Long)
            {
                return new SourceValue(l._long != r._long);
            }

            if (l.DataType == DataType.Double && r.DataType == DataType.Double)
            {
                return new SourceValue(l._dbl != r._dbl);
            }

            return ComparisonEvaluator.EvaluateNotEqual(ref r, ref l);
        }

        public static SourceValue IsIdentical(SourceValue r, SourceValue l)
        {
            return ComparisonEvaluator.EvaluateIs(ref r, ref l);
        }

        public static SourceValue IsNotIdentical(SourceValue r, SourceValue l)
        {
            return ComparisonEvaluator.EvaluateIsNot(ref r, ref l);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SourceValue IsLess(SourceValue r, SourceValue l)
        {
            if (l.DataType == DataType.Long && r.DataType == DataType.Long)
            {
                return new SourceValue(l._long < r._long);
            }

            if (l.DataType == DataType.Double && r.DataType == DataType.Double)
            {
                return new SourceValue(l._dbl < r._dbl);
            }

            return ComparisonEvaluator.EvaluateLess(ref r, ref l);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SourceValue IsGreater(SourceValue r, SourceValue l)
        {
            if (l.DataType == DataType.Long && r.DataType == DataType.Long)
            {
                return new SourceValue(l._long > r._long);
            }

            if (l.DataType == DataType.Double && r.DataType == DataType.Double)
            {
                return new SourceValue(l._dbl > r._dbl);
            }

            return ComparisonEvaluator.EvaluateGreater(ref r, ref l);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SourceValue IsLessOrEqual(SourceValue r, SourceValue l)
        {
            if (l.DataType == DataType.Long && r.DataType == DataType.Long)
            {
                return new SourceValue(l._long <= r._long);
            }

            if (l.DataType == DataType.Double && r.DataType == DataType.Double)
            {
                return new SourceValue(l._dbl <= r._dbl);
            }

            return ComparisonEvaluator.EvaluateLessEqual(ref r, ref l);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SourceValue IsGreaterOrEqual(SourceValue r, SourceValue l)
        {
            if (l.DataType == DataType.Long && r.DataType == DataType.Long)
            {
                return new SourceValue(l._long >= r._long);
            }

            if (l.DataType == DataType.Double && r.DataType == DataType.Double)
            {
                return new SourceValue(l._dbl >= r._dbl);
            }

            return ComparisonEvaluator.EvaluateGreaterEqual(ref r, ref l);
        }

        public static SourceValue BitwiseOr(SourceValue r, SourceValue l)
        {
            return BitwiseEvaluator.Or(ref r, ref l);
        }

        public static SourceValue BitwiseAnd(SourceValue r, SourceValue l)
        {
            return BitwiseEvaluator.And(ref r, ref l);
        }

        public static SourceValue BitwiseXor(SourceValue r, SourceValue l)
        {
            return BitwiseEvaluator.Xor(ref r, ref l);
        }

        public static SourceValue Not(SourceValue operand)
        {
            return LogicEvaluator.EvaluateNot(ref operand);
        }

        public bool Equals(SourceValue other)
        {
            // Cheapest, most-discriminating check first; _long and _dbl overlap in the
            // explicit-layout union, so one bitwise compare covers both numeric fields.
            return DataType == other.DataType && _long == other._long && Equals(_obj, other._obj);
        }

        public override bool Equals(object obj)
        {
            return obj is SourceValue other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                // _dbl shares _long's bits in the union, so hashing _long covers both.
                var hashCode = _obj != null ? _obj.GetHashCode() : 0;
                hashCode = hashCode * HashCombinePrime ^ _long.GetHashCode();
                hashCode = hashCode * HashCombinePrime ^ (int)DataType;
                return hashCode;
            }
        }
    }
}
