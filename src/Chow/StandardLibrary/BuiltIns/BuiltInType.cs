using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>
    /// Python's <c>type()</c> with one argument: the type of a value. It is also the type of every
    /// class and of every type, itself included.
    /// </summary>
    sealed class BuiltInType : SourceBuiltInType
    {
        const string BuiltInName = "type";
        const int NewClassArgumentCount = 3;

        // CPython words this one itself, for any count but one and three.
        const string ArityError = "type() takes 1 or 3 arguments";
        const string NewClassUnsupportedError = "type() with 3 arguments, which makes a class, is not supported";

        // Any count gets past the signature, so that the wrong ones are worded as CPython words them.
        public override BuiltInSignature Signature { get; } = new BuiltInSignature(BuiltInName, BuiltInArity.Any);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            if (args.Length == 1)
            {
                return TypeObjects.Of(args[0]);
            }

            throw new DataTypeException(
                args.Length == NewClassArgumentCount ? NewClassUnsupportedError : ArityError);
        }
    }
}
