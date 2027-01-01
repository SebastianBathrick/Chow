using Chow.Code;
using Chow.Interpreter.Exceptions;
using Chow.SourceData;

namespace Chow.StandardLibrary.BuiltIns
{
    /// <summary>Python's <c>dict()</c>: a new dict, empty or filled from a dict or from pairs.</summary>
    sealed class BuiltInDict : SourceBuiltInType
    {
        const string BuiltInName = "dict";

        public override BuiltInSignature Signature { get; } =
            new BuiltInSignature(BuiltInName, BuiltInArity.Expected, 0, 1);

        protected override SourceValue Invoke(SourceValue[] args)
        {
            var result = new SourceDict();

            if (args.Length == 0)
            {
                return new SourceValue(result);
            }

            // CPython's dict_update_arg: a merge into the new dict, not PyDict_Copy, which lays the
            // table out differently.
            result.UpdateWith(args[0]);

            return new SourceValue(result);
        }
    }
}
