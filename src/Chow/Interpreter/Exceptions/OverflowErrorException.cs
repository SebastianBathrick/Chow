namespace Chow.Interpreter.Exceptions
{
    /// <summary>
    /// Python's <c>OverflowError</c>, raised when an int is too large for what it is being used
    /// as: a float, an index, a count. Named with the Error suffix, as
    /// <see cref="RuntimeErrorException"/> is, because .NET has its own OverflowException.
    /// </summary>
    class OverflowErrorException : RuntimeException
    {
        const string ExceptionAlias = "OverflowError";

        public OverflowErrorException(string message, int lineNumber = -1) : base(ExceptionAlias, message, lineNumber)
        {
        }
    }
}
