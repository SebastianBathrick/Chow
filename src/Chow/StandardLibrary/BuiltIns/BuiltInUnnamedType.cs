using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>
    /// A type with no name among the built-ins, such as <c>NoneType</c>, <c>function</c> or
    /// <c>list_iterator</c>. A script gets one from <c>type()</c> or <c>__class__</c>.
    /// </summary>
    sealed class BuiltInUnnamedType : SourceBuiltInType
    {
        const string CannotCreateErrorFormat = "cannot create '{0}' instances";
        const string NoArgumentsErrorFormat = "{0} takes no arguments";

        // What calling the type returns, for a type with one value such as NoneType.
        readonly bool _hasOnlyInstance;
        readonly SourceValue _onlyInstance;

        // Any count gets past the signature: CPython words these errors without the count.
        public override BuiltInSignature Signature { get; }

        /// <summary>Makes a type that a script can't make an instance of by calling it.</summary>
        public BuiltInUnnamedType(string name)
        {
            Signature = new BuiltInSignature(name, BuiltInArity.Any);
        }

        /// <summary>Makes a type with one value, which calling it with no arguments returns.</summary>
        public BuiltInUnnamedType(string name, SourceValue onlyInstance) : this(name)
        {
            _hasOnlyInstance = true;
            _onlyInstance = onlyInstance;
        }

        protected override SourceValue Invoke(SourceValue[] args)
        {
            if (!_hasOnlyInstance)
            {
                throw new DataTypeException(string.Format(CannotCreateErrorFormat, Signature.Name));
            }

            if (args.Length != 0)
            {
                throw new DataTypeException(string.Format(NoArgumentsErrorFormat, Signature.Name));
            }

            return _onlyInstance;
        }
    }
}
