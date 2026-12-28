namespace Chow.Interpreter.Exceptions
{
    class UndefinedNameException : RuntimeException
    {
        const string ExceptionAlias = "NameError";

        const string FreeVariableFormat =
            "cannot access free variable '{0}' where it is not associated with a value in enclosing scope";

        public string UndefinedName { get; }

        public UndefinedNameException(string undefinedName, int lineNumber)
            : base(ExceptionAlias, $"name '{undefinedName}' is not defined", lineNumber)
        {
            UndefinedName = undefinedName;
        }

        /// <summary>
        /// The error for reading a variable of an enclosing function that it hasn't assigned yet.
        /// </summary>
        public static UndefinedNameException ForFreeVariable(string name, int lineNumber)
        {
            return new UndefinedNameException(
                ExceptionAlias,
                string.Format(FreeVariableFormat, name),
                name,
                lineNumber);
        }

        protected UndefinedNameException(string errorName, string message, string undefinedName, int lineNumber)
            : base(errorName, message, lineNumber)
        {
            UndefinedName = undefinedName;
        }
    }
}
