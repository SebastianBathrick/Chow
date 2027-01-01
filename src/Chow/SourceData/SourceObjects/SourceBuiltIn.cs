using System;

namespace Chow.SourceData
{
    /// <summary>
    /// Base of the built-in functions and of the methods of built-in types. (Python:
    /// <c>builtin_function_or_method</c>) A built-in type is a <see cref="SourceBuiltInType"/>,
    /// which is called the same way.
    /// </summary>
    /// <remarks>
    /// The VM calls a built-in directly, without the bracket it puts around a host delegate
    /// (<c>CallStack.EnterHostCall</c> and <c>ExitHostCall</c>), because it runs no code that
    /// could call back into Chow. The exception is a <see cref="SourceBuiltInConsoleFunction"/>
    /// given a console the host wrote. A built-in that ever calls a Chow function itself, such as
    /// a <c>key</c> function passed to <c>min</c>, has to be called inside that bracket too, so
    /// the recursion limit keeps counting.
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
            return Call(JoinArguments(arg1, arg2, args));
        }

        /// <summary>
        /// The arguments of a call written with its first two apart from the rest, as one array.
        /// A null <paramref name="args"/> is no further arguments.
        /// </summary>
        public static SourceValue[] JoinArguments(SourceValue arg1, SourceValue arg2, SourceValue[] args)
        {
            var extraCount = args?.Length ?? 0;
            var allArgs = new SourceValue[extraCount + 2];
            allArgs[0] = arg1;
            allArgs[1] = arg2;

            for (var i = 0; i < extraCount; i++)
            {
                allArgs[i + 2] = args[i];
            }

            return allArgs;
        }

        /// <summary>
        /// Runs the built-in for a caller that has already checked the argument count against
        /// <see cref="Signature"/>, as the VM has: it reads the signature once for that and for
        /// <see cref="BuiltInSignature.UsesConsole"/>. Anything else goes through <c>Call</c>.
        /// </summary>
        /// <param name="args">The arguments of the call. Never null.</param>
        public SourceValue CallChecked(SourceValue[] args)
        {
            return Invoke(args);
        }

        /// <summary>
        /// Runs the built-in. <paramref name="args"/> is never null, and its length is already
        /// within the limits of <see cref="Signature"/>.
        /// </summary>
        protected abstract SourceValue Invoke(SourceValue[] args);
    }
}
