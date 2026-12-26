using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>len()</c>.</summary>
    sealed class BuiltInLen : SourceBuiltInFunction
    {
        const string Name = "len";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(Name, BuiltInArity.OneArgument);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            var value = args[0];

            switch (value.DataType)
            {
                case DataType.Str:
                    return new SourceValue(value.ToString().Length);
                case DataType.List:
                case DataType.Dict:
                case DataType.Range:
                case DataType.DictKeys:
                case DataType.DictValues:
                case DataType.Set:
                case DataType.FrozenSet:
                    return new SourceValue(value.ToISourceObject().Length);
            }

            throw new DataTypeException($"object of type '{DataTypeNames.GetTypeName(value)}' has no len()");
        }
    }
}
