using System;
using System.Runtime.CompilerServices;
using Chow.Interpreter.Exceptions;

namespace Chow.SourceData
{
    /// <summary>
    /// A built-in's name and the argument counts it accepts. Immutable: one instance serves every
    /// call of the built-in, on every thread.
    /// </summary>
    sealed class BuiltInSignature
    {
        /// <summary>The maximum of a built-in with no upper limit, such as <c>min</c>.</summary>
        public const int Unlimited = int.MaxValue;

        const string QualifiedNameFormat = "{0}.{1}";
        const string NoArgumentsErrorFormat = "{0}() takes no arguments ({1} given)";
        const string OneArgumentErrorFormat = "{0}() takes exactly one argument ({1} given)";
        const string ExpectedErrorFormat = "{0} expected {1}{2} argument{3}, got {4}";
        const string TakesErrorFormat = "{0}() takes {1} {2} argument{3} ({4} given)";

        readonly BuiltInArity _arity;
        readonly int _minimum;
        readonly int _maximum;

        /// <summary>
        /// A signature whose arity fixes the counts: <see cref="BuiltInArity.Any"/>,
        /// <see cref="BuiltInArity.NoArguments"/> or <see cref="BuiltInArity.OneArgument"/>.
        /// </summary>
        /// <param name="name">The built-in's name, such as <c>len</c> or <c>append</c>.</param>
        /// <param name="arity">How the argument count is checked.</param>
        /// <param name="ownerTypeName">The type a method belongs to. Null for a function.</param>
        public BuiltInSignature(string name, BuiltInArity arity, string ownerTypeName = null)
            : this(name, arity, FixedMinimum(arity), FixedMaximum(arity), ownerTypeName)
        {
        }

        /// <summary>
        /// A signature that accepts a range of counts, for <see cref="BuiltInArity.Expected"/> and
        /// <see cref="BuiltInArity.Takes"/>.
        /// </summary>
        /// <param name="name">The built-in's name, such as <c>range</c> or <c>pop</c>.</param>
        /// <param name="arity">How the argument count is checked.</param>
        /// <param name="minimum">The fewest arguments accepted.</param>
        /// <param name="maximum">The most arguments accepted, or <see cref="Unlimited"/>.</param>
        /// <param name="ownerTypeName">The type a method belongs to. Null for a function.</param>
        public BuiltInSignature(
            string name,
            BuiltInArity arity,
            int minimum,
            int maximum,
            string ownerTypeName = null)
        {
            Name = name;
            QualifiedName = ownerTypeName == null
                ? name
                : string.Format(QualifiedNameFormat, ownerTypeName, name);

            _arity = arity;
            _minimum = minimum;
            _maximum = maximum;
        }

        BuiltInSignature(BuiltInSignature signature, bool usesConsole)
        {
            Name = signature.Name;
            QualifiedName = signature.QualifiedName;
            _arity = signature._arity;
            _minimum = signature._minimum;
            _maximum = signature._maximum;
            UsesConsole = usesConsole;
        }

        /// <summary>
        /// Whether the built-in acts on the run's console, and so is a
        /// <see cref="SourceBuiltInConsoleFunction"/> that the VM calls with that console. It is
        /// kept on the signature because the VM already reads the signature on every call, to
        /// check the argument count: asking the built-in itself would be one more step there.
        /// </summary>
        public bool UsesConsole { get; }

        /// <summary>
        /// Returns a copy of this signature whose <see cref="UsesConsole"/> is set. Only
        /// <see cref="SourceBuiltInConsoleFunction"/> calls this.
        /// </summary>
        public BuiltInSignature ForConsoleFunction()
        {
            return new BuiltInSignature(this, true);
        }

        /// <summary>The name a script uses: <c>len</c>, <c>append</c>.</summary>
        public string Name { get; }

        /// <summary>
        /// The name with a method's type in front, as CPython's <c>__qualname__</c> gives it:
        /// <c>list.append</c>. A function's is its <see cref="Name"/>.
        /// </summary>
        public string QualifiedName { get; }

        /// <summary>
        /// Raises a <c>TypeError</c>, worded as CPython 3.11 words it, when a call passes a number
        /// of arguments this built-in doesn't accept.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ThrowIfArityMismatch(int argumentCount)
        {
            if (argumentCount < _minimum || argumentCount > _maximum)
            {
                throw CreateArityError(argumentCount);
            }
        }

        DataTypeException CreateArityError(int argumentCount)
        {
            switch (_arity)
            {
                case BuiltInArity.NoArguments:
                    return new DataTypeException(
                        string.Format(NoArgumentsErrorFormat, QualifiedName, argumentCount));
                case BuiltInArity.OneArgument:
                    return new DataTypeException(
                        string.Format(OneArgumentErrorFormat, QualifiedName, argumentCount));
                case BuiltInArity.Expected:
                {
                    // _PyArg_CheckPositional names the limit that was broken, and uses the bare name.
                    var isTooFew = argumentCount < _minimum;
                    var limit = isTooFew ? _minimum : _maximum;
                    var bound = _minimum == _maximum ? string.Empty : isTooFew ? "at least " : "at most ";

                    return new DataTypeException(
                        string.Format(ExpectedErrorFormat, Name, bound, limit, PluralSuffix(limit), argumentCount));
                }
                case BuiltInArity.Takes:
                {
                    // vgetargs1, behind PyArg_ParseTuple.
                    var isTooFew = argumentCount < _minimum;
                    var limit = isTooFew ? _minimum : _maximum;
                    var bound = _minimum == _maximum ? "exactly" : isTooFew ? "at least" : "at most";

                    return new DataTypeException(
                        string.Format(TakesErrorFormat, QualifiedName, bound, limit, PluralSuffix(limit), argumentCount));
                }
                default:
                    // BuiltInArity.Any accepts every count, so it never gets here.
                    throw new UnreachableException(nameof(CreateArityError));
            }
        }

        static string PluralSuffix(int count)
        {
            return count == 1 ? string.Empty : "s";
        }

        static int FixedMinimum(BuiltInArity arity)
        {
            switch (arity)
            {
                case BuiltInArity.Any:
                case BuiltInArity.NoArguments:
                    return 0;
                case BuiltInArity.OneArgument:
                    return 1;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(arity), arity, "This arity needs a minimum and a maximum.");
            }
        }

        static int FixedMaximum(BuiltInArity arity)
        {
            switch (arity)
            {
                case BuiltInArity.Any:
                    return Unlimited;
                case BuiltInArity.NoArguments:
                    return 0;
                case BuiltInArity.OneArgument:
                    return 1;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(arity), arity, "This arity needs a minimum and a maximum.");
            }
        }
    }
}
