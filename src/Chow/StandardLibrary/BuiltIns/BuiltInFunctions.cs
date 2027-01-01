using System.Collections.Generic;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>
    /// The built-in functions and types every scope shares. A name that no scope binds is looked up
    /// here, unless the scope's runs exclude the built-ins, so a scope only holds its own variables.
    /// </summary>
    static class BuiltInFunctions
    {
        // One instance of each built-in: a function (a SourceBuiltInFunction) or a type (a
        // SourceBuiltInType). Every scope and every thread shares these instances, so a built-in
        // holds no state of its own.
        static readonly SourceObject[] BuiltIns =
        {
            new BuiltInPrint(),
            new BuiltInInput(),
            new BuiltInClear(),
            new BuiltInFloat(),
            new BuiltInStr(),
            new BuiltInInt(),
            new BuiltInBool(),
            new BuiltInList(),
            new BuiltInDict(),
            new BuiltInLen(),
            new BuiltInAbs(),
            new BuiltInRound(),
            new BuiltInMin(),
            new BuiltInMax(),
            new BuiltInRange(),
            new BuiltInIter(),
            new BuiltInNext(),
            new BuiltInReversed(),
            new BuiltInSet(),
            new BuiltInFrozenSet(),
            new BuiltInType()
        };

        // The same built-ins as names, values and the index of each name, worked out once. Never
        // written to again, so any number of threads can read them. The compiler puts an index into
        // the instruction that reads a built-in, which spares the VM a lookup by name.
        static readonly string[] Names = CreateNames();
        static readonly SourceValue[] Values = CreateValues();
        static readonly Dictionary<string, int> Indexes = CreateIndexes();

        /// <summary>Every built-in, once each.</summary>
        public static IReadOnlyList<SourceObject> All => BuiltIns;

        /// <summary>Looks up the built-in called <paramref name="name"/>.</summary>
        /// <returns>False if there is no built-in of that name.</returns>
        public static bool TryGetValue(string name, out SourceValue value)
        {
            if (Indexes.TryGetValue(name, out var index))
            {
                value = Values[index];
                return true;
            }

            value = SourceValue.None;
            return false;
        }

        /// <summary>
        /// Looks up the index of the built-in called <paramref name="name"/>, for
        /// <see cref="GetName"/> and <see cref="GetValue"/>. It stays the same while the process runs.
        /// </summary>
        /// <returns>False if there is no built-in of that name.</returns>
        public static bool TryGetIndex(string name, out int index)
        {
            return Indexes.TryGetValue(name, out index);
        }

        /// <summary>The name of the built-in at <paramref name="index"/>.</summary>
        public static string GetName(int index)
        {
            return Names[index];
        }

        /// <summary>The name a program reads <paramref name="builtIn"/> by.</summary>
        public static string NameOf(SourceObject builtIn)
        {
            return builtIn is SourceType type ? type.Name : ((SourceBuiltIn)builtIn).Signature.Name;
        }

        /// <summary>The built-in at <paramref name="index"/>, as a value.</summary>
        public static ref readonly SourceValue GetValue(int index)
        {
            return ref Values[index];
        }

        static string[] CreateNames()
        {
            var names = new string[BuiltIns.Length];

            for (var i = 0; i < names.Length; i++)
            {
                names[i] = NameOf(BuiltIns[i]);
            }

            return names;
        }

        static SourceValue[] CreateValues()
        {
            var values = new SourceValue[BuiltIns.Length];

            for (var i = 0; i < values.Length; i++)
            {
                values[i] = new SourceValue(BuiltIns[i]);
            }

            return values;
        }

        static Dictionary<string, int> CreateIndexes()
        {
            var indexes = new Dictionary<string, int>(BuiltIns.Length);

            for (var i = 0; i < BuiltIns.Length; i++)
            {
                indexes.Add(Names[i], i);
            }

            return indexes;
        }
    }
}
