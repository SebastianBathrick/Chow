using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>dict()</c>, which here copies another dict or makes an empty one.</summary>
    sealed class BuiltInDict : SourceBuiltInType
    {
        const string Name = "dict";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(Name, BuiltInArity.Expected, 0, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            var result = new SourceDict();

            if (args.Length == 0)
            {
                return new SourceValue(result);
            }

            if (args[0].DataType != DataType.Dict)
            {
                // Python: TypeError. Chow has no kwargs/mapping protocol yet, so only dict copy is supported.
                throw new DataTypeException($"'{DataTypeNames.GetTypeName(args[0])}' object is not iterable");
            }

            // CPython's dict_update_arg: a merge into the new dict, not PyDict_Copy, which lays the
            // table out differently.
            result.MergeFrom((SourceDict)args[0].ToObject());

            return new SourceValue(result);
        }
    }
}
