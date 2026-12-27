namespace Chow.Interpreter.Exceptions
{
    /// <summary>
    /// Python's <c>ModuleNotFoundError</c>, which is an <c>ImportError</c>: there is no module of that
    /// name to import.
    /// </summary>
    sealed class ModuleNotFoundException : ImportErrorException
    {
        const string ExceptionAlias = "ModuleNotFoundError";

        public ModuleNotFoundException(string message, int lineNumber = -1) : base(ExceptionAlias, message, lineNumber)
        {
        }
    }
}
