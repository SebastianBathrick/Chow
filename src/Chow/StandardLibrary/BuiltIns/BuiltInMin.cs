namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>min()</c>.</summary>
    sealed class BuiltInMin : BuiltInMinMax
    {
        const string Name = "min";

        public BuiltInMin() : base(Name, findLess: true)
        {
        }
    }
}
