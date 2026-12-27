using System;
using Chow.SourceData;

namespace Chow
{
    /// <summary>
    /// A module that Chow code can <c>import</c>. It is a scope, so its variables are set and read like
    /// those of any <see cref="ChowScope"/>, and scripts see them as the module's attributes.
    /// <para>
    /// Assign a module to a variable of a <see cref="ChowScope"/> or a <see cref="ChowPackage"/> to make
    /// it available under that name. Scripts don't see it until they import it. An <c>import</c> finds
    /// what was added to the outermost scope the importing module is in.
    /// </para>
    /// <para>
    /// The module's code runs once, the first time a script imports it, however many scripts do. They
    /// all share its variables, so as with a scope, only one run at a time may use it. To give scripts
    /// modules of their own, create one for each from the same <see cref="ChowProgram"/>.
    /// </para>
    /// </summary>
    public class ChowModule : ChowScope
    {
        /// <summary>Creates a module with no code, for the host to fill in.</summary>
        public ChowModule()
        {
            SourceModule.MakeModule(null);
        }

        /// <summary>Creates a module whose code runs the first time it is imported.</summary>
        /// <param name="program">The module's code.</param>
        /// <exception cref="ArgumentNullException"><paramref name="program"/> is <c>null</c>.</exception>
        public ChowModule(ChowProgram program)
        {
            if (program == null)
            {
                throw new ArgumentNullException(nameof(program));
            }

            SourceModule.MakeModule(program.BytecodeChunk);
        }

        // Wraps a module that already exists.
        private protected ChowModule(ChowObject module) : base(module)
        {
        }

        internal SourceScope SourceModule => (SourceScope)ApiConverter.Convert(this).ToObject();

        /// <summary>
        /// Converts a <see cref="ChowObject"/> holding a module to a <see cref="ChowModule"/>. The result
        /// is a <see cref="ChowPackage"/> if the module is a package.
        /// </summary>
        /// <exception cref="InvalidCastException"><paramref name="obj"/> isn't a module.</exception>
        public static implicit operator ChowModule(ChowObject obj)
        {
            if (obj is null)
            {
                return null;
            }

            var module = FindSourceModule(obj);

            if (module == null)
            {
                throw new InvalidCastException($"The value '{obj}' is not a module.");
            }

            return module.IsPackage ? new ChowPackage(obj) : new ChowModule(obj);
        }

        // Null if the value isn't a module.
        private protected static SourceScope FindSourceModule(ChowObject obj)
        {
            return ApiConverter.Convert(obj).ToObject() is SourceScope scope && scope.IsModule ? scope : null;
        }
    }
}
