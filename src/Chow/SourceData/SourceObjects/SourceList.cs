using System;
using System.Collections.Generic;
using System.Text;
using Chow.Code;
using Chow.Interpreter.Exceptions;

namespace Chow.SourceData
{
    class SourceList : SourceObject
    {
        const string MethodAppendName = "append";
        const string MethodClearName = "clear";
        const string MethodInsertName = "insert";
        const string MethodPopName = "pop";
        const string MethodRemoveName = "remove";
        const string MethodReverseName = "reverse";

        const string IndexTypeErrorFormat = "list indices must be integers, not {0}";
        const string IntegerArgErrorFormat = "'{0}' object cannot be interpreted as an integer";

        static readonly BuiltInMethodTable Methods = CreateMethods();

        readonly List<SourceValue> _elements = new List<SourceValue>();

        public int Count => _elements.Count;

        public override DataType Type => DataType.List;

        public override bool HasLength => true;

        public override int Length => _elements.Count;

        public override SourceValue GetItem(SourceValue key)
        {
            switch (key.DataType)
            {
                case DataType.Long:
                    return this[(int)key.ToLong()];
                case DataType.Slice:
                {
                    var slice = (SourceSlice)key.ToISourceObject();
                    return GetSlice(slice.Start, slice.Stop, slice.Step);
                }
                default:
                    throw InvalidIndex(key);
            }

        }

        public override void SetItem(SourceValue key, SourceValue value)
        {
            if (key.DataType != DataType.Long)
            {
                throw InvalidIndex(key);
            }

            this[(int)key.ToLong()] = value;
        }

        // The error for an index that isn't an int that fits in 64 bits.
        static RuntimeException InvalidIndex(SourceValue key)
        {
            // CPython turns the index into a machine integer before it looks at the list, so an
            // int too large for one is reported as that and not as out of range.
            if (key.DataType == DataType.BigInt)
            {
                return new IndexException(PythonInt.IndexSizedError);
            }

            return new DataTypeException(
                string.Format(IndexTypeErrorFormat, DataTypeNames.GetTypeName(key)));
        }

        // The error for a method's index argument that isn't an int that fits in 64 bits.
        static RuntimeException InvalidIndexArgument(SourceValue arg)
        {
            if (arg.DataType == DataType.BigInt)
            {
                return new OverflowErrorException(PythonInt.SizeError);
            }

            return new DataTypeException(
                string.Format(IntegerArgErrorFormat, DataTypeNames.GetTypeName(arg)));
        }

        public override void AppendItem(SourceValue value)
        {
            _elements.Add(value);
        }

        protected override BuiltInMethodTable MethodTable => Methods;

        // Python `in` compares with == semantics, not strict identity/equality.
        public override bool Contains(SourceValue value)
        {
            for (var i = 0; i < _elements.Count; i++)
            {
                if (SourceValue.IsEqual(value, _elements[i]).ToBool())
                {
                    return true;
                }
            }

            return false;
        }

        public override SourceIterator GetIterator()
        {
            return new SourceListIterator(this);
        }

        public override SourceIterator GetReversedIterator()
        {
            return new SourceListReverseIterator(this);
        }

        public override bool EqualsTo(SourceObject other)
        {
            return other is SourceList list && ElementsEqual(this, list);
        }

        public SourceValue this[int index]
        {
            get
            {
                var idx = NormalizeIndex(index);
                return _elements[idx];
            }
            set
            {
                var idx = NormalizeIndex(index);
                _elements[idx] = value;
            }
        }

        int NormalizeIndex(int index)
        {
            var idx = index < 0 ? _elements.Count + index : index;

            if (idx < 0 || idx >= _elements.Count)
            {
                throw new IndexException("list index out of range");
            }

            return idx;
        }

        // The argument counts are checked against the signatures in CreateMethods before any of
        // these methods run.
        SourceValue Append(SourceValue[] args)
        {
            _elements.Add(args[0]);
            return SourceValue.None;
        }

        SourceValue Clear()
        {
            _elements.Clear();
            return SourceValue.None;
        }

        SourceValue Insert(SourceValue[] args)
        {
            if (args[0].DataType != DataType.Long)
            {
                throw InvalidIndexArgument(args[0]);
            }

            var idx = (int)args[0];

            if (idx < 0)
            {
                idx = Math.Max(0, _elements.Count + idx);
            }
            else if (idx > _elements.Count)
            {
                idx = _elements.Count;
            }

            _elements.Insert(idx, args[1]);
            return SourceValue.None;
        }

        SourceValue Pop(SourceValue[] args)
        {
            if (_elements.Count == 0)
            {
                throw new IndexException("pop from empty list");
            }

            var index = _elements.Count - 1;

            if (args.Length == 1)
            {
                if (args[0].DataType != DataType.Long)
                {
                    throw InvalidIndexArgument(args[0]);
                }

                index = (int)args[0];

                if (index < 0)
                {
                    index = _elements.Count + index;
                }

                if (index < 0 || index >= _elements.Count)
                {
                    throw new IndexException("pop index out of range");
                }
            }

            var value = _elements[index];
            _elements.RemoveAt(index);

            return value;
        }

        SourceValue Remove(SourceValue[] args)
        {
            for (var i = 0; i < _elements.Count; i++)
            {
                if (!SourceValue.IsEqual(_elements[i], args[0]).ToBool())
                {
                    continue;
                }

                _elements.RemoveAt(i);
                return SourceValue.None;
            }

            throw new ValueException("list.remove(x): x not in list");
        }

        SourceValue Reverse()
        {
            _elements.Reverse();
            return SourceValue.None;
        }

