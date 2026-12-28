namespace Chow.Unity.Internal
{
    /// <summary>
    /// Finds a Chow class from the name a developer wrote for it: <c>Name</c>, <c>module.Name</c> or
    /// <c>package.module.Name</c>.
    /// </summary>
    static class ClassPath
    {
        const char Separator = '.';

        /// <summary>
        /// Splits <paramref name="path"/> into its names. Spaces around the whole path are ignored.
        /// </summary>
        /// <param name="path">The path to split.</param>
        /// <param name="names">The names in order, ending with the class, or <c>null</c>.</param>
        /// <param name="error">What is wrong with the path, or <c>null</c>.</param>
        /// <returns>Whether every part of the path is a name Chow accepts.</returns>
        public static bool TryParse(string path, out string[] names, out string error)
        {
            names = null;
            error = null;

            if (string.IsNullOrWhiteSpace(path))
            {
                error = "No class name was given.";
                return false;
            }

            var parts = path.Trim().Split(Separator);

            foreach (var part in parts)
            {
                if (!ChowNames.IsIdentifier(part))
                {
                    error = $"'{path}' is not a class name. Write it as Name, module.Name or " +
                        "package.module.Name.";
                    return false;
                }
            }

            names = parts;
            return true;
        }

        /// <summary>
        /// Looks the class up in <paramref name="scope"/>. Nothing is run: a module that no script has
        /// imported yet has no classes to find, because its code runs on its first import.
        /// </summary>
        /// <param name="scope">The scope to start from.</param>
        /// <param name="path">The class's name, with the modules it is in before it.</param>
        /// <param name="chowClass">The class, or the Chow <c>None</c> object.</param>
        /// <param name="error">Why the class wasn't found, or <c>null</c>.</param>
        /// <returns>Whether the path led to a class.</returns>
        public static bool TryFind(ChowScope scope, string path, out ChowObject chowClass, out string error)
        {
            chowClass = ChowObject.None;

            if (!TryParse(path, out var names, out error))
            {
                return false;
            }

            var holder = scope;
            var value = ChowObject.None;

            for (var i = 0; i < names.Length; i++)
            {
                if (!holder.TryGetValue(names[i], out value))
                {
                    error = i == 0
                        ? $"There is no '{names[i]}' in the scope."
                        : $"'{Join(names, i)}' has no '{names[i]}'. A module's classes exist only " +
                          "once a script has imported it.";
                    return false;
                }

                if (i == names.Length - 1)
                {
                    break;
                }

                if (!value.IsScope)
                {
                    error = $"'{Join(names, i + 1)}' is not a module, so it can't hold '{names[i + 1]}'.";
                    return false;
                }

                holder = value;
            }

            if (!value.IsClass)
            {
                error = $"'{Join(names, names.Length)}' is not a class.";
                return false;
            }

            chowClass = value;
            return true;
        }

        static string Join(string[] names, int count)
        {
            return string.Join(Separator.ToString(), names, 0, count);
        }
    }
}
