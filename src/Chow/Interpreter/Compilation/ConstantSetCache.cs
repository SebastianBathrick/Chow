using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Chow.SourceData;

namespace Chow.Interpreter.Compilation
{
    /// <summary>
    /// The frozenset constants of one compilation, built the way CPython 3.11's compiler builds them and
    /// shared across the module and its functions as CPython's constant cache (<c>c_const_cache</c>) is:
    /// two literals with the same constant elements reuse one frozenset.
    /// <para>
    /// A frozenset is built once more when one of its strings was already interned as another object,
    /// so this also follows which strings CPython has interned by the time it finishes each piece of
    /// code: the module, a function or a class body.
    /// </para>
    /// </summary>
    sealed class ConstantSetCache
    {
        // The single characters CPython 3.11 has already interned at startup as objects other than its
        // cached one-character strings (they come from its deep-frozen standard-library modules).
        // Interning a literal of one of these swaps the object; interning any other character doesn't.
        const string StartupInternedCharacters = "abcdefhijklmnopqrstvwxyBCLST_";

        readonly Dictionary<string, Entry> _sets = new Dictionary<string, Entry>(StringComparer.Ordinal);
        readonly HashSet<string> _programNames;
        readonly HashSet<string> _privateNames;
        readonly HashSet<string> _constantNames;

        // For a name in _constantNames, once the program holds a constant of that text: true if the
        // first such constant is the name itself, false if it is a string literal. CPython keeps one
        // object for equal constants (c_const_cache), and the name's own object is the interned one.
        Dictionary<string, bool> _isFirstConstantTheName;

        // For a private name, once CPython would have interned it: true if a name was interned first,
        // false if a string constant was. Interning a constant swaps its object only in the first case.
        Dictionary<string, bool> _isPrivateNameInternedAsName;

        sealed class Entry
        {
            // (CPython: c_const_cache) The frozenset as the compiler keeps it, before the strings of
            // the code that holds it are interned.
            public SourceSet Merged;

            // The constant that code ends up with. Null while that depends on a private name that
            // CPython has not interned yet.
            public SourceSet Constant;
        }

        enum Interned
        {
            No,
            Yes,
            NotYetKnown
        }

        /// <param name="programNames">Every identifier in the program, which CPython interns while parsing.</param>
        /// <param name="privateNames">The names made by mangling, or <see langword="null"/>.</param>
        /// <param name="constantNames">
        /// The names CPython's compiler also stores as constants, or <see langword="null"/>.
        /// </param>
        public ConstantSetCache(
            HashSet<string> programNames, HashSet<string> privateNames, HashSet<string> constantNames)
        {
            _programNames = programNames;
            _privateNames = privateNames;
            _constantNames = constantNames;
        }

        /// <summary>True when the program has names that only mangling made.</summary>
        public bool HasPrivateNames => _privateNames != null;

        /// <summary>True when the program has names that are also constants.</summary>
        public bool HasConstantNames => _constantNames != null;

        /// <summary>
        /// The frozenset constant for a set display whose elements fold to <paramref name="elements"/>.
        /// Returns <see langword="false"/> while its order depends on a private name that CPython has
        /// not interned yet. Then <paramref name="constant"/> only stands in for the constant, which
        /// <see cref="GetFinished"/> gives for <paramref name="key"/> once the code that holds the
        /// display has been through <see cref="InternCodeStrings"/>.
        /// </summary>
        public bool TryGetOrBuild(List<SourceValue> elements, out SourceSet constant, out string key)
        {
            // PyFrozenSet_New on the folded elements, in source order.
            var built = new SourceSet(isFrozen: true);

            foreach (var element in elements)
            {
                built.Add(element);
            }

            key = ConstantKey(built);

            if (!_sets.TryGetValue(key, out var entry))
            {
                // merge_consts_recursive rebuilds the frozenset from its own iteration order.
                entry = new Entry { Merged = Rebuild(built) };
                _sets[key] = entry;
            }

            return TryFinish(entry, out constant);
        }

        /// <summary>The constant for a display that <see cref="TryGetOrBuild"/> could not finish.</summary>
        public SourceSet GetFinished(string key)
        {
            if (!TryFinish(_sets[key], out var constant))
            {
                throw new InvalidOperationException("The code that holds the set has not been interned.");
            }

            return constant;
        }

        // intern_string_constants rebuilds the frozenset if interning an element swapped in a different
        // string object, which happens when an equal string was already interned as another object.
        bool TryFinish(Entry entry, out SourceSet constant)
        {
            if (entry.Constant == null)
            {
                var interned = FindInternedString(entry.Merged);

                if (interned == Interned.NotYetKnown)
                {
                    constant = entry.Merged;
                    return false;
                }

                entry.Constant = interned == Interned.Yes ? Rebuild(entry.Merged) : entry.Merged;
                entry.Constant.PrecomputeHash();
            }

            constant = entry.Constant;
            return true;
        }

        /// <summary>
        /// (CPython: merge_consts_recursive) Notes a string constant in the code being compiled, which
        /// is the one object CPython keeps for every later constant of the same text.
        /// </summary>
        public void AddStringConstant(string text)
        {
            if (_constantNames != null && _constantNames.Contains(text))
            {
                AddFirstConstant(text, isTheName: false);
            }
        }

        /// <summary>
        /// Notes a name that CPython's compiler stores as a constant: a class's name, or a name that a
        /// <c>from</c> statement imports. The constant is the name's own object, which the parser
        /// interned, so a later string literal of the same text is that object too and is never
        /// swapped for another.
        /// </summary>
        public void AddNameConstant(string name)
        {
            AddFirstConstant(name, isTheName: true);
        }

