namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>min()</c>.</summary>
    sealed class BuiltInMin : BuiltInMinMax
    {
        const string BuiltInName = "min";

        public BuiltInMin() : base(BuiltInName, findLess: true)
        {
        }
    }
}
