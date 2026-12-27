using System;
using System.Collections.Generic;
using Chow.SourceData;

namespace Chow.Bytecode
{
    /// <summary>
    /// The local variables of one function and the number of the slot each is kept in during a call.
    /// Like the <see cref="BytecodeChunk"/> it belongs to, a table never changes, so every call of the
    /// function shares it. The values themselves are in each call's <see cref="Scope"/>.
    /// </summary>
    sealed class LocalSlotTable
    {
        /// <summary>
        /// The most locals a table can hold: a <see cref="Scope"/> records which slots have been
        /// assigned in the bits of one <see langword="ulong"/>. A function with more has no table, and
        /// its scopes keep their variables by name.
        /// </summary>
        public const int MaxSlots = 64;

        // Up to this many names, comparing them in turn costs no more than hashing the one looked for.
        const int MaxScannedNames = 8;

        readonly string[] _names;

        // Null when there are few enough names to scan.
        readonly Dictionary<string, int> _slotsByName;

        /// <summary>The number of slots a call needs.</summary>
        public int Count => _names.Length;

        /// <param name="names">
        /// The function's local names, each once and at most <see cref="MaxSlots"/> of them. A name's
        /// position is its slot.
        /// </param>
        public LocalSlotTable(List<string> names)
        {
            if (names.Count > MaxSlots)
            {
                throw new ArgumentOutOfRangeException(nameof(names), names.Count, null);
            }

            _names = names.ToArray();

            if (_names.Length <= MaxScannedNames)
            {
                return;
            }

            _slotsByName = new Dictionary<string, int>(_names.Length);

            for (var i = 0; i < _names.Length; i++)
            {
                _slotsByName.Add(_names[i], i);
            }
        }

        /// <summary>The name of the variable kept in <paramref name="slot"/>.</summary>
        public string GetName(int slot)
        {
            return _names[slot];
        }

        /// <summary>
        /// Finds the slot of the local called <paramref name="name"/>. Returns
        /// <see langword="false"/> when the function has no such local.
        /// </summary>
        public bool TryGetSlot(string name, out int slot)
        {
            if (_slotsByName != null)
            {
                return _slotsByName.TryGetValue(name, out slot);
            }

            for (var i = 0; i < _names.Length; i++)
            {
                if (_names[i] == name)
                {
                    slot = i;
                    return true;
                }
            }

            slot = -1;
            return false;
        }
    }
}
