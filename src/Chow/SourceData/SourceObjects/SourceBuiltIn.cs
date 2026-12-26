using System;

namespace Chow.SourceData
{
    /// <summary>
    /// Base of the callables Chow itself provides: built-in functions, built-in types, and the
    /// methods of built-in types.
    /// </summary>
    /// <remarks>
    /// The VM calls a built-in directly, without the bracket it puts around a host delegate
    /// (<c>CallStack.EnterHostCall</c> and <c>ExitHostCall</c>), because no built-in runs Chow
    /// code. One that ever does, such as a <c>key</c> function passed to <c>min</c>, has to be
    /// called inside that bracket so the recursion limit keeps counting.
    /// </remarks>
    abstract class SourceBuiltIn : SourceObject
    {
        public override DataType Type => DataType.BuiltIn;

        /// <summary>The built-in's name and the argument counts it accepts.</summary>
        public abstract BuiltInSignature Signature { get; }

        /// <summary>
        /// (Python: <c>__call__</c>) Checks the argument count, then runs the built-in. A null
        /// <paramref name="args"/> is a call with no arguments.
        /// </summary>
        public sealed override SourceValue Call(params SourceValue[] args)
        {
            args = args ?? Array.Empty<SourceValue>();
            Signature.ThrowIfArityMismatch(args.Length);

            return Invoke(args);
        }

        public sealed override SourceValue Call(SourceValue arg1, SourceValue arg2, params SourceValue[] args)
        {
            var extraCount = args?.Length ?? 0;
            var allArgs = new SourceValue[extraCount + 2];
            allArgs[0] = arg1;
            allArgs[1] = arg2;

            for (var i = 0; i < extraCount; i++)
            {
                allArgs[i + 2] = args[i];
            }

            return Call(allArgs);
        }

        /// <summary>
        /// Runs the built-in. <paramref name="args"/> is never null, and its length is already
        /// within the limits of <see cref="Signature"/>.
        /// </summary>
        protected abstract SourceValue Invoke(SourceValue[] args);
    }
}
