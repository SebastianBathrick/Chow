using System;
using System.Text;

namespace Chow.Unity.Internal
{
    /// <summary>
    /// Turns the names of C# members into the names Chow scripts use for them.
    /// </summary>
    static class ChowNames
    {
        const string UnityFieldPrefix = "m_";

        /// <summary>
        /// Whether <paramref name="name"/> can be written as a name in Chow source: letters, digits
        /// and underscores, not starting with a digit.
        /// </summary>
        public static bool IsIdentifier(string name)
        {
            if (string.IsNullOrEmpty(name) || IsDigit(name[0]))
            {
                return false;
            }

            foreach (var c in name)
            {
                if (!IsLetter(c) && !IsDigit(c) && c != '_')
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// The Python-style name for a C# member: <c>isOpen</c>, <c>IsOpen</c>, <c>_isOpen</c> and
        /// <c>m_IsOpen</c> all become <c>is_open</c>. A run of capitals stays one word, so
        /// <c>OnGUI</c> becomes <c>on_gui</c>, and a number stays with the word before it, so
        /// <c>Vector3Int</c> becomes <c>vector3_int</c>.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="memberName"/> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="memberName"/> is nothing but a prefix, so no name is left.
        /// </exception>
        public static string FromMember(string memberName)
        {
            if (memberName == null)
            {
                throw new ArgumentNullException(nameof(memberName));
            }

            var start = memberName.StartsWith(UnityFieldPrefix, StringComparison.Ordinal)
                ? UnityFieldPrefix.Length
                : 0;

            while (start < memberName.Length && memberName[start] == '_')
            {
                start++;
            }

            if (start == memberName.Length)
            {
                throw new ArgumentException(
                    $"'{memberName}' leaves no name once its prefix is removed.",
                    nameof(memberName));
            }

            var chowName = new StringBuilder(memberName.Length + 4);

            for (var i = start; i < memberName.Length; i++)
            {
                if (i > start && StartsWord(memberName, i))
                {
                    chowName.Append('_');
                }

                chowName.Append(char.ToLowerInvariant(memberName[i]));
            }

            return chowName.ToString();
        }

        static bool StartsWord(string name, int index)
        {
            if (!char.IsUpper(name[index]))
            {
                return false;
            }

            var previous = name[index - 1];

            if (char.IsLower(previous))
            {
                return true;
            }

            // A run of capitals or a number ends where a capitalised word begins, as in HTTPServer
            // and Vector3Int.
            var isBeforeLower = index + 1 < name.Length && char.IsLower(name[index + 1]);

            return isBeforeLower && (char.IsUpper(previous) || char.IsDigit(previous));
        }

        // Chow's own lexer accepts only these in a name.
        static bool IsLetter(char c)
        {
            return c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z';
        }

        static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }
    }
}
