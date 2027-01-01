using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>input()</c>, read from the run's <see cref="ChowConsole"/>.</summary>
    sealed class BuiltInInput : SourceBuiltInConsoleFunction
    {
        const string BuiltInName = "input";

        public BuiltInInput() : base(new BuiltInSignature(BuiltInName, BuiltInArity.Expected, 0, 1))
        {
        }

        protected override SourceValue Invoke(ChowConsole console, SourceValue[] args)
        {
            // If there is an argument, then that is considered a prompt. The console shows it.
            var prompt = args.Length != 0 ? args[0].ToString() : string.Empty;

            // A console at the end of its input returns null.
            var input = console.ReadLine(prompt) ?? string.Empty;
            return new SourceValue(input);
        }
    }
}
