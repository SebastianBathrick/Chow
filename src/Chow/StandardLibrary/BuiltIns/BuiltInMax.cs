namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>max()</c>.</summary>
    sealed class BuiltInMax : BuiltInMinMax
    {
        const string BuiltInName = "max";

        public BuiltInMax() : base(BuiltInName, findLess: false)
        {
        }
    }
}