        void AddFirstConstant(string text, bool isTheName)
        {
            if (_isFirstConstantTheName == null)
            {
                _isFirstConstantTheName = new Dictionary<string, bool>(StringComparer.Ordinal);
            }

            if (!_isFirstConstantTheName.ContainsKey(text))
            {
                _isFirstConstantTheName.Add(text, isTheName);
            }
        }

        /// <summary>
        /// True for a name that only mangling made. One that the source also spells out was interned
        /// by the parser, like any other name.
        /// </summary>
        public bool IsPrivateName(string text)
        {
            return _privateNames != null && _privateNames.Contains(text) && !_programNames.Contains(text);
        }

        /// <summary>
        /// (CPython: _PyCode_New) Interns the private names of a piece of code that has been compiled,
        /// in CPython's order: the names it refers to by name, then its string constants, then its
        /// variables. Each argument is <see langword="null"/> when the code has none.
        /// </summary>
        public void InternCodeStrings(HashSet<string> names, HashSet<string> constants, HashSet<string> variables)
        {
            InternPrivateNames(names, asName: true);
            InternPrivateNames(constants, asName: false);
            InternPrivateNames(variables, asName: true);
        }

        void InternPrivateNames(HashSet<string> texts, bool asName)
        {
            if (texts == null)
            {
                return;
            }

            if (_isPrivateNameInternedAsName == null)
            {
                _isPrivateNameInternedAsName = new Dictionary<string, bool>(StringComparer.Ordinal);
            }

            foreach (var text in texts)
            {
                if (!_isPrivateNameInternedAsName.ContainsKey(text))
                {
                    _isPrivateNameInternedAsName.Add(text, asName);
                }
            }
        }

        static SourceSet Rebuild(SourceSet set)
        {
            var rebuilt = new SourceSet(isFrozen: true);
            var iterator = set.GetIterator();

            while (iterator.TryMoveNext(out var element))
            {
                rebuilt.Add(element);
            }

            return rebuilt;
        }

        // _PyCode_ConstantKey: equal sets of constant keys share a constant. Keys tell True from 1 and
        // -0.0 from 0.0, so those never share even though the sets compare equal.
        static string ConstantKey(SourceSet set)
        {
            var keys = new List<string>(set.Length);
            var iterator = set.GetIterator();

            while (iterator.TryMoveNext(out var element))
            {
                keys.Add(ElementKey(element));
            }

            keys.Sort(StringComparer.Ordinal);

            var sb = new StringBuilder();

            foreach (var key in keys)
            {
                sb.Append(key.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(key);
            }

            return sb.ToString();
        }

        static string ElementKey(SourceValue element)
        {
            switch (element.DataType)
            {
                case DataType.None:
                    return "n";
                case DataType.Bool:
                    return element.ToBool() ? "b1" : "b0";
                case DataType.Long:
                    return "i" + element.ToLong().ToString(CultureInfo.InvariantCulture);
                case DataType.BigInt:
                    // Not SourceValue.ToString, which refuses an int of more than 4300 digits as
                    // str() does. A folded constant can be one, and this is only a key.
                    return "i" + element.ToBigInteger().ToString(CultureInfo.InvariantCulture);
                case DataType.Double:
                    return "f" + BitConverter.DoubleToInt64Bits(element.ToDouble()).ToString(CultureInfo.InvariantCulture);
                case DataType.Str:
                    return "s" + element;
                default:
                    throw new InvalidOperationException($"{element.DataType} is not a constant type.");
            }
        }

        // Whether the set holds a string that was already interned as another object. One such string
        // settles it, whatever is not yet known about the others.
        Interned FindInternedString(SourceSet set)
        {
            var result = Interned.No;
            var iterator = set.GetIterator();

            while (iterator.TryMoveNext(out var element))
            {
                if (element.DataType != DataType.Str)
                {
                    continue;
                }

                var interned = FindInterned((string)element.ToObject());

                if (interned == Interned.Yes)
                {
                    return Interned.Yes;
                }

                if (interned == Interned.NotYetKnown)
                {
                    result = Interned.NotYetKnown;
                }
            }

            return result;
        }

        // Only strings CPython would intern here can swap. Of those, the ones already interned are the
        // program's identifiers, which its parser interned, private names that compiled code uses, and
        // the strings interned at startup. Only startup's single characters are modeled; its other
        // names (such as 'name' or 'key') aren't.
        Interned FindInterned(string text)
        {
            if (!IsNameCharacters(text))
            {
                return Interned.No;
            }

            // A one-character identifier is the same cached object as the literal, so it never swaps.
            if (text.Length == 1)
            {
                return StartupInternedCharacters.IndexOf(text[0]) >= 0 ? Interned.Yes : Interned.No;
            }

            if (_programNames.Contains(text))
            {
                // The literal is the name's own object when a constant of that name came before it.
                return _isFirstConstantTheName != null
                    && _isFirstConstantTheName.TryGetValue(text, out var isTheName)
                    && isTheName
                        ? Interned.No
                        : Interned.Yes;
            }

            if (_privateNames == null || !_privateNames.Contains(text))
            {
                return Interned.No;
            }

            if (_isPrivateNameInternedAsName == null
                || !_isPrivateNameInternedAsName.TryGetValue(text, out var isInternedAsName))
            {
                return Interned.NotYetKnown;
            }

            return isInternedAsName ? Interned.Yes : Interned.No;
        }

        // all_name_chars: ASCII letters, digits, and underscores. The empty string also passes it in
        // CPython, but it's a singleton that is already the interned object, so it never swaps.
        static bool IsNameCharacters(string text)
        {
            if (text.Length == 0)
            {
                return false;
            }

            foreach (var c in text)
            {
                var isAsciiLetterOrDigit = c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9';

                if (!isAsciiLetterOrDigit && c != '_')
                {
                    return false;
                }
            }

            return true;
        }
    }
}
