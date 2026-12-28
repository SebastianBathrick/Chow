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

        const string IndexTypeErrorFormat = "list indices must be integers or slices, not {0}";
        const string IntegerArgErrorFormat = "'{0}' object cannot be interpreted as an integer";
        const string IndexRangeError = "list index out of range";
        const string AssignmentIndexRangeError = "list assignment index out of range";
        const string PopIndexRangeError = "pop index out of range";
        const string PopFromEmptyError = "pop from empty list";
        const string SliceIndexTypeError = "slice indices must be integers or None or have an __index__ method";
        const string SliceStepError = "slice step cannot be zero";

        // What list.pop() takes when it is given no index: the last element.
        const long LastElementIndex = -1L;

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
                    return _elements[FindPosition(key.ToLong(), IndexRangeError)];
                case DataType.Slice:
                {
                    var slice = (SourceSlice)key.ToISourceObject();
                    return GetSlice(slice.Start, slice.Stop, slice.Step);
                }
                default:
                    return _elements[FindPosition(ToIndex(key), IndexRangeError)];
            }

        }

        public override void SetItem(SourceValue key, SourceValue value)
        {
            var index = key.DataType == DataType.Long ? key.ToLong() : ToIndex(key);
            _elements[FindPosition(index, AssignmentIndexRangeError)] = value;
        }

        // (CPython: PyNumber_AsSsize_t) The index that a subscript other than a 64-bit int
        // stands for. Only a bool has one: it is an int in Python, so a[True] is a[1].
        static long ToIndex(SourceValue key)
        {
            if (key.DataType == DataType.Bool)
            {
                return key.ToLong();
            }

            throw InvalidIndex(key);
        }

        // (CPython: the Py_ssize_t argument converter) The same for the index given to insert
        // or pop, which words its errors differently.
        static long ToIndexArgument(SourceValue arg)
        {
            if (arg.DataType == DataType.Long || arg.DataType == DataType.Bool)
            {
                return arg.ToLong();
            }

            throw InvalidIndexArgument(arg);
        }

        // The error for an index that isn't a bool or an int that fits in 64 bits.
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

        // The error for a method's index argument that isn't a bool or an int that fits in 64
        // bits.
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
                return _elements[FindPosition(index, IndexRangeError)];
            }
            set
            {
                _elements[FindPosition(index, AssignmentIndexRangeError)] = value;
            }
        }

        // (CPython: list_subscript, list_ass_subscript) Where an index points: counted from the
        // front, or from the back when it is negative. Worked out in 64 bits. An index that
        // doesn't fit in 32 bits is still an index, and is out of range, where a cast to int
        // would keep its low bits and find an element.
        int FindPosition(long index, string rangeError)
        {
            var position = index < 0L ? index + _elements.Count : index;

            if (position < 0L || position >= _elements.Count)
            {
                throw new IndexException(rangeError);
            }

            return (int)position;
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

        // (CPython: ins1) An index past either end of the list means that end.
        SourceValue Insert(SourceValue[] args)
        {
            var index = ToIndexArgument(args[0]);

            if (index < 0L)
            {
                index = Math.Max(0L, index + _elements.Count);
            }
            else if (index > _elements.Count)
            {
                index = _elements.Count;
            }

            _elements.Insert((int)index, args[1]);
            return SourceValue.None;
        }

        // (CPython: list_pop_impl)
        SourceValue Pop(SourceValue[] args)
        {
            // Read before the list is looked at, as CPython converts arguments before it runs
            // the method: [].pop('a') is a TypeError, not an IndexError.
            var index = args.Length == 1 ? ToIndexArgument(args[0]) : LastElementIndex;

            if (_elements.Count == 0)
            {
                throw new IndexException(PopFromEmptyError);
            }

            var position = FindPosition(index, PopIndexRangeError);
            var value = _elements[position];
            _elements.RemoveAt(position);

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
        /// (CPython: <c>list_extend</c>) Adds every value of an iterable to the end, as
        /// <c>list += iterable</c> does.
        /// </summary>
        public void ExtendWith(SourceValue iterable)
        {
            if (iterable.DataType == DataType.List)
            {
                // Safe for the list itself, which is doubled.
                _elements.AddRange(((SourceList)iterable.ToObject())._elements);
                return;
            }

            var iterator = IteratorFactory.GetIterator(iterable);

            while (iterator.TryMoveNext(out var current))
            {
                _elements.Add(current);
            }
        }

        /// <summary>
        /// (CPython: <c>list_inplace_repeat</c>) Repeats the list's values <paramref name="n"/> times,
        /// as <c>list *= n</c> does. The list is emptied when that is zero or less.
        /// </summary>
        public void RepeatInPlace(int n)
        {
            if (n <= 0)
            {
                _elements.Clear();
                return;
            }

            var count = _elements.Count;

            try
            {
                // Sized up front, so a list too large to allocate is left as it was.
                _elements.Capacity = Math.Max(_elements.Capacity, count * n);
            }
            catch (OutOfMemoryException)
            {
                throw new MemoryException();
            }

            for (var i = count; i < count * n; i++)
            {
                _elements.Add(_elements[i - count]);
            }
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
                throw new ValueException(SliceStepError);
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

            if (value.DataType != DataType.Long && value.DataType != DataType.Bool)
            {
                throw new DataTypeException(SliceIndexTypeError);
            }

            // A 64-bit int past 32 bits is past either end of any list as well, so it is
            // clamped like the bigger ones. A cast would keep its low bits.
            var index = value.ToLong();

            if (index > int.MaxValue)
            {
                return int.MaxValue;
            }

            return index < int.MinValue ? int.MinValue : (int)index;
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
