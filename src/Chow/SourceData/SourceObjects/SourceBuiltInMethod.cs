using System.Runtime.CompilerServices;

namespace Chow.SourceData
{
    /// <summary>
    /// A method of a built-in type, bound to the object it was read from: the value of
    /// <c>a.append</c>. (Python: <c>builtin_function_or_method</c>)
    /// </summary>
    /// <remarks>
    /// Every read of the attribute makes a new one, as in CPython, so <c>a.append is a.append</c>
    /// is false while <c>a.append == a.append</c> is true. It holds only the receiver and the
    /// type's shared definition, and the receiver holds nothing in return.
    /// </remarks>
    sealed class SourceBuiltInMethod : SourceBuiltIn
    {
        const string ReprFormat = "<built-in method {0} of {1} object>";
        const int HashCombinePrime = 397;

        readonly SourceObject _receiver;
        readonly BuiltInMethodDefinition _definition;

        public SourceBuiltInMethod(SourceObject receiver, BuiltInMethodDefinition definition)
        {
            _receiver = receiver;
            _definition = definition;
        }

        public override BuiltInSignature Signature => _definition.Signature;

        // CPython's meth_richcompare: the same method of the same object, not of an equal one.
        public override bool EqualsTo(SourceObject other)
        {
            return other is SourceBuiltInMethod method
                && ReferenceEquals(method._receiver, _receiver)
                && ReferenceEquals(method._definition, _definition);
        }

        public override int HashCode()
        {
            unchecked
            {
                return RuntimeHelpers.GetHashCode(_receiver) * HashCombinePrime ^ _definition.MethodId;
            }
        }

        public override string ToRepresentation()
        {
            return string.Format(ReprFormat, Signature.Name, _receiver.TypeName);
        }

        protected override SourceValue Invoke(SourceValue[] args)
        {
            return _receiver.InvokeMethod(_definition.MethodId, args);
        }
    }
}
