namespace Chow.Interpreter.Exceptions
{
    /// <summary>
    /// Python's <c>MemoryError</c>, raised when a script asks for a string or list too large to
    /// build. Like Python's, it carries no description.
    /// </summary>
    class MemoryException : RuntimeException
    {
        const string ExceptionAlias = "MemoryError";

        public MemoryException(int lineNumber = -1) : base(ExceptionAlias, string.Empty, lineNumber)
        {
        }
    }
}
