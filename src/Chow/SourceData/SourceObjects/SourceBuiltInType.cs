using Chow.Code;

namespace Chow.SourceData
{
    /// <summary>
    /// A built-in that CPython defines as a class, such as <c>int</c>, <c>list</c> or <c>range</c>.
    /// (Python: <c>type</c>) Chow has no type objects, so this is a callable that converts or
    /// constructs a value and only names and describes itself as a class.
    /// </summary>
    abstract class SourceBuiltInType : SourceBuiltIn
    {
        const string ReprFormat = "<class '{0}'>";

        public override string TypeName => DataTypeNames.GetTypeName(DataType.Class);

        public override string ToRepresentation()
        {
            return string.Format(ReprFormat, Signature.Name);
        }
    }
}
