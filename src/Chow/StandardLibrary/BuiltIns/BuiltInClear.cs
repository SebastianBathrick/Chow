using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>
    /// Clears the run's <see cref="ChowConsole"/>. Chow's own: CPython has no <c>clear()</c>.
    /// </summary>
    sealed class BuiltInClear : SourceBuiltInConsoleFunction
    {
        const string Name = "clear";

        public BuiltInClear() : base(new BuiltInSignature(Name, BuiltInArity.NoArguments))
        {
        }

        protected override SourceValue Invoke(ChowConsole console, SourceValue[] args)
        {
            console.Clear();
            return SourceValue.None;
        }
    }
}