        internal override SourceValue InvokeMethod(int methodId, SourceValue[] args)
        {
            switch ((Method)methodId)
            {
                case Method.Append:
                    return Append(args);
                case Method.Clear:
                    return Clear();
                case Method.Insert:
                    return Insert(args);
                case Method.Pop:
                    return Pop(args);
                case Method.Remove:
                    return Remove(args);
                case Method.Reverse:
                    return Reverse();
                default:
                    return base.InvokeMethod(methodId, args);
            }
        }

        // A new method needs a member of Method, a row here, and a case in InvokeMethod.
        static BuiltInMethodTable CreateMethods()
        {
            var methods = new BuiltInMethodTable(DataTypeNames.GetTypeName(DataType.List));

            methods.Add(MethodAppendName, (int)Method.Append, BuiltInArity.OneArgument);
            methods.Add(MethodClearName, (int)Method.Clear, BuiltInArity.NoArguments);
            methods.Add(MethodInsertName, (int)Method.Insert, 2, 2);
            methods.Add(MethodPopName, (int)Method.Pop, 0, 1);
            methods.Add(MethodRemoveName, (int)Method.Remove, BuiltInArity.OneArgument);
            methods.Add(MethodReverseName, (int)Method.Reverse, BuiltInArity.NoArguments);

            return methods;
        }

        public static bool ElementsEqual(SourceList a, SourceList b)
        {
            if (a._elements.Count != b._elements.Count)
            {
                return false;
            }

            for (var i = 0; i < a._elements.Count; i++)
            {
                if (!SourceValue.IsEqual(a._elements[i], b._elements[i]).ToBool())
                {
                    return false;
                }
            }

            return true;
        }

        public static SourceList Concat(SourceList a, SourceList b)
        {
            var result = new SourceList();
            result._elements.AddRange(a._elements);
            result._elements.AddRange(b._elements);
            return result;
        }

        /// <summary>
        /// A new list holding <paramref name="a"/>'s items <paramref name="n"/> times over. The
        /// caller checks that the result's length fits in an int.
        /// </summary>
        /// <exception cref="MemoryException">The result is too large to allocate.</exception>
        public static SourceList Repeat(SourceList a, int n)
        {
            var result = new SourceList();

            if (n <= 0)
            {
                return result;
            }

            try
            {
                // Sized up front so that a result too large to allocate fails here, on one
                // allocation, before any of it has been built.
                result._elements.Capacity = a._elements.Count * n;

                for (var i = 0; i < n; i++)
                {
                    result._elements.AddRange(a._elements);
                }
            }
            catch (OutOfMemoryException)
            {
                // CPython raises MemoryError when it can't allocate the list either.
                throw new MemoryException();
            }

            return result;
        }

        // FUTURE: strings will need a parallel GetSlice returning a string, not a list. Do not abstract.
        SourceValue GetSlice(SourceValue startValue, SourceValue stopValue, SourceValue stepValue)
        {
            var length = _elements.Count;

            var step = SliceArgOrDefault(stepValue, 1);

            if (step == 0)
            {
                throw new ValueException("slice step cannot be zero");
            }

            int lower;
            int upper;

            if (step > 0)
            {
                lower = 0;
                upper = length;
            }
            else
            {
                lower = -1;
                upper = length - 1;
            }

            int start;

            if (startValue.DataType == DataType.None)
            {
                start = step < 0 ? upper : lower;
            }
            else
            {
                start = SliceArgOrDefault(startValue, 0);

                if (start < 0)
                {
                    start += length;
                }

                if (start < lower)
                {
                    start = lower;
                }

                if (start > upper)
                {
                    start = upper;
                }
            }

            int stop;

            if (stopValue.DataType == DataType.None)
            {
                stop = step < 0 ? lower : upper;
            }
            else
            {
                stop = SliceArgOrDefault(stopValue, 0);

                if (stop < 0)
                {
                    stop += length;
                }

                if (stop < lower)
                {
                    stop = lower;
                }

                if (stop > upper)
                {
                    stop = upper;
                }
            }

            var sliced = new SourceList();

            // Counted in 64 bits: a step near the largest int would overflow a 32-bit counter
            // on its first addition.
            if (step > 0)
            {
                for (long i = start; i < stop; i += step)
                {
                    sliced._elements.Add(_elements[(int)i]);
                }
            }
            else
            {
                for (long i = start; i > stop; i += step)
                {
                    sliced._elements.Add(_elements[(int)i]);
                }
            }

            return new SourceValue(sliced);
        }

        static int SliceArgOrDefault(SourceValue value, int defaultValue)
        {
            if (value.DataType == DataType.None)
            {
                return defaultValue;
            }

            // (CPython: _PyEval_SliceIndex) An int too large for a machine integer is not an
            // error in a slice. It stands for the nearest one there is, which is past either end
            // of any list.
            if (value.DataType == DataType.BigInt)
            {
                return PythonInt.Sign(ref value) < 0 ? int.MinValue : int.MaxValue;
            }

            if (value.DataType != DataType.Long)
            {
                throw new DataTypeException("slice indices must be integers or None");
            }

            return (int)value;
        }

        public override string ToRepresentation()
        {
            // FUTURE: once dicts/class instances exist, ToRepresentation below will grow branches for them.
            var sb = new StringBuilder();
            sb.Append('[');

            for (var i = 0; i < _elements.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                _elements[i].AppendRepresentation(sb);
            }

            sb.Append(']');
            return sb.ToString();
        }

        enum Method
        {
            Append,
            Clear,
            Insert,
            Pop,
            Remove,
            Reverse
        }
    }
}
