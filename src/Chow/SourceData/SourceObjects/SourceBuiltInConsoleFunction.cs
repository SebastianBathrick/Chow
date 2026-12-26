namespace Chow.SourceData
{
    /// <summary>
    /// Base of the built-in functions that act on a <see cref="ChowConsole"/>: <c>print</c>,
    /// <c>input</c> and <c>clear</c>.
    /// </summary>
    /// <remarks>
    /// Like every built-in, one instance serves every scope and thread, so it holds no console of
    /// its own. The VM passes the console of the run making the call, which is how everything a
    /// run prints reaches that run's console and no other, as text written to Python's
    /// <c>sys.stdout</c> does. When that console is one the host wrote, the VM also brackets the
    /// call as it does a host delegate's (<c>CallStack.EnterHostCall</c>), because the host's
    /// code may call back into Chow.
    /// </remarks>
    abstract class SourceBuiltInConsoleFunction : SourceBuiltInFunction
    {
        /// <param name="signature">
        /// The function's name and argument counts. It is marked as using the console here, which
        /// is what makes the VM call this function with one.
        /// </param>
        protected SourceBuiltInConsoleFunction(BuiltInSignature signature)
        {
            Signature = signature.ForConsoleFunction();
        }

        public sealed override BuiltInSignature Signature { get; }

        /// <summary>
        /// Runs the built-in against <paramref name="console"/>, for a caller that has already
        /// checked the argument count against <see cref="Signature"/>, as the VM has.
        /// </summary>
        /// <param name="console">The console of the run making the call.</param>
        /// <param name="args">The arguments of the call. Never null.</param>
        public SourceValue CallChecked(ChowConsole console, SourceValue[] args)
        {
            return Invoke(console, args);
        }

        // Reached when the host calls the built-in itself (ChowObject.CallSelf), which goes through
        // no call stack. No run is making the call, so there is no run's console to use.
        protected sealed override SourceValue Invoke(SourceValue[] args)
        {
            return Invoke(ChowConsole.Default, args);
        }

        /// <summary>
        /// Runs the built-in against <paramref name="console"/>. <paramref name="args"/> is never
        /// null, and its length is already within the limits of the signature.
        /// </summary>
        protected abstract SourceValue Invoke(ChowConsole console, SourceValue[] args);
    }
}
