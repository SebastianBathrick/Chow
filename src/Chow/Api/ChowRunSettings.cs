using System;

namespace Chow
{
    /// <summary>
    /// Settings for a <see cref="ChowEngine"/> <c>Run</c> call. The default value
    /// (<c>default(ChowRunSettings)</c> or <c>new ChowRunSettings()</c>) includes the built-in
    /// functions, limits recursion to <see cref="DefaultMaxRecursionDepth"/> and uses
    /// <see cref="ChowConsole.Default"/>. Use the <c>With</c> methods to change a setting.
    /// <para>
    /// A scope's first run decides whether it has the built-in functions, and later runs on the
    /// same scope must make the same choice. The recursion limit and the console can change between
    /// runs, and calls the host makes into the scope's functions use those of its most recent run.
    /// </para>
    /// </summary>
    public readonly struct ChowRunSettings
    {
        /// <summary>The recursion limit used when none is set, matching CPython's default.</summary>
        public const int DefaultMaxRecursionDepth = 1000;

        /// <summary>The <see cref="MaxRecursionDepth"/> value that disables the recursion limit.</summary>
        public const int NoRecursionLimit = 0;

        // Null until set, so default(ChowRunSettings) means DefaultMaxRecursionDepth while an
        // explicit 0 means no limit.
        readonly int? _maxRecursionDepth;

        // Null until set, so default(ChowRunSettings) means ChowConsole.Default.
        readonly ChowConsole _console;

        /// <summary>
        /// Whether the scope goes without the built-in functions. <see langword="false"/> by default, so
        /// they are available. To allow only some of them, exclude them all and assign the ones to
        /// allow to the scope: <c>scope["len"] = ChowEngine.Run("len")</c>.
        /// </summary>
        public bool ExcludeBuiltIns { get; }

        /// <summary>
        /// The maximum number of nested Chow function calls before a <c>RecursionError</c> is
        /// raised, or <see cref="NoRecursionLimit"/> for no limit. Defaults to
        /// <see cref="DefaultMaxRecursionDepth"/>.
        /// </summary>
        public int MaxRecursionDepth => _maxRecursionDepth ?? DefaultMaxRecursionDepth;

        /// <summary>
        /// The console that <c>print</c>, <c>input</c> and <c>clear</c> use during the run,
        /// whichever scope the code calling them was defined in. Defaults to
        /// <see cref="ChowConsole.Default"/>, the console of the host's process.
        /// </summary>
        public ChowConsole Console => _console ?? ChowConsole.Default;

        ChowRunSettings(int? maxRecursionDepth, bool excludeBuiltIns, ChowConsole console)
        {
            _maxRecursionDepth = maxRecursionDepth;
            ExcludeBuiltIns = excludeBuiltIns;
            _console = console;
        }

        /// <summary>Returns a copy of these settings with a different recursion limit.</summary>
        /// <param name="maxRecursionDepth">The maximum number of nested Chow function calls, or
        /// <see cref="NoRecursionLimit"/> for no limit.</param>
        /// <returns>The new settings.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxRecursionDepth"/> is
        /// negative.</exception>
        public ChowRunSettings WithMaxRecursionDepth(int maxRecursionDepth)
        {
            if (maxRecursionDepth < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxRecursionDepth), maxRecursionDepth, "The recursion limit cannot be negative.");
            }

            return new ChowRunSettings(maxRecursionDepth, ExcludeBuiltIns, _console);
        }

        /// <summary>Returns a copy of these settings that includes or excludes the built-in functions.</summary>
        /// <param name="excludeBuiltIns">Whether the scope goes without the built-in functions.</param>
        /// <returns>The new settings.</returns>
        public ChowRunSettings WithExcludeBuiltIns(bool excludeBuiltIns = true)
        {
            return new ChowRunSettings(_maxRecursionDepth, excludeBuiltIns, _console);
        }

        /// <summary>
        /// Returns a copy of these settings that sends <c>print</c>, <c>input</c> and <c>clear</c>
        /// to <paramref name="console"/> instead of the console of the host's process.
        /// </summary>
        /// <param name="console">
        /// The console to use, such as <see cref="ChowConsole.Null"/> to discard output, one made
        /// by <see cref="ChowConsole.Create"/>, or the host's own subclass of
        /// <see cref="ChowConsole"/>.
        /// </param>
        /// <returns>The new settings.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="console"/> is null.</exception>
        public ChowRunSettings WithConsole(ChowConsole console)
        {
            if (console == null)
            {
                throw new ArgumentNullException(nameof(console));
            }

            return new ChowRunSettings(_maxRecursionDepth, ExcludeBuiltIns, console);
        }
    }
}
