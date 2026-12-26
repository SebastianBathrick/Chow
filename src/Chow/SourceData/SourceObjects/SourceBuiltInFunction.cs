namespace Chow.SourceData
{
    /// <summary>
    /// A built-in function such as <c>len</c>. (Python: <c>builtin_function_or_method</c>)
    /// </summary>
    abstract class SourceBuiltInFunction : SourceBuiltIn
    {
        const string ReprFormat = "<built-in function {0}>";

        public override string ToRepresentation()
        {
            return string.Format(ReprFormat, Signature.Name);
        }
    }
}
