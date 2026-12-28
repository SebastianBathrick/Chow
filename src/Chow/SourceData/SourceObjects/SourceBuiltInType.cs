using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.StandardLibrary.BuiltIns;

namespace Chow.SourceData
{
    /// <summary>
    /// A built-in type: one CPython defines as a class, such as <c>int</c> or <c>list</c>, or one
    /// with no built-in name, such as <c>NoneType</c>. Its repr is <c>&lt;class 'int'&gt;</c>.
    /// </summary>
    abstract class SourceBuiltInType : SourceBuiltIn
    {
        const string ReprFormat = "<class '{0}'>";
        const string BuiltInModuleName = "builtins";

        // Attribute errors raised from the object itself have no instruction pointer to draw a line
        // number from; the Processor pre-checks with TryGetAttribute so its errors keep theirs.
        const int NoLineNumber = -1;

        /// <inheritdoc/>
        public override string TypeName => DataTypeNames.GetTypeName(DataType.Class);

        /// <summary>
        /// Looks up one of the attributes every type has: its name, its qualified name, which for a
        /// built-in is the same, and the module it is from.
        /// </summary>
        public bool TryGetAttribute(string name, out SourceValue value)
        {
            switch (name)
            {
                case SourceObjectConsts.ModuleNameVariable:
                case SourceObjectConsts.QualifiedNameAttribute:
                    value = new SourceValue(Signature.Name);
                    return true;
                case SourceObjectConsts.ClassModuleAttribute:
                    value = new SourceValue(BuiltInModuleName);
                    return true;
                case TypeObjects.ClassAttribute:
                    value = TypeObjects.Type;
                    return true;
                default:
                    value = default(SourceValue);
                    return false;
            }
        }

        /// <inheritdoc/>
        public override SourceValue GetAttribute(SourceValue name)
        {
            var attrName = name.ToString();

            return TryGetAttribute(attrName, out var value)
                ? value
                : throw new AttributeException(TypeName, attrName, NoLineNumber);
        }

        /// <inheritdoc/>
        public override string ToRepresentation()
        {
            return string.Format(ReprFormat, Signature.Name);
        }
    }
}
