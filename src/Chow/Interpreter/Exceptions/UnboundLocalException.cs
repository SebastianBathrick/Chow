namespace Chow.Interpreter.Exceptions
{
    /// <summary>
    /// (Python: <c>UnboundLocalError</c>) A function read one of its own variables before assigning
    /// it. A kind of <c>NameError</c>, as in Python.
    /// </summary>
    sealed class UnboundLocalException : UndefinedNameException
    {
        const string ExceptionAlias = "UnboundLocalError";

        const string MessageFormat =
            "cannot access local variable '{0}' where it is not associated with a value";

        public UnboundLocalException(string name, int lineNumber)
            : base(ExceptionAlias, string.Format(MessageFormat, name), name, lineNumber)
        {
        }
    }
}
