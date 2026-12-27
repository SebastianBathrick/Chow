using System;

namespace Chow
{
    /// <summary>
    /// A module that can hold other modules, and packages: a module with a <c>__path__</c>. A module
    /// assigned to one of its variables is imported as <c>package.module</c>, and becomes an attribute
    /// of the package once a script has imported it.
    /// <para>
    /// The package's own code, if it has any, runs before the first import of anything in it, like the
    /// <c>__init__.py</c> of a Python package. <see cref="ChowEngine.Run(ChowModule, ChowRunSettings)"/>
    /// runs a package as a program.
    /// </para>
    /// </summary>
    public sealed class ChowPackage : ChowModule
    {
        /// <summary>Creates a package with no code of its own.</summary>
        /// <param name="name">
        /// The name the package is imported by, which its own modules use to import each other. Assigning
        /// the package under another name renames it.
        /// </param>
        /// <exception cref="ArgumentException"><paramref name="name"/> is null or empty, or has a '.' in
        /// it.</exception>
        public ChowPackage(string name)
        {
            SourceModule.MakePackage(name);
        }

        /// <summary>
        /// Creates a package whose own code runs the first time it, or a module in it, is imported.
        /// </summary>
        /// <param name="name">
        /// The name the package is imported by, which its own modules use to import each other. Assigning
        /// the package under another name renames it.
        /// </param>
        /// <param name="program">The package's own code.</param>
        /// <exception cref="ArgumentException"><paramref name="name"/> is null or empty, or has a '.' in
        /// it.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="program"/> is <c>null</c>.</exception>
        public ChowPackage(string name, ChowProgram program) : base(program)
        {
            SourceModule.MakePackage(name);
        }

        // Wraps a package that already exists.
        internal ChowPackage(ChowObject package) : base(package)
        {
        }

        /// <summary>
        /// Converts a <see cref="ChowObject"/> holding a package to a <see cref="ChowPackage"/>.
        /// </summary>
        /// <exception cref="InvalidCastException"><paramref name="obj"/> isn't a package.</exception>
        public static implicit operator ChowPackage(ChowObject obj)
        {
            if (obj is null)
            {
                return null;
            }

            var module = FindSourceModule(obj);

            return module != null && module.IsPackage
                ? new ChowPackage(obj)
                : throw new InvalidCastException($"The value '{obj}' is not a package.");
        }
    }
}
