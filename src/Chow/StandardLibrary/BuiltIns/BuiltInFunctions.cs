using System.Collections.Generic;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>
    /// The built-in functions and types a scope starts with, unless its first run excludes them.
    /// </summary>
    static class BuiltInFunctions
    {
        // One instance of each built-in. Every scope and every thread shares these instances, so a
        // built-in holds no state of its own.
        static readonly SourceBuiltIn[] BuiltIns =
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
            new BuiltInFrozenSet()
        };

        // The same built-ins as the name and the value AssignTo stores, worked out once: a host
        // that gives every script its own scope runs AssignTo for each one.
        static readonly string[] Names = CreateNames();
        static readonly SourceValue[] Values = CreateValues();

        /// <summary>The built-ins, in the order <see cref="AssignTo"/> assigns them.</summary>
        public static IReadOnlyList<SourceBuiltIn> All => BuiltIns;

        /// <summary>
        /// Assigns each built-in to the variable its signature names, as a scope's first run does.
        /// </summary>
        public static void AssignTo(Scope scope)
        {
            for (var i = 0; i < Values.Length; i++)
            {
                var value = Values[i];
                scope.AssignVariableValue(Names[i], ref value);
            }
        }

        static string[] CreateNames()
        {
            var names = new string[BuiltIns.Length];

            for (var i = 0; i < names.Length; i++)
            {
                names[i] = BuiltIns[i].Signature.Name;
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
    }
}
