namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>max()</c>.</summary>
    sealed class BuiltInMax : BuiltInMinMax
    {
        const string Name = "max";

        public BuiltInMax() : base(Name, findLess: false)
        {
        }
    }
}
