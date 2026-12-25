using System;
using System.Runtime.CompilerServices;
using Chow.SourceData;

namespace Chow.Interpreter.VM
{
    /// <summary>
    /// The <see cref="Processor"/>'s operand stack: a growable array of <see cref="SourceValue"/>
    /// whose push and pop are small enough to be inlined into the instruction loop. Popping or
    /// peeking while it is empty is an interpreter bug and raises
    /// <see cref="IndexOutOfRangeException"/>.
    /// </summary>
    sealed class ValueStack
    {
        // Stack<T>'s starting size and growth. A Processor is made for every run and every call from
        // the host, so a larger start is paid for by each of them.
        const int InitialCapacity = 4;
        const int GrowthFactor = 2;

        SourceValue[] _items = new SourceValue[InitialCapacity];
        int _count;

        /// <summary>The number of values on the stack.</summary>
        public int Count => _count;

        /// <summary>Puts <paramref name="value"/> on top of the stack.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Push(SourceValue value)
        {
            var items = _items;
            var count = _count;

            // Compared as unsigned so the one test also covers the bounds check on the store below.
            if ((uint)count < (uint)items.Length)
            {
                items[count] = value;
                _count = count + 1;
                return;
            }

            GrowAndPush(value);
        }

        /// <summary>Removes the value on top of the stack and returns it.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SourceValue Pop()
        {
            var top = _count - 1;
            ref var slot = ref _items[top];
            var value = slot;

            // Cleared so the stack doesn't keep an object alive after the script has let go of it.
            slot = default;
            _count = top;
            return value;
        }

        /// <summary>Returns the value on top of the stack and leaves it there.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SourceValue Peek()
        {
            return _items[_count - 1];
        }

        // Kept out of line so that Push stays small enough to inline.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void GrowAndPush(SourceValue value)
        {
            Array.Resize(ref _items, _items.Length * GrowthFactor);
            _items[_count] = value;
            _count++;
        }
    }
}
