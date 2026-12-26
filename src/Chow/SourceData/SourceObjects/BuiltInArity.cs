namespace Chow.SourceData
{
    /// <summary>
    /// How a built-in checks its argument count. CPython words the error differently for each way a
    /// C function can declare its arguments, so the kind decides the message as well as the limits.
    /// </summary>
    enum BuiltInArity : byte
    {
        /// <summary>Any number of arguments, so no count is an error.</summary>
        Any,

        /// <summary>
        /// CPython's <c>METH_NOARGS</c>: <c>list.clear() takes no arguments (1 given)</c>.
        /// </summary>
        NoArguments,

        /// <summary>
        /// CPython's <c>METH_O</c>: <c>len() takes exactly one argument (0 given)</c>.
        /// </summary>
        OneArgument,

        /// <summary>
        /// A range of counts checked by CPython's <c>_PyArg_CheckPositional</c>:
        /// <c>range expected at most 3 arguments, got 4</c>.
        /// </summary>
        Expected,

        /// <summary>
        /// A range of counts checked by CPython's <c>PyArg_ParseTuple</c> family:
        /// <c>int() takes at most 2 arguments (3 given)</c>.
        /// </summary>
        Takes
    }
}
