namespace Chow.Interpreter.Exceptions
{
    /// <summary>Python's <c>ImportError</c>: a module has no such name to import.</summary>
    class ImportErrorException : RuntimeException
    {
        const string ExceptionAlias = "ImportError";

        public ImportErrorException(string message, int lineNumber = -1) : base(ExceptionAlias, message, lineNumber)
        {
        }

        protected ImportErrorException(string exceptionAlias, string message, int lineNumber)
            : base(exceptionAlias, message, lineNumber)
        {
        }
    }
}
